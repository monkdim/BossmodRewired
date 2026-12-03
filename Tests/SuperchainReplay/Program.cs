using System.Runtime.Loader;
using System.Text.Json;
using System.Collections;
using BossMod;
using BossMod.Components;
using BossMod.Dawntrail.Savage.M12S2Lindwurm;
AssemblyLoadContext.Default.Resolving += (ctx,n)=> { var p=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"XIVLauncher","addon","Hooks","dev",n.Name+".dll");return File.Exists(p)?ctx.LoadFromAssemblyPath(p):null;};
if(args[0]=="--checks"){Service.LuminaGameData=new Lumina.GameData(args[1]);Checks.Run();return;}
Service.Config.Initialize();Service.LuminaGameData=new Lumina.GameData(args[2]);
var replay=ReplayParserLog.ReadOperations(args[0]);var player=new ReplayPlayer(replay);var ws=player.WorldState;M12S2TheLindwurm? module=null;var rows=new List<object>();
object? Field(object? o,string n)=>o?.GetType().GetField(n)?.GetValue(o) ?? o?.GetType().GetProperty(n)?.GetValue(o);
object P(WPos p)=>new[]{p.X,p.Z};
BossComponent? Comp(string n)=>module?.Components.FirstOrDefault(c=>c.GetType().Name==n);
object A(Actor a)=>new{model=a.ModelState.ModelState,anim1=a.ModelState.AnimState1,anim2=a.ModelState.AnimState2,eventState=a.EventState,id=a.InstanceID,oid=a.OID,pos=P(a.Position),rot=a.Rotation.Rad,dead=a.IsDead,job=a.Class.ToString(),hp=a.HPMP.CurHP,status=a.Statuses.Where(s=>s.ID!=0).Select(s=>s.ID).ToArray()};
object? Mana(){var c=Comp("ManaSphere");if(c==null)return null;return new{reliable=Field(c,"PopReliable"),swap=Field(c,"SwapDone"),spheres=((IEnumerable)Field(c,"AllSpheres")!).Cast<object>().Select(s=>new{actor=A((Actor)Field(s,"Actor")!),shape=Field(s,"Shape")!.ToString(),origin=P((WPos)Field(s,"Origin")!),side=Field(s,"Side"),order=Field(s,"Order"),popped=Field(s,"Popped"),absorbed=Field(s,"Absorbed")}).ToArray()};}
GenericAOEs.AOEInstance[] AOEs()=>Comp("BloodWakeningReplay") is GenericAOEs c?c.ActiveAOEs(0,ws.Party[0]??module!.PrimaryActor).ToArray():[];
object[] Zones()=>AOEs().Select(a=>(object)new{shape=a.Shape.ToString(),origin=P(a.Origin),rotation=a.Rotation.Rad,at=a.Activation}).ToArray();
object? Plan(int slot, Actor pc) {var guide=Comp("SuperchainGuidance");if(guide==null)return null;var plan=guide.GetType().GetMethod("GetPlan")!.Invoke(guide,[slot,pc]);var point=Field(plan,"Position") as WPos?;return new{stage=Field(plan,"Stage"),instruction=Field(plan,"Instruction"),point=point.HasValue?P(point.Value):null,clear=point.HasValue?AOEs().All(a=>!a.Check(point.Value)):true};}
object[] Hints()=>ws.Party.WithSlot().Select(p=>{var hints=new BossComponent.TextHints();foreach(var c in module?.Components??[])c.AddHints(p.Item1,p.Item2,hints);return (object)new{slot=p.Item1,actor=A(p.Item2),plan=Plan(p.Item1,p.Item2),hints=hints.Select(h=>h.Item1).ToArray()};}).ToArray();
void Emit(string kind,Actor caster,object? data=null)=>rows.Add(new{kind,at=ws.CurrentTime,caster=A(caster),data,mana=Mana(),aoes=Zones(),players=Hints()});
using var start=ws.Actors.CastStarted.Subscribe(a=>{if(a.CastInfo is {} c&&c.Action.ID is 46331 or 46336 or 46341 or 46379 or 46380)Emit("cast",a,new{action=c.Action.ID,duration=c.NPCRemainingTime});});
using var status=ws.Actors.StatusGain.Subscribe((a,i)=>{var s=a.Statuses[i];if(s.ID is 4769 or 4770 or 4771)Emit("status",a,new{id=s.ID,expires=s.ExpireAt});});
using var ev=ws.Actors.CastEvent.Subscribe((a,s)=>{
 if(s.Action.ID is not (46331 or 46332 or 46333 or 46334 or 46335 or 46336 or 46337 or 46338 or 46339 or 46340 or 46343 or 46344 or 46381))return;
 var active=AOEs();var matching=active.Where(z=>s.Action.ID switch {46337=>z.Shape is AOEShapeCircle,46338=>z.Shape is AOEShapeDonut,46339 or 46340=>z.Shape is AOEShapeCone && Math.Abs((z.Rotation-a.Rotation).Normalized().Rad)<.1f,_=>false}).OrderBy(z=>(z.Origin-a.Position).LengthSq()).ToArray();
 Emit("event",a,new{action=s.Action.ID,seq=s.GlobalSequence,target=s.MainTargetID,location=P(s.TargetXZ),matches=matching.Length,best=matching.Length>0?new{distance=(matching[0].Origin-a.Position).Length(),timing=(ws.CurrentTime-matching[0].Activation).TotalSeconds}:null,hits=s.Targets.Select(t=>new{id=t.ID,effects=t.Effects.AsSpan().ToArray().Where(e => (int)e.Type != 0).Select(e=>new{type=e.Type.ToString(),value=e.Value}).ToArray()}).ToArray()});
});
bool Sphere(Actor a)=>a.OID is >=19206 and <=19209;
using var model=ws.Actors.ModelStateChanged.Subscribe(a=>{if(Sphere(a))Emit("sphere-model",a);});
using var state=ws.Actors.EventStateChanged.Subscribe(a=>{if(Sphere(a))Emit("sphere-state",a);});
using var timeline=ws.Actors.PlayActionTimelineEvent.Subscribe((a,id)=>{if(Sphere(a))Emit("sphere-timeline",a,id);});
using var anim=ws.Actors.EventObjectAnimation.Subscribe((a,p1,p2)=>{if(Sphere(a))Emit("sphere-anim",a,new[]{p1,p2});});
var previous="";var planPrevious="";var nextSample=DateTime.MinValue;var errors=new List<string>();var frames=0;var safeChecks=0;
while(player.TickForward()){
 ++frames;
 if(module!=null&&(ws.Actors.Find(module.PrimaryActor.InstanceID)==null||module.CheckReset())){module.Dispose();module=null;}
 if(module==null){var a=ws.Actors.FirstOrDefault(a=>a.OID==19202&&a.InCombat&&a.IsTargetable);if(a!=null)module=new(ws,a);}
 module?.Update();
 var sig=JsonSerializer.Serialize(Zones());if(sig!=previous){if(module!=null&&(sig!="[]"||previous!=""&&previous!="[]"))Emit("overlay",module.PrimaryActor);previous=sig;}
 if(module!=null&&Comp("SuperchainGuidance") is {} guide&&ws.CurrentTime>=nextSample){nextSample=ws.FutureTime(.2);var plans=ws.Party.WithSlot().Select(p=>Plan(p.Item1,p.Item2)).ToArray();var psig=JsonSerializer.Serialize(plans);if(psig!=planPrevious){Emit("guidance",module.PrimaryActor);planPrevious=psig;}
 foreach(var (slot,pc) in ws.Party.WithSlot()){var plan=guide.GetType().GetMethod("GetPlan")!.Invoke(guide,[slot,pc]);if(Field(plan,"Position") is WPos spot){++safeChecks;if(!module.Arena.InBounds(spot)||AOEs().Any(a=>a.Check(spot)))errors.Add($"{ws.CurrentTime:O} slot {slot} unsafe {Field(plan,"Stage")} marker {spot}");}}
 }
}
module?.Dispose();File.WriteAllText(args[1],JsonSerializer.Serialize(rows));File.WriteAllText(args[1]+".checks.json",JsonSerializer.Serialize(new{frames,safeChecks,errors}));Console.WriteLine($"{rows.Count} observations; {safeChecks} green-marker checks; {errors.Count} failures");if(errors.Count>0)Environment.ExitCode=1;

