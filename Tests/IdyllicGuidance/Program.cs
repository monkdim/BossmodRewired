using System.Runtime.Loader;
using System.Text.Json;
using BossMod;
using BossMod.Components;
using BossMod.Dawntrail.Savage.M12S2Lindwurm;
AssemblyLoadContext.Default.Resolving += (ctx,n)=> { var p=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"XIVLauncher","addon","Hooks","dev",n.Name+".dll");return File.Exists(p)?ctx.LoadFromAssemblyPath(p):null;};
Service.Config.Initialize();Service.LuminaGameData=new Lumina.GameData(args[^1]);
BossModule.WindowConfig.M12SBetaGuidance = args.Contains("--beta");
if(args[0]=="--checks"){Checks.Run();return;}
var replay=ReplayParserLog.ReadOperations(args[0]);var player=new ReplayPlayer(replay);var ws=player.WorldState;M12S2TheLindwurm? module=null;
var moduleErrors=new List<string>();var errors=new List<string>();var stages=new Dictionary<string,int>();var samples=new List<object>();var count=0;var next=DateTime.MinValue;var previous="";
object? V(object x,string name)=>x.GetType().GetProperty(name)?.GetValue(x)??x.GetType().GetField(name)?.GetValue(x);
// Explicit test role layout, not an inference of the uploader's actual assignments.
var fixtureParty="";
while(player.TickForward())
{
 var roster=ws.Party.WithSlot(true).OrderBy(p=>p.Item2.Class).ThenBy(p=>p.Item1).ToArray();
 var signatureParty=string.Join(";",roster.Select(p=>$"{p.Item2.InstanceID}:{p.Item2.Class}"));
 if(signatureParty!=fixtureParty)
 {
  fixtureParty=signatureParty;var cfg=Service.Config.Get<PartyRolesConfig>();cfg.Assignments.Clear();
  foreach(var group in roster.GroupBy(p=>p.Item2.Role))
  {
   var start=group.Key switch{Role.Tank=>0,Role.Healer=>2,Role.Melee=>4,Role.Ranged=>6,_=>-1};
   if(start<0||group.Count()!=2)continue;
   var i=0;foreach(var(slot,pc)in group)cfg.Assignments[ws.Party.Members[slot].ContentId]=(PartyRolesConfig.Assignment)(start+i++);
  }
 }
 if(module!=null&&(ws.Actors.Find(module.PrimaryActor.InstanceID)==null||module.CheckReset())){module.Dispose();module=null;}
 if(module==null){var a=ws.Actors.FirstOrDefault(a=>a.OID==19202&&a.InCombat&&a.IsTargetable);if(a!=null){module=new(ws,a);module.Error.Subscribe((_,c,message)=>moduleErrors.Add($"{ws.CurrentTime:O} {c?.GetType().Name}: {message}"));}}
 module?.Update();
 if(module==null||ws.CurrentTime<next)continue;next=ws.FutureTime(.2);
 var guide=module.Components.FirstOrDefault(c=>c.GetType().Name=="IdyllicDreamGuidance");if(guide==null)continue;
 var snapshots=new List<object>();
 foreach(var(slot,pc)in ws.Party.WithSlot())
 {
  var plan=guide.GetType().GetMethod("GetPlan")!.Invoke(guide,[slot,pc])!;var stage=(string?)V(plan,"Stage")??"";var text=(string?)V(plan,"Instruction")??"";var point=V(plan,"Position")as WPos?;
  if (M12Readability.Enabled)
  {
   var hints=new BossComponent.TextHints();
   guide.AddHints(slot,pc,hints);
   var now=hints.GuidanceNow??"";
   var blocked=V(plan,"Blocked") as WPos?;
   if (blocked is {} red && (point!=null || !module.Arena.InBounds(red) || guide is not IM12PersonalGuide g || !g.PersonalDestinationBlocked(slot,pc) || g.PersonalDestination(slot,pc)!=red))
    errors.Add("Covered destination wasn't retained as blocked");
   if (stage=="stack" && now.Contains("JOIN ") && (now.Contains("EAST") != text.Contains("EAST")))
    errors.Add("Stack side changed with carrier position");
   if (stage=="tether" && now.Contains("TETHER") && !now.Contains("STACK") && !now.Contains("DEFAMATION")) errors.Add("Missing tether shape");
  }
  if(stage.Length>0)stages[stage]=stages.GetValueOrDefault(stage)+1;
  if(point is {} p)
  {
   ++count;
   // Independently inspect the module's active danger shapes rather than calling guide.Clear.
   if(!module.Arena.InBounds(p))errors.Add($"{ws.CurrentTime:O}: {slot} {stage} outside arena");
   foreach(var c in module.Components.OfType<GenericAOEs>())foreach(var a in c.ActiveAOEs(slot,pc))if(a.Risky&&a.Check(p))errors.Add($"{ws.CurrentTime:O}: {slot} {stage} overlaps {c.GetType().Name}");
   foreach(var c in module.Components.OfType<UniformStackSpread>().Where(c=>c.GetType().Name=="IdyllicDreamWurmStackSpread"))foreach(var spread in c.Spreads)if(spread.Target!=pc&&!spread.Target.IsDead&&p.InCircle(spread.Target.Position,20))errors.Add($"{ws.CurrentTime:O}: {slot} {stage} overlaps other defamation");
  }
  snapshots.Add(new{slot,job=pc.Class.ToString(),stage,instruction=text,position=point is {} q?new[]{q.X,q.Z}:null});
 }
 var signature=JsonSerializer.Serialize(snapshots);if(signature!=previous){samples.Add(new{at=ws.CurrentTime,plans=snapshots});previous=signature;}
}
module?.Dispose();File.WriteAllText(args[1],JsonSerializer.Serialize(new{markerChecks=count,stages,errors,moduleErrors,samples}));Console.WriteLine($"{count} personal-marker checks; {errors.Count} failures; stages: {string.Join(",",stages.Keys)}");if(errors.Count>0)Environment.ExitCode=1;
