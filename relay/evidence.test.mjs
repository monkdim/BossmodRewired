import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import worker, { evidenceName, UploadCoordinator } from './worker.js';

const hash = bytes => createHash('sha256').update(bytes).digest('hex');
const data = Buffer.from('BLCB regression payload');
const id = hash(data);
const part = () => ({ schema: 5, zone: 1327, evidence: { schema: 1, kind: 'part', id, index: 0, count: 1, bytes: data.length, sha256: id }, data: data.toString('base64'), samples: [] });
const filename = `part-00000-${id}.json`;
const manifest = () => ({ schema: 5, zone: 1327, evidence: { schema: 1, kind: 'manifest', id, count: 1, bytes: data.length, format: 'bossmod-brotli-replay', operations: 1, parts: [{ index: 0, file: filename, bytes: data.length, sha256: id }] }, samples: [] });

test('part routing is deterministic and content addressed', async () => {
  assert.equal(await evidenceName(part()), `evidence/zone-1327/${id}/${filename}`);
  assert.equal(await evidenceName(manifest()), `evidence/zone-1327/${id}/manifest.json`);
});

test('reject corrupt data, missing data, invalid lengths, indexes and paths', async () => {
  const cases = [
    p => p.data = Buffer.from('corrupt').toString('base64'),
    p => delete p.data, p => p.evidence.bytes++, p => p.evidence.index = -1,
    p => p.evidence.index = 1, p => p.evidence.count = 513,
    p => p.evidence.id = '../escape', p => p.zone = '../escape',
    p => p.evidence.sha256 = '0'.repeat(64), p => p.schema = 4,
  ];
  for (const mutate of cases) { const p = part(); mutate(p); await assert.rejects(evidenceName(p)); }
  const m = manifest(); m.evidence.parts[0].file = '../escape'; await assert.rejects(evidenceName(m));
  const missing = manifest(); missing.evidence.parts = []; await assert.rejects(evidenceName(missing));
  const wrong = manifest(); wrong.evidence.bytes++; await assert.rejects(evidenceName(wrong));
});

// No network: exercise the actual request handler and GitHub commit sequence.
test('upload receipt matches exactly the committed bytes; manifest requires all parts', async () => {
  const original = globalThis.fetch;
  const blobs = new Map(); const stored = new Map(); let nextTree; let nextCommit;
  globalThis.fetch = async (url, options = {}) => {
    const route = String(url).split('/repos/test/evidence/')[1];
    assert.ok(route, 'only expected GitHub repository requested');
    const body = options.body && JSON.parse(options.body);
    let result;
    if (route.startsWith('contents/')) {
      const folder = route.slice(9).split('?')[0];
      result = [...stored.keys()].filter(p => p.startsWith(folder + '/')).map(path => ({ path, name: path.split('/').at(-1), sha: gitHash(stored.get(path)) }));
    } else if (route === 'git/ref/heads/main') result = { object: { sha: 'head' } };
    else if (route === 'git/commits/head') result = { tree: { sha: 'tree' } };
    else if (route === 'git/blobs') { const sha = hash(body.content); blobs.set(sha, body.content); result = { sha }; }
    else if (route === 'git/trees') { nextTree = body.tree; result = { sha: 'new-tree' }; }
    else if (route === 'git/commits') { nextCommit = nextTree; result = { sha: 'new-commit' }; }
    else if (route === 'git/refs/heads/main') { for (const f of nextCommit) stored.set(f.path, blobs.get(f.sha)); result = {}; }
    else assert.fail(`unexpected API call ${route}`);
    return Response.json(result);
  };
  const env = { GITHUB_TOKEN: 'test-only', GITHUB_REPO: 'test/evidence' };
  const coordinator = new UploadCoordinator({}, env);
  env.UPLOAD_COORDINATOR = { idFromName: name => name, get: () => coordinator };
  const send = body => worker.fetch(new Request('https://relay.invalid/submit', { method: 'POST', body }), env);
  try {
    assert.equal((await send(JSON.stringify(manifest()))).status, 409);
    const body = JSON.stringify(part(), null, 2) + '\n';
    const response = await send(body); assert.equal(response.status, 200);
    const receipt = await response.json(); assert.equal(receipt.sha256, hash(body)); assert.equal(stored.get(receipt.path), body);
    const done = await send(JSON.stringify(manifest())); assert.equal(done.status, 200);
    const second = await send(body); assert.equal(second.status, 200); assert.equal(stored.size, 2);
    const legacy = JSON.stringify({ schema: 4, zone: 1327, pulls: [{ from: '2026-11-24T18:20:30Z', to: '2026-11-24T19:00:00Z' }], samples: [], presses: [{ action: 123 }], evidence: { schema: 1, sha256: id } });
    const old = await send(legacy); assert.equal(old.status, 200); assert.ok([...stored.values()].includes(legacy), 'legacy/summary body preserved without trimming');
    assert.equal((await send('{broken')).status, 400);
    const corrupt = part(); corrupt.data = 'AA=='; assert.equal((await send(JSON.stringify(corrupt))).status, 400);
  } finally { globalThis.fetch = original; }
});

