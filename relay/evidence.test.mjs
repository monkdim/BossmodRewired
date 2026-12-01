import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import worker, { evidenceName } from './worker.js';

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
      result = [...stored.keys()].filter(p => p.startsWith(folder + '/')).map(path => ({ path, name: path.split('/').at(-1) }));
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
