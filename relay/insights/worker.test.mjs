import { readFileSync } from 'node:fs'
import { DatabaseSync } from 'node:sqlite'
import { test } from 'node:test'
import assert from 'node:assert/strict'
import worker, {RewiredCounters,record,metrics} from './worker.mjs'

const db=new DatabaseSync(':memory:')
const storage={
  sql:{exec:(query,...args)=>{
    if(query.includes('CREATE TABLE'))return db.exec(query)
    const rows=db.prepare(query).all(...args)
    return {toArray:()=>rows}
  }},
  transactionSync:fn=>{
    db.exec('BEGIN')
    try {fn();db.exec('COMMIT')} catch(e){db.exec('ROLLBACK');throw e}
  }
}
const obj=new RewiredCounters({storage})
const env={READ_KEY:'a'.repeat(36),HASH_KEY:'b'.repeat(36),
  COUNTERS:{getByName:()=>({fetch:(url,opts)=>obj.fetch(new Request(url,opts))})},
  LIMITER:{limit:()=>({success:true})}}
const day='2026-12-17'
const msg={day,version:'1.41.0.0',key:'1'.repeat(32),duty:100,features:['voice','static']}
const summary=async()=>await (await worker.fetch(new Request('https://example.org/summary',{headers:{authorization:'Bearer '+env.READ_KEY}}),env)).json()

test('schema rejects private fields, malformed input and backdating',async()=>{
  for(const patch of [{name:'someone'},{player:1},{duty:-1},{version:'chat'},{features:['voice','voice']},{features:['secret']},{key:'hey'},{day:'2026-01-01'}])
    assert.equal(metrics({...msg,...patch},day),null)
  assert.equal((await worker.fetch(new Request('https://example.org/summary'),env)).status,403)
  assert.equal((await worker.fetch(new Request('https://example.org/event',{method:'POST',body:'bad'}),env)).status,415)
})
test('retry, two installs, two days, month rollover, feature and duty deduplication',async()=>{
  for(const event of [msg,msg,{...msg,duty:0},{...msg,duty:200},{...msg,key:'2'.repeat(32),features:[]},{...msg,day:'2026-12-18'},{...msg,day:'2027-01-01',key:'3'.repeat(32)}])
    assert.ok(await record(env,event,event.day))
  const rows=await summary()
  function value(d,m){return rows.find(r=>r.period===d&&r.metric===m)?.n}
  assert.equal(value(day,'active'),2)
  assert.equal(value('2026-12','active'),2)
  assert.equal(value('2027-01','active'),1)
  assert.equal(value(day,'feature/voice'),1)
  assert.equal(value(day,'duty/100'),2)
  assert.equal(value(day,'duty/0'),undefined)
  assert.equal(value(day,'version/1.41.0.0'),2)
  assert.ok(!JSON.stringify(rows).includes('digest'))
  const hashes=db.prepare('SELECT digest FROM sightings').all().map(s=>s.digest)
  assert.equal(hashes.length,new Set(hashes).size)
  assert.ok(!hashes.includes(msg.key))
  await worker.scheduled({scheduledTime:Date.parse('2027-01-03T00:00Z')},env)
  assert.deepEqual(await summary(),rows)
  assert.equal(db.prepare("SELECT COUNT(*) n FROM sightings WHERE period LIKE '2026%'").get().n,0)
})
test('valid HTTP event is accepted',async()=>{
  const body=JSON.stringify({...msg,day:new Date().toISOString().slice(0,10)})
  const result=await worker.fetch(new Request('https://example.org/event',{method:'POST',body,headers:{'content-type':'application/json','content-length':String(body.length)}}),env)
  assert.equal(result.status,204)
})

test('public callers cannot access internal writes or bypass the rate limit',async()=>{
  for(const path of ['/compact','/record'])assert.equal((await worker.fetch(new Request('https://example.org'+path,{method:'POST'}),env)).status,404)
  const limited={...env,LIMITER:{limit:()=>({success:false})}}
  assert.equal((await worker.fetch(new Request('https://example.org/event',{method:'POST',headers:{'content-type':'application/json','content-length':'2'},body:'{}'}),limited)).status,429)
})

test('documented schema matches the deployed object',()=>{
  const schema=readFileSync(new URL('./schema.sql',import.meta.url),'utf8').trim().replaceAll('\r','')
  assert.ok(readFileSync(new URL('./worker.mjs',import.meta.url),'utf8').replaceAll('\r','').includes(schema))
})
