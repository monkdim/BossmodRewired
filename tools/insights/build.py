"""Build a private, standalone dashboard from three checked Git histories and aggregate JSON."""
import sys, json, subprocess, csv, datetime, os, urllib.request
from pathlib import Path

here=Path(__file__).resolve().parent
repos=['monkdim/BossmodRewired','FFXIV-CombatReborn/BossmodReborn','awgil/ffxiv_bossmod']
reviewed=['82278d953','e9637523d','ad3825c83']
labels=['Rewired','Reborn','Original']
def read(file,default):
    return json.loads(file.read_text(encoding='utf-8-sig')) if file.exists() else default

def history(path):
    raw=subprocess.check_output(['git','-C',str(path),'log','--first-parent','--format=%H%x09%cI%x09%s','HEAD']).decode('utf8','replace')
    return [x.split('\t',2) for x in raw.splitlines()]

def build(history_dir,data,out,offline=False):
    histories=[history(history_dir/(n+'.git')) for n in ('rewired','reborn','original')]
    def ref(i,sha):
        rows=[r for r in histories[i] if r[0].startswith(sha)]
        if len(rows)!=1:raise ValueError('Check mainline reference '+labels[i]+' '+sha)
        commit,stamp,title=rows[0]
        return dict(sha=commit,date=stamp[:10],title=title,url='https://github.com/'+repos[i]+'/commit/'+commit)
    pending=[]
    for i,head in enumerate(reviewed):
        ref(i,head)
        for sha,*_ in histories[i]:
            if sha.startswith(head):break
            pending.append(dict(project=labels[i],**ref(i,sha)))
    def cell(i,s):
        if '|' not in s:return {'label':s or 'No equivalent confirmed'}
        sha,label=s.split('|',1)
        return dict(label=label,**ref(i,sha))
    features=[]
    for title,ours,original,reborn,note in read(here/'features.json',[]):
        cells=[cell(0,ours+'|Rewired' if ours else ''),cell(1,reborn),cell(2,original)]
        features.append(dict(title=title,cells=cells,note=note))
    features.sort(key=lambda r:max(c.get('date','') for c in r['cells']),reverse=True)
    if not offline and os.getenv('INSIGHTS_READ_KEY'):
        req=urllib.request.Request('https://bossmod-rewired-insights.dimaggio-colby.workers.dev/summary',headers={'Authorization':'Bearer '+os.environ['INSIGHTS_READ_KEY']})
        with urllib.request.urlopen(req,timeout=30) as response:
            usage=json.load(response)
        if not isinstance(usage,list) or any(set(x)!=set(['period','metric','n']) for x in usage):raise ValueError('Unexpected result')
        (data/'usage.json').write_text(json.dumps(usage))
    result=dict(heads=[ref(i,h[0][0]) for i,h in enumerate(histories)],features=features,pending=pending,
        github=read(data/'github.json',{}),usage=read(data/'usage.json',[]),names=read(data/'duties.json',{}),
        audit=read(data/'audit.json',[]),auditDate=read(data/'audit-date.json',''))
    out.mkdir(parents=True,exist_ok=True)
    page=(here/'dashboard.html').read_text(encoding='utf-8-sig').replace('/*DATA*/null',json.dumps(result,ensure_ascii=True).replace('<','\\u003c'))
    (out/'Rewired-Insights.html').write_text(page,encoding='utf8')
    with (out/'Rewired-Feature-Commits.csv').open('w',newline='',encoding='utf-8-sig') as f:
        w=csv.writer(f)
        w.writerow(['Feature']+[n+' '+label for n in labels for label in ['date','commit','scope']]+['Review'])
        for r in features:w.writerow([r['title']]+[c.get(k,'') for c in r['cells'] for k in ['date','url','label']]+[r['note']])
    print(len(features),'features,',len(pending),'commits awaiting review')
if __name__=='__main__':build(*map(Path,sys.argv[1:]))
