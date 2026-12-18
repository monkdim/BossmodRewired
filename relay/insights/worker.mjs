const allowed = new Set(['voice','debrief','static','markers','roles','m12beta'])
const enc = new TextEncoder()
const reply = (status, body=null) => new Response(body, {status,headers:{
  'Content-Type':'application/json', 'Cache-Control':'no-store', 'X-Content-Type-Options':'nosniff'
}})

export function metrics(event,day) {
  if (!event || Object.keys(event).sort().join() !== 'day,duty,features,key,version'
    || event.day !== day || typeof event.key !== 'string' || !/^[0-9a-f]{32}$/.test(event.key)
    || typeof event.version !== 'string' || !/^\d{1,4}(\.\d{1,4}){3}$/.test(event.version)
    || !Number.isInteger(event.duty) || event.duty < 0 || event.duty > 65535
    || !Array.isArray(event.features) || event.features.length > allowed.size
    || !event.features.every(f=>allowed.has(f)) || new Set(event.features).size!==event.features.length)
    return null
  const daily=['active','version/'+event.version,...event.features.map(f=>'feature/'+f)]
  if(event.duty)daily.push('duty/'+event.duty)
  return [[day.slice(0,7),'active'],...daily.map(m=>[day,m])]
}

export async function record(env,event,day) {
  const pairs=metrics(event,day)
  if(!pairs)return false
  const key=await crypto.subtle.importKey('raw',enc.encode(env.HASH_KEY),{name:'HMAC',hash:'SHA-256'},false,['sign'])
  const writes=await Promise.all(pairs.map(async ([period,metric])=>{
    const hash=await crypto.subtle.sign('HMAC',key,enc.encode([period,metric,event.key].join('|')))
    const digest=Array.from(new Uint8Array(hash).slice(0,16),x=>x.toString(16).padStart(2,'0')).join('')
    return [period,metric,digest]
  }))
  const result=await counters(env).fetch('https://counters/record',{method:'POST',body:JSON.stringify(writes)})
  if(!result.ok)throw new Error('Could not save counters')
  return true
}

// Use a separate namespace for deployment checks. Clients cannot select it.
const counters=env=>env.COUNTERS.getByName(env.DATASET || 'production')

export class RewiredCounters {
  constructor(ctx) {
    this.storage=ctx.storage
    this.storage.sql.exec(`
-- Each scope uses a different keyed digest. No join key between duties, features or days.
CREATE TABLE IF NOT EXISTS sightings (
  period TEXT NOT NULL,
  metric TEXT NOT NULL,
  digest TEXT NOT NULL,
  PRIMARY KEY(period,metric,digest)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS totals (
  period TEXT NOT NULL,
  metric TEXT NOT NULL,
  n INTEGER NOT NULL,
  PRIMARY KEY(period,metric)
) WITHOUT ROWID;
`)
  }
  async fetch(request) {
    const sql=this.storage.sql
    const path=new URL(request.url).pathname
    if(path==='/summary'){
      const rows=sql.exec('SELECT period,metric,n FROM totals UNION ALL SELECT period,metric,count(*) AS n FROM sightings GROUP BY period,metric ORDER BY period DESC,metric').toArray()
      return reply(200,JSON.stringify(rows))
    }
    if(path==='/record'){
      const rows=await request.json()
      this.storage.transactionSync(()=>{
        for(const row of rows)sql.exec('INSERT OR IGNORE INTO sightings VALUES(?,?,?)',...row)
      })
      return reply(204)
    }
    if(path==='/compact'){
      compact(this.storage,Number(await request.text()))
      return reply(204)
    }
    return reply(404)
  }
}

// Keep yesterday for requests crossing midnight. Replace expired digests with counts.
export function compact(storage,now) {
  const yesterday=new Date(now-86400000).toISOString().slice(0,10)
  const expired='(length(period)=10 AND period<?) OR (length(period)=7 AND period<?)'
  storage.transactionSync(()=>{
    storage.sql.exec('INSERT OR REPLACE INTO totals SELECT period,metric,count(*) FROM sightings WHERE '+expired+' GROUP BY period,metric',yesterday,yesterday.slice(0,7))
    storage.sql.exec('DELETE FROM sightings WHERE '+expired,yesterday,yesterday.slice(0,7))
  })
}
export default {
  async scheduled(event,env) {
    const response=await counters(env).fetch('https://counters/compact',{method:'POST',body:String(event.scheduledTime)})
    if(!response.ok)throw new Error('Compaction failed')
  },
  async fetch(req,env) {
    try {
      const path=new URL(req.url).pathname
      if(path==='/summary' && req.method==='GET'){
        if(!env.READ_KEY || env.READ_KEY.length<32 || req.headers.get('Authorization')!=='Bearer '+env.READ_KEY)return reply(403)
        return await counters(env).fetch('https://counters/summary')
      }
      if(path!=='/event' || req.method!=='POST')return reply(404)
      if(!env.HASH_KEY || env.HASH_KEY.length<32)return reply(503)
      if(req.headers.get('content-type')?.split(';')[0] !=='application/json')return reply(415)
      const length=Number(req.headers.get('content-length'))
      if(!Number.isInteger(length)||length<=0||length>512)return reply(413)
      if(!(await env.LIMITER.limit({key:'ingest'})).success)return reply(429)
      let event
      try {event=await req.json()}catch{return reply(400)}
      return reply(await record(env,event,new Date().toISOString().slice(0,10))?204:400)
    }catch{return reply(503)}
  }
}
