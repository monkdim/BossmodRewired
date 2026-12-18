"""Collect aggregate GitHub counts only. Run daily with a local private output directory."""
from datetime import datetime, timezone
import json, os, sys, urllib.request, urllib.error
from pathlib import Path

def collect(folder):
    now = datetime.now(timezone.utc)
    path = folder / 'github.json'
    history = json.loads(path.read_text()) if path.exists() else {'clones': {}, 'downloads': {}, 'releases': {}}
    def get(resource):
        url = 'https://api.github.com/repos/monkdim/BossmodRewired/' + resource
        headers = {'User-Agent':'Rewired-Insights', 'Accept':'application/vnd.github+json'}
        if os.getenv('GITHUB_TOKEN'):
            headers['Authorization'] = 'Bearer ' + os.environ['GITHUB_TOKEN']
        with urllib.request.urlopen(urllib.request.Request(url,headers=headers),timeout=30) as r:
            return json.load(r)
    releases = {}
    for page in range(1,101):
        batch = get('releases?per_page=100&page='+str(page))
        for r in batch:
            if r['draft'] or not r['published_at']:continue
            for asset in r['assets']:
                if asset['name']=='latest.zip':
                    releases[r['tag_name']]={'published':r['published_at'],'count':asset['download_count'],'asset':asset['id']}
        if len(batch)<100:break
    if not releases:raise RuntimeError('Missing release assets')
    history['releases'] = releases
    day=now.date().isoformat()
    history['downloads'][day]={tag:r['count'] for tag,r in releases.items()}
    history['asOf']=now.isoformat(timespec='minutes')
    try:
        data=get('traffic/clones?per=day')
        for v in data['clones']:
            history['clones'][v['timestamp'][:10]]=[v['count'],v['uniques']]
        history['clonesAsOf']=history['asOf']
    except urllib.error.HTTPError as error:
        if error.code not in (401,403,404):raise
        print('Clone data unavailable. GitHub status',error.code)
    folder.mkdir(exist_ok=True,parents=True)
    temp=path.with_suffix('.tmp')
    temp.write_text(json.dumps(history,sort_keys=True))
    temp.replace(path)
    print(len(releases),'releases,',sum(v['count'] for v in releases.values()),'ZIP downloads,',len(history['clones']),'clone days on file')
if __name__=='__main__':collect(Path(sys.argv[1]))
