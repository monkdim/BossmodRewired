import { PROTOCOL, MAX_MESSAGE, tokenPattern, validPlan, canPublish } from './static-protocol.js';

const hash = async value => [...new Uint8Array(await crypto.subtle.digest('SHA-256', new TextEncoder().encode(value)))].map(v => v.toString(16).padStart(2, '0')).join('');
const reply = (status, error) => Response.json({ error }, { status });
export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    const match = /^\/rooms\/([a-f0-9]{32})$/.exec(url.pathname);
    if (!match) return reply(404, 'Unknown room');
    if (request.method === 'POST') {
      // Bound anonymous creation separately from room traffic and the recording uploader.
      const ip = request.headers.get('CF-Connecting-IP') || 'unknown';
      const gate = env.STATIC_CREATION.get(env.STATIC_CREATION.idFromName('creation'));
      const allowed = await gate.fetch('https://internal/', { method: 'POST', body: await hash(ip) });
      if (!allowed.ok) return allowed;
    }
    return env.STATIC_ROOMS.get(env.STATIC_ROOMS.idFromName(match[1])).fetch(request);
  }
};

export class StaticCreation {
  constructor(ctx) { this.ctx = ctx; }
  async fetch(request) {
    const ip = await request.text();
    const day = new Date().toISOString().slice(0, 10);
    return this.ctx.storage.transaction(async tx => {
      let limits = await tx.get('limits');
      if (limits?.day !== day) limits = { day, total: 0, ips: {} };
      if (limits.total >= 100 || (limits.ips[ip] || 0) >= 3) return reply(429, 'Room creation limit; try tomorrow');
      ++limits.total; limits.ips[ip] = (limits.ips[ip] || 0) + 1;
      await tx.put('limits', limits);
      return new Response('ok');
    });
  }
}

