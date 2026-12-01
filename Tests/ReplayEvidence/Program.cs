using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using BossMod;
AssemblyLoadContext.Default.Resolving += (context, name) => {
 var hooks=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"XIVLauncher","addon","Hooks","dev");
 foreach(var folder in new[]{hooks,Path.GetFullPath("BossMod/bin/Release"),Path.GetFullPath("build")}){
  var path=Path.Combine(folder,name.Name+".dll");if(File.Exists(path))return context.LoadFromAssemblyPath(path);
 }
 return null;
};
EvidenceTests.Run(args);
static class EvidenceTests
{
 static int checks;
 static void Check(bool value,string message){++checks;if(!value)throw new Exception(message);}
 public static void Run(string[] args)
 {
  var settings = new SetupConfig();
  Check(settings.ShareFightData && settings.ShareFullReplayEvidence, "fresh installs default to full sharing");
  using (var oldConfig = JsonDocument.Parse("{\"ShareFightData\":true,\"ShareDecided\":true,\"ShareFullReplayEvidence\":false,\"FullReplaySharingDecided\":false}"))
      settings.Deserialize(oldConfig.RootElement, new JsonSerializerOptions());
  settings.ApplySharingDefaults();
  Check(settings.ShareFightData && settings.ShareFullReplayEvidence, "actual old config migrates to full sharing");
  settings.ShareFightData = settings.ShareFullReplayEvidence = false;
  settings.CompletedEvidenceBackfillVersion = 9;
  settings.CompletedEvidenceBackfillDirectory = "saved-recordings";
  settings.CompletedEvidenceBackfillEndpoint = "https://relay.invalid";
  using (var saved = new MemoryStream())
  {
      using (var writer = new Utf8JsonWriter(saved)) settings.Serialize(writer, new JsonSerializerOptions());
      using var data = JsonDocument.Parse(saved.ToArray());
      var restored = new SetupConfig();
      restored.Deserialize(data.RootElement, new JsonSerializerOptions());
      restored.ApplySharingDefaults();
      Check(!restored.ShareFightData && !restored.ShareFullReplayEvidence, "opt-out survives actual config save/reload");
      Check(restored.CompletedEvidenceBackfillVersion == 9 && restored.CompletedEvidenceBackfillDirectory == "saved-recordings" && restored.CompletedEvidenceBackfillEndpoint == "https://relay.invalid", "backfill checkpoint survives actual config save/reload");
  }
  var output=args.Length>1?Path.GetFullPath(args[1]):Path.Combine(Path.GetTempPath(),"bossmod-evidence-tests-"+Guid.NewGuid().ToString("N"));
  var replay=args.Length>0?ReplayParserLog.ReadOperations(args[0]):Synthetic();
  var artifact=ReplayEvidence.Write(replay,output,"EvidenceRegression",1327);
  var copy=ReplayParserLog.ReadOperations(artifact.ReplayPath);
  var expected=replay.Ops.Where(ReplayEvidence.Includes).ToArray();
  Check(expected.Length==copy.Ops.Count,"all selected events retained");
  Check(replay.GameVersion==copy.GameVersion&&replay.QPF==copy.QPF,"replay header retained");
  var names=replay.Ops.OfType<ActorState.OpCreate>().Select(c=>c.Name).Where(n=>n.Length>2).ToHashSet();
  var actors=new Dictionary<ulong,ulong>();var cids=new Dictionary<ulong,ulong>();
  ulong ActorID(ulong a,ulong b){if(a is 0 or 0xE0000000){Check(a==b,"null actor reference retained");return b;}if(actors.TryGetValue(a,out var found))Check(found==b,"actor reference consistent");else{Check(a!=b,"actor ID anonymized");actors[a]=b;}return b;}
  for(int i=0;i<expected.Length;i++){
   var a=expected[i];var b=copy.Ops[i];Check(a.GetType()==b.GetType(),"event type and ordering retained");
   Check(Math.Abs((a.Timestamp-b.Timestamp).TotalSeconds)<.000001,"event timestamp retained");
   if(a is ActorState.Operation aa&&b is ActorState.Operation bb)ActorID(aa.InstanceID,bb.InstanceID);
   switch(a){
    case ActorState.OpCreate x:var y=(ActorState.OpCreate)b;Check(!names.Contains(y.Name)&&y.Name.StartsWith("Actor "),"names removed");ActorID(x.OwnerID,y.OwnerID);Check(x.PosRot==y.PosRot&&x.OID==y.OID&&x.HitboxRadius==y.HitboxRadius&&x.Type==y.Type&&x.Class==y.Class,"spawn geometry and job exact");break;
    case ActorState.OpRename x:Check(((ActorState.OpRename)b).Name.StartsWith("Actor ") && !names.Contains(((ActorState.OpRename)b).Name),"renames anonymized");break;
    case WorldState.OpMapEffect x:var map=(WorldState.OpMapEffect)b;Check(x.Index==map.Index&&x.State==map.State,"arena event exact");break;
    case ActorState.OpModelState x:Check(x.Value==((ActorState.OpModelState)b).Value,"model animation state exact");break;
    case ActorState.OpHPMP x:Check(x.HPMP.Equals(((ActorState.OpHPMP)b).HPMP),"HP/MP/shield exact");break;
    case ActorState.OpCastInfo x:
     var cast=((ActorState.OpCastInfo)b).Value;Check((x.Value==null)==(cast==null),"cast start/end retained");
     if(x.Value!=null&&cast!=null){ActorID(x.Value.TargetID,cast.TargetID);Check(x.Value.Action==cast.Action&&x.Value.Location==cast.Location&&x.Value.Rotation==cast.Rotation&&x.Value.ElapsedTime==cast.ElapsedTime&&x.Value.TotalTime==cast.TotalTime&&x.Value.Interruptible==cast.Interruptible,"cast start geometry/timing exact");}break;
    case ActorState.OpMove x:Check(x.PosRot==((ActorState.OpMove)b).PosRot,"movement/facing exact");break;
    case ActorState.OpTether x:var t=((ActorState.OpTether)b).Value;Check(x.Value.ID==t.ID,"tether kind retained");ActorID(x.Value.Target,t.Target);break;
    case ActorState.OpTarget x:ActorID(x.Value,((ActorState.OpTarget)b).Value);break;
    case ActorState.OpStatus x:var st=(ActorState.OpStatus)b;Check(x.Index==st.Index&&x.Value.ID==st.Value.ID&&x.Value.Extra==st.Value.Extra&&x.Value.ExpireAt==st.Value.ExpireAt,"status slot, stacks, expiration exact");ActorID(x.Value.SourceID,st.Value.SourceID);break;
    case PartyState.OpModify x:var pm=(PartyState.OpModify)b;ActorID(x.Member.InstanceId,pm.Member.InstanceId);Check(x.Slot==pm.Slot,"party slot retained");if(x.Member.ContentId!=0){Check(x.Member.ContentId!=pm.Member.ContentId,"account ID removed");if(cids.TryGetValue(x.Member.ContentId,out var cid))Check(cid==pm.Member.ContentId,"account alias consistent");else cids[x.Member.ContentId]=pm.Member.ContentId;}break;
    case ActorState.OpCastEvent x:var ce=((ActorState.OpCastEvent)b).Value;Check(x.Value.Action==ce.Action&&x.Value.Rotation==ce.Rotation&&x.Value.TargetPos==ce.TargetPos&&x.Value.Targets.Count==ce.Targets.Count,"cast geometry/action/targets retained");ActorID(x.Value.MainTargetID,ce.MainTargetID);for(int j=0;j<ce.Targets.Count;j++){ActorID(x.Value.Targets[j].ID,ce.Targets[j].ID);for(int k=0;k<ActionEffects.MaxCount;k++)Check(x.Value.Targets[j].Effects[k]==ce.Targets[j].Effects[k],"damage/healing/effects exact");}break;
   }
  }
  using var reconstructed=new MemoryStream();
  using var manifest=JsonDocument.Parse(File.ReadAllBytes(artifact.ManifestPath));var meta=manifest.RootElement.GetProperty("evidence");
  foreach(var part in meta.GetProperty("parts").EnumerateArray()){
   using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(artifact.ManifestPath)!,part.GetProperty("file").GetString()!)));
   var bytes=Convert.FromBase64String(doc.RootElement.GetProperty("data").GetString()!);Check(bytes.Length==part.GetProperty("bytes").GetInt32(),"part length");Check(Convert.ToHexStringLower(SHA256.HashData(bytes))==part.GetProperty("sha256").GetString(),"part checksum");reconstructed.Write(bytes);
  }
  Check(Convert.ToHexStringLower(SHA256.HashData(reconstructed.ToArray()))==artifact.Sha256,"assembled artifact checksum");Check(File.ReadAllBytes(artifact.ReplayPath).SequenceEqual(reconstructed.ToArray()),"local and upload reconstruction byte identical");
  var again=ReplayEvidence.Write(replay,Path.Combine(output,"repeat"),"EvidenceRegression",1327);
  Check(again.Sha256==artifact.Sha256,"re-export is deterministic");
  Check(!meta.GetProperty("excludedOperations").EnumerateObject().Any(p=>p.Name.StartsWith("ActorState.")),"no actor events excluded");
  Console.WriteLine($"Replay evidence: {checks} checks passed; {expected.Length} events retained, {replay.Ops.Count-expected.Length} excluded non-combat operations; {artifact.Bytes} bytes; {artifact.UploadPaths.Length-1} parts.");
  Console.WriteLine(artifact.ManifestPath);
 }
 static Replay Synthetic(){
  var t=new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc);var r=new Replay{QPF=10000000,GameVersion="test"};
  r.Ops.Add(new WorldState.OpFrameStart(new(t,1000,1,.016f,.016f,1),default,default,default){Timestamp=t});
  r.Ops.Add(new ActorState.OpCreate(0x123456,0,0,0,"Private Character",0,ActorType.Player,Class.PLD,100,new(100,0,100,1.5f),1,new(1000,2000,0,10000,10000),true,true,0,0,0){Timestamp=t});
  r.Ops.Add(new ActorState.OpMove(0x123456,new(102,0,103,-1.2f)){Timestamp=t});
  r.Ops.Add(new ActorState.OpStatus(0x123456,0,new(123,2,t.AddSeconds(10),0x123456)){Timestamp=t});
  r.Ops.Add(new ActorState.OpTether(0x123456,new(5,0x123456)){Timestamp=t});
  r.Ops.Add(new ActorState.OpRename(0x123456,"Secret Rename",0){Timestamp=t});
  r.Ops.Add(new PartyState.OpModify(0,new(0x123456789123,0x123456,false)){Timestamp=t});
  r.Ops.Add(new ActorState.OpHPMP(0x123456,new(900,2000,100,7000,10000)){Timestamp=t});
  r.Ops.Add(new ActorState.OpModelState(0x123456,new(2,3,4)){Timestamp=t});
  r.Ops.Add(new WorldState.OpMapEffect(3,0x00020001){Timestamp=t});
  r.Ops.Add(new ActorState.OpCastInfo(0x123456,new(){Action=new(ActionType.Spell,123),TargetID=0x456789,Location=new(99,0,101),Rotation=new(.75f),ElapsedTime=1,TotalTime=4,Interruptible=true}){Timestamp=t});
  var castEvent=new ActorCastEvent(new(ActionType.Spell,123),0x456789,.6f,8,new(99,0,101),55,66,new(.75f));
  castEvent.Targets.Add(new(0x456789,default));
  r.Ops.Add(new ActorState.OpCastEvent(0x123456,castEvent){Timestamp=t});
  r.Ops.Add(new ActorState.OpCastInfo(0x123456,null){Timestamp=t});
  r.Ops.Add(new WorldState.OpUserMarker("Private notes"){Timestamp=t});
  return r;
 }
}