const gitHash = body => createHash('sha1').update(`blob ${Buffer.byteLength(body)}\0`).update(body).digest('hex');

test('two uploaders are serialized; identical retries do not create commits; failed request does not poison queue', async () => {
  const original = globalThis.fetch;
  const stored = new Map(), blobs = new Map(), trees = new Map(), commits = new Map();
  let head = '0', serial = 0, inCommit = 0, peak = 0, writes = 0, rejectNext = false;
  globalThis.fetch = async (url, options = {}) => {
    const route = String(url).split('/repos/test/evidence/')[1];
    const body = options.body && JSON.parse(options.body);
    let result;
    if (rejectNext) { rejectNext = false; return new Response('temporarily unavailable', { status: 503 }); }
    if (route.startsWith('contents/')) {
      const dir = route.slice(9).split('?')[0];
      result = [...stored].filter(([p]) => p.startsWith(dir + '/')).map(([path, content]) => ({ path, name: path.split('/').at(-1), sha: gitHash(content) }));
    } else if (route === 'git/ref/heads/main') {
      ++inCommit; peak = Math.max(peak, inCommit);
      await new Promise(resolve => setTimeout(resolve, 5));
      result = { object: { sha: head } };
    } else if (route.startsWith('git/commits/')) result = { tree: { sha: 'base' } };
    else if (route === 'git/blobs') { const sha = gitHash(body.content); blobs.set(sha, body.content); result = { sha }; }
    else if (route === 'git/trees') { const sha = 'tree' + ++serial; trees.set(sha, body.tree); result = { sha }; }
    else if (route === 'git/commits') { const sha = 'commit' + ++serial; commits.set(sha, body); result = { sha }; }
    else if (route === 'git/refs/heads/main') {
      const c = commits.get(body.sha);
      assert.equal(c.parents[0], head, 'no competing branch updates');
      for (const f of trees.get(c.tree)) stored.set(f.path, blobs.get(f.sha));
      head = body.sha; --inCommit; ++writes; result = {};
    } else assert.fail(route);
    return Response.json(result);
  };
  const env = { GITHUB_TOKEN: 'test-only', GITHUB_REPO: 'test/evidence' };
  const coordinator = new UploadCoordinator({}, env);
  env.UPLOAD_COORDINATOR = { idFromName: name => name, get: () => coordinator };
  const send = payload => worker.fetch(new Request('https://relay.invalid/submit', { method: 'POST', body: JSON.stringify(payload) }), env);
  try {
    const a = part(), b = part(); b.zone = 1326;
    const results = await Promise.all([send(a), send(b)]);
    assert.deepEqual(results.map(r => r.status), [200, 200]);
    assert.equal(peak, 1); assert.equal(stored.size, 2);
    const before = writes;
    assert.deepEqual((await Promise.all([send(a), send(b)])).map(r => r.status), [200, 200]);
    assert.equal(writes, before, 'acknowledged identical bytes require no extra commit');
    rejectNext = true;
    assert.equal((await send(manifest())).status, 502);
    assert.equal((await send(manifest())).status, 200, 'failure leaves coordinator usable');
    const corrupt = part(); corrupt.data += '!!';
    assert.equal((await send(corrupt)).status, 400, 'reject permissive base64 decoding');
  } finally { globalThis.fetch = original; }
});

test('entry worker requires coordinator and does not parse the large request', async () => {
  const request = new Request('https://relay.invalid/submit', { method: 'POST', body: 'not parsed here' });
  const env = { GITHUB_REPO: 'test/evidence', UPLOAD_COORDINATOR: { idFromName: name => name, get: () => ({ fetch: r => {
    assert.equal(r, request); assert.equal(r.bodyUsed, false); return new Response('forwarded');
  } }) } };
  assert.equal(await (await worker.fetch(request, env)).text(), 'forwarded');
  const failed = await worker.fetch(request, {});
  assert.equal(failed.status, 503); assert.equal(failed.headers.get('retry-after'), '60');
});

test('coordinator bounds pending requests and returns a cooldown without reading the rejected body', async () => {
  let release;
  const coordinator = new UploadCoordinator({}, {});
  coordinator.tail = new Promise(resolve => release = resolve);
  const request = () => new Request('https://relay.invalid/submit', { method: 'POST', body: '{broken' });
  const queued = Array.from({ length: 4 }, () => coordinator.fetch(request()));
  const excess = request();
  const response = await coordinator.fetch(excess);
  assert.equal(response.status, 503); assert.equal(response.headers.get('retry-after'), '30');
  assert.equal(excess.bodyUsed, false);
  release();
  assert.deepEqual((await Promise.all(queued)).map(r => r.status), [400, 400, 400, 400]);
  assert.equal(coordinator.pending, 0);
});