export class StaticRoom {
  constructor(ctx) {
    this.ctx = ctx;
    this.room = null;
    ctx.blockConcurrencyWhile(async () => { this.room = await ctx.storage.get('room') || null; });
    ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair('ping', 'pong'));
  }
  async fetch(request) {
    if (request.method === 'POST') {
      if (this.room) return reply(409, 'Room already exists');
      if (Number(request.headers.get('content-length') || 0) > 1024) return reply(413, 'Too large');
      const reader = request.body?.getReader(); let raw = '';
      if (!reader) return reply(400, 'Empty request');
      const decoder = new TextDecoder(); let bytes = 0;
      while (true) {
        const chunk = await reader.read(); if (chunk.done) break;
        bytes += chunk.value.length;
        if (bytes > 1024) { await reader.cancel(); return reply(413, 'Too large'); }
        raw += decoder.decode(chunk.value, { stream: true });
      }
      raw += decoder.decode();
      if (raw.length > 1024) return reply(413, 'Too large');
      let body; try { body = JSON.parse(raw); } catch { return reply(400, 'Invalid request'); }
      if (!body || !tokenPattern.test(body.owner) || !tokenPattern.test(body.member) || body.owner === body.member) return reply(400, 'Invalid keys');
      const owner = await hash(body.owner), member = await hash(body.member);
      // Concurrent creates cannot replace an already-created room or its owner.
      let created = false;
      await this.ctx.blockConcurrencyWhile(async () => {
        if (this.room) return;
        this.room = { owner, member, revision: 0, plan: null };
        await this.ctx.storage.put('room', this.room); created = true;
      });
      return created ? Response.json({ protocol: PROTOCOL }) : reply(409, 'Room already exists');
    }
    if (!this.room) return reply(404, 'Room not found');
    const credential = request.headers.get('Authorization')?.replace(/^Bearer /, '') || '';
    if (!tokenPattern.test(credential)) return reply(401, 'Invalid membership');
    const digest = await hash(credential);
    const owner = digest === this.room.owner;
    if (!owner && digest !== this.room.member) return reply(403, 'Invalid membership');
    if (request.headers.get('Upgrade')?.toLowerCase() !== 'websocket') return reply(426, 'WebSocket required');
    if (this.ctx.getWebSockets().length >= 16) return reply(429, 'Room connections full');
    const pair = new WebSocketPair(); const client = pair[0], ws = pair[1];
    this.ctx.acceptWebSocket(ws);
    ws.serializeAttachment({ owner, player: '', combat: false, seen: Date.now(), window: Date.now(), count: 0 });
    ws.send(JSON.stringify(this.snapshot()));
    return new Response(null, { status: 101, webSocket: client });
  }
  snapshot() { return { type: 'snapshot', protocol: PROTOCOL, revision: this.room.revision, plan: this.room.plan }; }
  broadcast(message) {
    const encoded = JSON.stringify(message);
    for (const ws of this.ctx.getWebSockets()) try { ws.send(encoded); } catch { /* reconnect fetches a snapshot */ }
  }
  async webSocketMessage(ws, raw) {
    if (typeof raw !== 'string' || raw.length > MAX_MESSAGE) { ws.close(1009, 'Message too large'); return; }
    const peer = ws.deserializeAttachment(); const now = Date.now();
    if (now - peer.window > 1000) { peer.window = now; peer.count = 0; }
    if (++peer.count > 20) { ws.close(1008, 'Too many messages'); return; }
    peer.seen = now; ws.serializeAttachment(peer);
    let message; try { message = JSON.parse(raw); } catch { ws.close(1008, 'Invalid message'); return; }
    if (!message || typeof message !== 'object' || Array.isArray(message)) { ws.close(1008, 'Invalid message'); return; }
    if (message.type === 'presence') {
      if (!tokenPattern.test(message.player) || typeof message.combat !== 'boolean') return;
      peer.player = message.player; peer.combat = message.combat; ws.serializeAttachment(peer);
      this.broadcast({ type: 'presence', members: this.ctx.getWebSockets().map(s => s.deserializeAttachment()).filter(p => p.player && now - p.seen < 45000).map(p => ({ player: p.player, owner: p.owner })) });
      return;
    }
    if (message.type === 'handoff' && peer.owner) {
      await this.ctx.blockConcurrencyWhile(async () => {
        const peers = this.ctx.getWebSockets();
        if (!canPublish(peers.map(s => s.deserializeAttachment()), Date.now())) return;
        const targets = peers.filter(s => s !== ws && s.deserializeAttachment().player === message.target && Date.now() - s.deserializeAttachment().seen < 45000);
        if (targets.length !== 1) { ws.send(JSON.stringify({ type: 'error', error: 'Choose one connected member for leadership' })); return; }
        const key = [...crypto.getRandomValues(new Uint8Array(32))].map(v => v.toString(16).padStart(2, '0')).join('');
        this.room.owner = await hash(key); await this.ctx.storage.put('room', this.room);
        // All previous owner connections lose authority. Only the chosen socket receives the replacement capability.
        for (const s of peers) { const a = s.deserializeAttachment(); if (a.owner) { a.owner = false; s.serializeAttachment(a); s.send(JSON.stringify({ type: 'leadership', ownerKey: '' })); } }
        const next = targets[0].deserializeAttachment(); next.owner = true; targets[0].serializeAttachment(next);
        targets[0].send(JSON.stringify({ type: 'leadership', ownerKey: key }));
      });
      return;
    }
    if (message.type !== 'publish') return;
    if (!peer.owner) { ws.send(JSON.stringify({ type: 'error', error: 'Only the static leader can change the plan' })); return; }
    if (!validPlan(message.plan)) { ws.send(JSON.stringify({ type: 'error', error: 'Invalid plan' })); return; }
    await this.ctx.blockConcurrencyWhile(async () => {
      if (!ws.deserializeAttachment().owner) return;
      if (message.revision !== this.room.revision) { ws.send(JSON.stringify(this.snapshot())); return; }
      if (!canPublish(this.ctx.getWebSockets().map(s => s.deserializeAttachment()), Date.now())) {
        ws.send(JSON.stringify({ type: 'error', error: 'Wait until the pull ends before changing assignments' })); return;
      }
      this.room = { ...this.room, revision: this.room.revision + 1, plan: message.plan };
      await this.ctx.storage.put('room', this.room);
      this.broadcast(this.snapshot());
    });
  }
  webSocketClose(ws, code) { try { ws.close(code === 1000 ? 1000 : 1001, 'Reconnect to resume'); } catch { } }
  webSocketError(ws) { try { ws.close(1011, 'Reconnect to resume'); } catch { } }
}
