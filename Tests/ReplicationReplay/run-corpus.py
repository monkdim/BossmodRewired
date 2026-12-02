from pathlib import Path
import argparse, json, subprocess, concurrent.futures, hashlib

parser = argparse.ArgumentParser(description="Validate all complete M12S recordings against the built plugin")
parser.add_argument("manifest", help="JSON array with id (SHA256), zone, and replay (absolute log path)")
parser.add_argument("output", type=Path)
parser.add_argument("--game-data", required=True, help="Installed FFXIV game/sqpack directory")
parser.add_argument("--dotnet", default="dotnet")
parser.add_argument("--snapshot", required=True, help="Data repository commit used for this corpus")
args = parser.parse_args()
repo = Path(__file__).resolve().parents[2]
dotnet = args.dotnet
runner = repo/'Tests/ReplicationReplay/bin/Release/net10.0-windows10.0.26100.0/ReplicationReplay.dll'
plugin_hash = hashlib.sha256((repo/'BossMod/bin/Release/BossModRewired.dll').read_bytes()).hexdigest()
runner_plugin_hash = hashlib.sha256((runner.parent/'BossModRewired.dll').read_bytes()).hexdigest()
if plugin_hash != runner_plugin_hash:
 raise SystemExit('Replay runner contains an older plugin DLL. Finish building the plugin and runner before starting the corpus.')
out = args.output
out.mkdir(parents=True, exist_ok=True)
docs = [x for x in json.loads(Path(args.manifest).read_text()) if x['zone'] == 1327]
def run(d):
 p=out/(d['id']+'.json')
 p.unlink(missing_ok=True)  # never reuse a previous report after a failed process
 result=subprocess.run([str(dotnet),str(runner),d['replay'],str(p),args.game_data],capture_output=True,text=True)
 if result.returncode and not p.exists():raise RuntimeError(d['id']+' '+result.stdout[-1000:]+result.stderr[-1000:])
 data=json.loads(p.read_text());data['sha256']=d['id'];data['process_exit']=result.returncode
 bad=[x for x in data['predictions'] if x['action']!=46320 and (not x['candidates'] or x['error']>.3)]
 data['prediction_failures']=bad
 print(d['id'][:12], 'ops',data['operations'],'routes',data['routes'],'bends',data['bent'],'violations',data['violations'],'prediction failures',len(bad),flush=True)
 return data
with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool: results=list(pool.map(run,docs))
summary={'data_snapshot':args.snapshot,'recordings':len(results),'plugin_sha256':plugin_hash,'totals':{k:sum(d[k] for d in results) for k in ['operations','frames','guideFrames','plans','routes','bent','blocked','hidden','visible','violations']},'predicted_resolutions':sum(len(d['predictions']) for d in results),'prediction_failures':[{'sha256':d['sha256'],'events':d['prediction_failures']} for d in results if d['prediction_failures']],'transition_probes':sum(len(d['transitions']) for d in results),'transition_routes':sum(bool(t['path']) for d in results for t in d['transitions']),'recording_results':[{k:v for k,v in d.items() if k not in ['predictions','samples','failures','errors','transitions']} for d in results]}
(out/'summary.json').write_text(json.dumps(summary,indent=2))
print('SUMMARY',json.dumps({k:v for k,v in summary.items() if k!='recording_results'}),flush=True)
if summary['totals']['violations'] or summary['prediction_failures'] or any(d['process_exit'] for d in results):raise SystemExit(1)
if summary['totals']['routes']<500 or summary['transition_routes']<20:raise SystemExit('Insufficient personal-route coverage')
