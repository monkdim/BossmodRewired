import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';
import { mkdtemp, rm, readFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { randomBytes } from 'node:crypto';
import { spawn } from 'node:child_process';
const require = createRequire(path.resolve(process.argv[2] || '../upload-fix-tools/package.json'));
const { Miniflare, convertV4MiniflareOptions } = require('miniflare');
const { validPlan, canPublish } = await import('./static-protocol.js');
const key = () => randomBytes(32).toString('hex');
const room = randomBytes(16).toString('hex'), member = key(), owner = key();
const plan = { protocol: 1, build: 'test', roles: Array.from({ length: 8 }, (_, role) => ({ role, player: key() })), settings: { strategy: 'Banana Codex' } };
assert(validPlan(plan));
assert(!validPlan({ ...plan, roles: [plan.roles[0], plan.roles[0]] }));
assert(!canPublish([{ combat: true, seen: 1000 }], 1001));
assert(canPublish([{ combat: true, seen: 1000 }], 50000));
const storage = await mkdtemp(path.join(tmpdir(), 'bmr-static-test-'));
// Test-only fault injection, never written to/deployed with the relay source.
const faultSource = (await readFile(new URL('./static-worker.js', import.meta.url), 'utf8')).replace('async webSocketMessage(ws, raw) {', `async webSocketMessage(ws, raw) {
  if (raw === '{"type":"test-disconnect"}' && ws.deserializeAttachment().owner) { for (const peer of this.ctx.getWebSockets()) peer.close(1012, 'simulated network drop'); return; }
`);
const options = { modules: ['static-worker.js', 'static-protocol.js'].map(name => ({ type: 'ESModule', path: fileURLToPath(new URL(name, import.meta.url)), ...(name === 'static-worker.js' ? { contents: faultSource } : {}) })), compatibilityDate: '2026-01-01', durableObjects: { STATIC_ROOMS: { className: 'StaticRoom', useSQLite: true }, STATIC_CREATION: { className: 'StaticCreation', useSQLite: true } }, durableObjectsPersist: storage };
const actualOptions = convertV4MiniflareOptions ? { ...convertV4MiniflareOptions(options), resourcePersistencePath: storage } : options;
let mf = new Miniflare(actualOptions), sockets = [], checks = 4;
const url = 'http://localhost/rooms/' + room;
const wait = ms => new Promise(r => setTimeout(r, ms));
const closeAll = () => { for (const ws of sockets) try { ws.close(1000); } catch { } sockets = []; };
async function connect(credential) {
  const response = await mf.dispatchFetch(url, { headers: { Upgrade: 'websocket', Authorization: 'Bearer ' + credential } });
  assert.equal(response.status, 101); ++checks;
  const ws = response.webSocket, messages = [];
  ws.addEventListener('message', e => messages.push(JSON.parse(e.data)));
  ws.accept(); sockets.push(ws);
  return { ws, messages, send: value => ws.send(JSON.stringify(value)), async receive(predicate) {
    const deadline = Date.now() + 5000;
    while (Date.now() < deadline) { const i = messages.findIndex(predicate); if (i >= 0) return messages.splice(i, 1)[0]; await wait(10); }
    throw Error('Timed out waiting for message: ' + JSON.stringify(messages));
  } };
}
try {
  let response = await mf.dispatchFetch(url, { method: 'POST', body: JSON.stringify({ owner, member }) });
  assert.equal(response.status, 200); ++checks;
  response = await mf.dispatchFetch(url, { headers: { Upgrade: 'websocket', Authorization: 'Bearer ' + key() } });
  assert.equal(response.status, 403); ++checks;
  const clients = [await connect(owner), ...await Promise.all(Array.from({ length: 4 }, () => connect(member)))];
  for (let i = 0; i < clients.length; ++i) { await clients[i].receive(m => m.type === 'snapshot'); clients[i].send({ type: 'presence', player: plan.roles[i].player, combat: false }); }
  await clients[0].receive(m => m.type === 'presence' && m.members.length === 5);
  clients[0].send({ type: 'publish', revision: 0, plan });
  for (const c of clients) { const state = await c.receive(m => m.type === 'snapshot' && m.revision === 1); assert.deepEqual(state.plan, plan); ++checks; }
  clients[1].send({ type: 'publish', revision: 1, plan });
  assert.match((await clients[1].receive(m => m.type === 'error')).error, /leader/); ++checks;
  clients[2].send({ type: 'presence', player: plan.roles[2].player, combat: true });
  await clients[0].receive(m => m.type === 'presence'); await wait(30);
  clients[0].send({ type: 'publish', revision: 1, plan });
  assert.match((await clients[0].receive(m => m.type === 'error')).error, /pull ends/); ++checks;
  clients[2].send({ type: 'presence', player: plan.roles[2].player, combat: false }); await wait(30);
  // Concurrent stale revisions cannot overwrite each other.
  clients[0].send({ type: 'publish', revision: 1, plan }); clients[0].send({ type: 'publish', revision: 1, plan: { ...plan, build: 'stale' } });
  await clients[0].receive(m => m.type === 'snapshot' && m.revision === 2);
  clients[4].ws.close(1000); const rejoined = await connect(member);
  assert.deepEqual((await rejoined.receive(m => m.type === 'snapshot')).plan, plan); ++checks;
  clients[0].send({ type: 'handoff', target: plan.roles[1].player });
  const transfer = await clients[1].receive(m => m.type === 'leadership');
  assert.equal(transfer.ownerKey.length, 64); ++checks;
  assert.equal((await clients[0].receive(m => m.type === 'leadership')).ownerKey, ''); ++checks;
  clients[0].send({ type: 'publish', revision: 2, plan });
  assert.match((await clients[0].receive(m => m.type === 'error')).error, /leader/); ++checks;
  response = await mf.dispatchFetch(url, { headers: { Upgrade: 'websocket', Authorization: 'Bearer ' + owner } });
  assert.equal(response.status, 403); ++checks;
  const newLeader = await connect(transfer.ownerKey);
  assert.equal((await newLeader.receive(m => m.type === 'snapshot')).revision, 2); ++checks;
  // Restart the relay runtime, preserving storage: membership/roles/revision survive.
  closeAll(); await mf.dispose();
  mf = new Miniflare(actualOptions);
  const resumed = await connect(member); const state = await resumed.receive(m => m.type === 'snapshot');
  assert.equal(state.revision, 2); assert.deepEqual(state.plan, plan); checks += 2;
  if (process.argv[3] && process.argv[4]) {
    const endpoint = await mf.ready;
    const faultOwner = await connect(transfer.ownerKey); await faultOwner.receive(m => m.type === 'snapshot');
    await new Promise((resolve, reject) => {
      const child = spawn(path.resolve(process.argv[3]), [path.resolve(process.argv[4]), '--transport', endpoint.toString(), room, member], { windowsHide: true });
      let output = '', forced = false;
      child.stdout.on('data', b => { output += b; if (!forced && output.includes('CLIENTS READY')) { forced = true; faultOwner.send({ type: 'test-disconnect' }); } });
      child.stderr.on('data', b => output += b);
      child.on('error', reject); child.on('exit', code => code === 0 ? (console.log(output.trim()), resolve()) : reject(new Error(output)));
    });
  }
  console.log(`${checks} checks passed: five clients/eight roles, auth, leader-only updates, combat freeze, revision conflicts, reconnect, leadership handoff and persistent restart.`);
} finally { closeAll(); await mf.dispose(); assert(path.resolve(storage).startsWith(path.resolve(tmpdir()) + path.sep + 'bmr-static-test-')); await rm(storage, { recursive: true, force: true }); }
