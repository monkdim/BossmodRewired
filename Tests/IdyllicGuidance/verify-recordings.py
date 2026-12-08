"""Compare saved guidance to recorded impacts, independent of the module AOE queries.
Usage: python verify-recordings.py <guidance.json> <idyllic-probe.json> [...pairs]
Only observed markers are verified. Missing coverage is reported, never treated as a pass.
"""
import bisect, datetime, json, math, sys

def time(s): return datetime.datetime.fromisoformat(s).timestamp()
def inside(point, event):
    dx, dz = point[0]-event['pos'][0], point[1]-event['pos'][1]
    distance = math.hypot(dx,dz)
    if event['action']==48789: return distance < 9.8
    dot = (dx*math.sin(event['rot'])+dz*math.cos(event['rot']))/max(distance,1e-9)
    return distance < 59.8 and dot > math.cos(math.pi/4-.005)

reports=[]
for gf, ef in zip(sys.argv[1::2],sys.argv[2::2]):
    guide=json.load(open(gf)); events=json.load(open(ef)); samples=guide['samples']; times=[time(s['at']) for s in samples]
    errors=[]; attacks=0; markers=0; defams=0; stack_targets=0
    for e in events:
        if e['kind']!='event' or e['action'] not in (48789,46358,46360,46361):continue
        t=time(e['at']); idx=bisect.bisect_left(times,t)-1
        if idx<0 or t-times[idx]>3:continue
        plans=samples[idx]['plans']
        if e['action'] in (48789,46358):
            attacks+=1
            for p in plans:
                if p['stage']!='dodge' or p['position'] is None:continue
                markers+=1
                if inside(p['position'],e):errors.append({'at':e['at'],'slot':p['slot'],'action':e['action'],'why':'green pocket inside recorded impact'})
        elif e['action']==46360:
            target=next((a for a in e['assignments'] if a['type']=='spread' and a['target']==e['target']),None)
            own=next((a['slot'] for a in e['party'] if a['id']==e['target']),None)
            if target:
                for p in plans:
                    if p['position'] is None or p['slot']==own or p['stage'] not in ('defamation','avoid-defamation'):continue
                    defams+=1
                    if math.dist(p['position'],target['pos'])<19.5:errors.append({'at':e['at'],'slot':p['slot'],'why':'marker overlaps another recorded defamation'})
        else:
            for p in plans:
                if p['position'] is not None and p['stage']=='stack' and 'join the stack' in p['instruction']:
                    stack_targets+=1
                    if not any(math.dist(p['position'],a['pos'])<5.5 for a in e['assignments'] if a['type']=='stack'):
                        errors.append({'at':e['at'],'slot':p['slot'],'why':'join marker outside recorded live stacks'})
    reports.append({'recording':gf,'storedAttacksWithRecentPlans':attacks,'storedAttackMarkerChecks':markers,'otherDefamationChecks':defams,'liveStackChecks':stack_targets,'errors':errors})
print(json.dumps(reports,indent=2))
sys.exit(any(r['errors'] or r['storedAttackMarkerChecks']==0 for r in reports))
