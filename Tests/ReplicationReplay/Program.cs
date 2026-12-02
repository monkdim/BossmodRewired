using System.Runtime.Loader;
using System.Reflection;
using System.Text.Json;
using BossMod;
using BossMod.Components;
using BossMod.Dawntrail.Savage.M12S2Lindwurm;
AssemblyLoadContext.Default.Resolving += (context,name) => {
 foreach(var folder in new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"XIVLauncher","addon","Hooks","dev"),Path.GetFullPath("BossMod/bin/Release"),AppContext.BaseDirectory}) {
  var path=Path.Combine(folder,name.Name+".dll");if(File.Exists(path))return context.LoadFromAssemblyPath(path);
 }return null;
};
Run.Go(args);
static class Run {
 public static void Go(string[] args){
 Service.Config.Initialize();
 Service.LuminaGameData=new Lumina.GameData(args[2]);
 var replay=ReplayParserLog.ReadOperations(args[0]);var player=new ReplayPlayer(replay);M12S2TheLindwurm? module=null;int frames=0,rep2=0,plans=0,routes=0,bent=0,blocked=0,hidden=0,visible=0,violations=0;
 var predictions=new List<object>();var samples=new List<object>();var nowNext=DateTime.MinValue;var errors=new List<string>();var failures=new List<object>();
 var transitions=new List<object>();WPos? transitionStart=null;
 Service.LogHandlerDebug=msg=>{if(msg.Contains("error",StringComparison.OrdinalIgnoreCase))errors.Add(msg);};
 float D(WPos a,WPos b)=>MathF.Sqrt((a-b).LengthSq());
 using var subscription=player.WorldState.Actors.CastEvent.Subscribe((caster,spell)=>{
  if(module==null)return;var action=spell.Action.ID;
  if(action is not (46317 or 48099 or 47394 or 48733 or 46320))return;
  var aoes=module.Components.FirstOrDefault(c=>c.GetType().Name=="Replication2ReenactmentAOEs") as GenericAOEs;
  var towers=module.Components.FirstOrDefault(c=>c.GetType().Name=="Replication2ReenactmentTowers") as GenericTowers;
  if(action==48733 && towers?.Towers.Count==2)transitionStart=caster.Position;
  if(aoes==null&&towers==null)return;
  var candidates=new List<(WPos P,DateTime T)>();
  if(action is 48733 or 46320 && towers!=null)candidates.AddRange(towers.Towers.Select(t=>(t.Position,t.Activation)));
  else if(aoes!=null)foreach(var a in aoes.ActiveAOEs(0,module.PrimaryActor))
   if(action==47394&&a.Shape is AOEShapeCone || action==48099&&a.Shape is AOEShapeCircle ci&&ci.Radius>10 || action==46317&&a.Shape is AOEShapeCircle cj&&cj.Radius<10)candidates.Add((a.Origin,a.Activation));
  var best=candidates.OrderBy(c=>Math.Min(D(c.P,caster.Position),D(c.P,spell.TargetXZ))).FirstOrDefault();
  if(action!=46320&&candidates.Count>0&&Math.Min(D(best.P,caster.Position),D(best.P,spell.TargetXZ))>.3){
   var st=module.Components.First(c=>c.GetType().Name=="Replication2Staging");var ty=st.GetType();
   var ps=(Array)ty.GetField("PlayersBySlot")!.GetValue(st)!;var wurms=(Array)ty.GetField("WurmsBySlot")!.GetValue(st)!;
   var rows=new List<object>();for(int s=0;s<8;s++){var p=ps.GetValue(s);var w=wurms.GetValue(s);if(p==null)continue;var clone=(Actor)p.GetType().GetField("Actor")!.GetValue(p)!;rows.Add(new{slot=s,job=module.Raid[s]?.Class.ToString(),dead=module.Raid[s]?.IsDead,clone=new[]{clone.Position.X,clone.Position.Z},shape=w?.GetType().GetField("Shape")?.GetValue(w)?.ToString(),role=w?.GetType().GetField("AssignedRole")?.GetValue(w)?.ToString()});}
   failures.Add(new{at=player.WorldState.CurrentTime,reason="prediction diagnostic",assignments=rows});
  }
  predictions.Add(new{at=player.WorldState.CurrentTime,action,seq=spell.GlobalSequence,candidates=candidates.Count,error=candidates.Count>0?Math.Min(D(best.P,caster.Position),D(best.P,spell.TargetXZ)):-1,seconds=candidates.Count>0?(player.WorldState.CurrentTime-best.T).TotalSeconds:0,origin=new[]{caster.Position.X,caster.Position.Z},target=new[]{spell.TargetXZ.X,spell.TargetXZ.Z},predicted=new[]{best.P.X,best.P.Z}});
 });
 while(player.TickForward()) {
  var ws=player.WorldState;
  if(module!=null && (ws.Actors.Find(module.PrimaryActor.InstanceID)==null || module.CheckReset())){module.Dispose();module=null;}
  if(module==null){var boss=ws.Actors.FirstOrDefault(a=>a.OID==19202 && a.IsTargetable && a.InCombat);if(boss!=null)module=new(ws,boss);}
  if(module!=null){module.Update();var guide=module.Components.FirstOrDefault(c=>c.GetType().Name=="BananaCodexGuidance");if(guide!=null){
   ++rep2;
   if(transitionStart is {} from){
    var gt=guide.GetType();var towers=module.Components.FirstOrDefault(c=>c.GetType().Name=="Replication2ReenactmentTowers") as GenericTowers;
    if(towers?.Towers.Count==1)foreach(var (slot,actor) in ws.Party.WithSlot()){
     if(actor.IsDead)continue;var role=(Replication2Role?)gt.GetMethod("Role",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(guide,[slot]);
     if(role==null||role.Value.IsCone||role.Value.IsStack)continue;
     if(!(bool)gt.GetMethod("HasAssignment")!.Invoke(guide,[slot])!)continue;
     var old=actor.PosRot;actor.PosRot.X=from.X;actor.PosRot.Z=from.Z;
     try{
      var target=towers.Towers[0].Position;
      var rr=gt.GetMethod("Route",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(guide,[slot,actor,target])!;
      var path=(WPos[])rr.GetType().GetProperty("Points")!.GetValue(rr)!;
      transitions.Add(new{at=ws.CurrentTime,slot,from=new[]{from.X,from.Z},target=new[]{target.X,target.Z},deadline=(towers.Towers[0].Activation-ws.CurrentTime).TotalSeconds,path=path.Select(p=>new[]{p.X,p.Z}).ToArray()});
     }finally{actor.PosRot=old;}
    }
    transitionStart=null;
   }
   if(ws.CurrentTime>=nowNext){nowNext=ws.CurrentTime.AddSeconds(.5);var gt=guide.GetType();var step=gt.GetField("_step",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(guide)!.ToString();
    if(step is "Replay" or "Netherwrath") foreach(var (slot,actor) in ws.Party.WithSlot()){
     if(actor.IsDead)continue;
     var plan=((WPos?,string))gt.GetMethod("Destination",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(guide,[slot,actor])!;
     if(plan.Item1 is not {} target)continue;++plans;
     var result=gt.GetMethod("Route",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(guide,[slot,actor,target])!;
     var path=(WPos[])result.GetType().GetProperty("Points")!.GetValue(result)!;
     if(path.Length==0)++blocked;else++routes;if(path.Length>2)++bent;
     if(path.Length>0){
      if(D(path[0],actor.Position)>.3 || D(path[^1],target)>.01){++violations;failures.Add(new{at=ws.CurrentTime,slot,reason="endpoints"});}
      var elapsed=0f;
      var hazards=module.Components.OfType<GenericAOEs>().Where(c=>c.GetType().Name=="Replication2ReenactmentAOEs").SelectMany(c=>c.ActiveAOEs(slot,actor).ToArray()).ToArray();
      var proteans=module.Components.OfType<GenericBaitAway>().Where(c=>c.GetType().Name=="Replication2ReenactmentScaldingWaves").SelectMany(c=>c.CurrentBaits).Where(b=>b.Target!=actor&&!b.Target.IsDead).ToArray();
      var bossRadius=Math.Max(5,module.PrimaryActor.HitboxRadius)+.25f;
      for(int i=1;i<path.Length;++i){var a=path[i-1];var b=path[i];var length=D(a,b);var count=Math.Max(1,(int)MathF.Ceiling(length/.1f));
       for(int j=0;j<=count;++j){var p=a+((float)j/count)*(b-a);if(!module.Bounds.Contains(p-module.Center)){++violations;failures.Add(new{at=ws.CurrentTime,slot,reason="bounds"});}
        if(step=="Replay"&&D(p,module.PrimaryActor.Position)<bossRadius+.63f){var previous=a+((float)Math.Max(0,j-1)/count)*(b-a);if(D(a,module.PrimaryActor.Position)>=bossRadius+.65f||D(p,module.PrimaryActor.Position)+.001f<D(previous,module.PrimaryActor.Position)){++violations;failures.Add(new{at=ws.CurrentTime,slot,reason="boss shortcut",a=new[]{a.X,a.Z},b=new[]{b.X,b.Z},point=new[]{p.X,p.Z},prev=new[]{previous.X,previous.Z},boss=new[]{module.PrimaryActor.Position.X,module.PrimaryActor.Position.Z},bossRadius});}}
        foreach(var h in proteans)if(ws.CurrentTime.AddSeconds(elapsed+length*j/count/5.5f+.85)>=h.Activation&&h.Shape.Distance(h.Source.Position,h.Rotation).Distance(p)<.63f){++violations;failures.Add(new{at=ws.CurrentTime,slot,reason="live protean",distance=h.Shape.Distance(h.Source.Position,h.Rotation).Distance(p),point=new[]{p.X,p.Z},start=new[]{a.X,a.Z},end=new[]{b.X,b.Z},source=new[]{h.Source.Position.X,h.Source.Position.Z},rotation=h.Rotation.Rad,activation=h.Activation,elapsed=elapsed+length*j/count/5.5f,cached=result.GetType().GetProperty("Calculated")!.GetValue(result)});}
        foreach(var h in hazards)if(ws.CurrentTime.AddSeconds(elapsed+length*j/count/5.5f+.85)>=h.Activation && h.Shape.Distance(h.Origin,h.Rotation).Distance(p)<.63f){++violations;failures.Add(new{at=ws.CurrentTime,slot,reason="hazard",distance=h.Shape.Distance(h.Origin,h.Rotation).Distance(p),point=new[]{p.X,p.Z},activation=h.Activation,shape=h.Shape.ToString()});}
       }elapsed+=length/5.5f;
      }
      var deadline=(float)gt.GetMethod("Deadline",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(guide,[slot,actor,target])!;
      if(elapsed>deadline+.16f){++violations;failures.Add(new{at=ws.CurrentTime,slot,reason="arrival deadline",elapsed,deadline});}
     }
     foreach(var component in module.Components.OfType<GenericAOEs>())foreach(var a in component.ActiveAOEs(slot,actor)){
      var show=module.ShouldDrawMechanic(slot,actor,a.Shape,a.Origin,a.Rotation);if(show)++visible;else++hidden;
      if(!show&&(a.Check(actor.Position)||a.Check(target))){++violations;failures.Add(new{at=ws.CurrentTime,slot,reason="hidden danger"});}
     }
     if(args.Length>3)samples.Add(new{at=ws.CurrentTime,slot,step,target=new[]{target.X,target.Z},instruction=plan.Item2,path=path.Select(p=>new[]{p.X,p.Z}).ToArray()});
    }
   }
  }}
  ++frames;
 }
 var report=new{source=Path.GetFileName(args[0])=="combat.log"?Path.GetFileName(Path.GetDirectoryName(args[0])):Path.GetFileNameWithoutExtension(args[0]),operations=replay.Ops.Count,frames,guideFrames=rep2,plans,routes,bent,blocked,hidden,visible,violations,predictions,errors=errors.Distinct().ToArray(),failures,samples,transitions};
 File.WriteAllText(args[1],JsonSerializer.Serialize(report));Console.WriteLine(JsonSerializer.Serialize(new{frames,rep2,plans,routes,bent,blocked,hidden,violations,predictions=predictions.Count,errors=errors.Count}));module?.Dispose();
 if(violations!=0)throw new Exception($"{violations} route/display invariants failed; inspect {args[1]}");
 }
}
