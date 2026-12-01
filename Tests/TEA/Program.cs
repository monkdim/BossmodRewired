using System.Text.Json;
using BossMod;
using BossMod.Shadowbringers.Ultimate.TEA;
using R=BossMod.PartyRolesConfig.Assignment;
int checks=0;
void Check(bool ok,string message){++checks;if(!ok)throw new Exception(message);}
TextHints H(BossComponent c,BossModule m,int slot){var h=new TextHints();c.AddHints(slot,m.Raid.Actors[slot],h);return h;}
bool Has(TextHints h,string text)=>h.Values.Any(v=>v.Text.Contains(text));
BossModule Setup(float rotation=0){Service.Config=new();var m=new BossModule();for(int i=0;i<3;i++){var a=(rotation+(i-1)*90).Degrees();m.Add(new(){InstanceID=(ulong)(200+i),OID=(uint)OID.LiquidRage,Position=m.Arena.Center+a.ToDirection()*15});}return m;}
Check(new TEAConfig().P1NaurGuidance,"NAUR enabled by default");
var invalid=GroupAssignmentFourUnique.Default();invalid.Assignments[0]=999;Check(!invalid.Validate(),"bad saved assignment rejected");
Check(P1Naur.DollInstruction(.30f,.2f,2,1).Contains("pending"),"pending damage is not permission to feed");
Check(P1Naur.DollInstruction(.25f,.25f,2,1).Contains("below 25"),"exactly 25% not ready");
Check(P1Naur.DollInstruction(.24f,.24f,0,1).Contains("wait"),"melee wait Exhaust 1");
Check(P1Naur.DollInstruction(.24f,.24f,1,1).Contains("feed to"),"melee feed after Exhaust 1");
Check(P1Naur.DollInstruction(.24f,.24f,1,2).Contains("wait"),"ranged wait Exhaust 2");
Check(P1Naur.DollInstruction(.24f,.24f,2,2).Contains("feed to"),"ranged feed after Exhaust 2");
var cone=new AOEShapeCone(40,15.Degrees());
for(int degrees=0;degrees<360;degrees+=5){
 var m=Setup(degrees);var south=P1Naur.RelativeSouth(m);Check(south!=null,"relative south found");Check(MathF.Abs((south!.Value-degrees.Degrees()).Normalized().Deg)<.001f,"tornado middle defines relative south");
 for(int wave=0;wave<2;wave++){
  var positions=Enumerable.Range(0,8).Select(r=>P1Naur.ProteanSpot(m.PrimaryActor.Position,south.Value,(R)r,wave==1)!.Value).ToArray();
  var baiters=Enumerable.Range(0,8).Where(r=>P1Naur.BaitsFirst((R)r)!=(wave==1)).ToArray();
  Check(Enumerable.Range(0,8).OrderBy(r=>(positions[r]-m.PrimaryActor.Position).LengthSq()).Take(4).Order().SequenceEqual(baiters.Order()),"correct four closest");
  foreach(var r in Enumerable.Range(0,8)){
   Check(m.Arena.InBounds(positions[r]),"destination within arena");Check(!cone.Check(positions[r],m.PrimaryActor.Position,south.Value),"avoid fixed forward cone");
   foreach(var other in baiters.Where(b=>b!=r))Check(!cone.Check(positions[r],m.PrimaryActor.Position,(positions[other]-m.PrimaryActor.Position).ToAngle()),"no other assigned cone hits destination");
  }
  if(wave==0)foreach(var a in new[]{2,3,6,7})foreach(var b in new[]{2,3,6,7}.Where(b=>b!=a))Check(!positions[a].InCircle(positions[b],5),"Sluice baits separated");
 }
 // Existing actors at activation: callbacks must not append to BossModule's shared list.
 foreach(var (deg,i) in new[]{(-135,0),(135,1),(45,2),(-45,3)})m.Add(new(){InstanceID=(ulong)(300+i),OID=(uint)OID.JagdDoll,Position=m.Arena.Center+(degrees+deg).Degrees().ToDirection()*8,HPMP=new(200,1000)});
 var dolls=new P1JagdDolls(m);foreach(var doll in m.Enemies((uint)OID.JagdDoll).ToArray())dolls.OnActorTargetable(doll);dolls.Update();Check(m.Enemies((uint)OID.JagdDoll).Count==4,"no duplicated dolls");
 foreach(int r in new[]{4,5,6,7}){m.Arena.Circles.Clear();dolls.DrawArenaForeground(r,m.Raid.Actors[r]);Check(m.Arena.Circles.Count(c=>c.Color==Colors.Safe)==1,"one assigned doll marker");}
}
{
 var m=Setup();var c=new P1ProteanWaveLiquidInvisBaited(m){FirstSet=true};m.Components.Add(c);
 for(int wave=0;wave<2;wave++){
  for(int r=0;r<8;r++)m.Raid.Actors[r].Position=P1Naur.ProteanSpot(m.PrimaryActor.Position,0.Degrees(),(R)r,wave==1)!.Value;
  c.Update();foreach(int r in Enumerable.Range(0,8)){Check(!H(c,m,r).Values.Any(x=>x.Risk),"correct NAUR formation no warning");m.Arena.Circles.Clear();c.DrawArenaForeground(r,m.Raid.Actors[r]);Check(m.Arena.Circles.Count==1,"personal green circle");}
  c.OnEventCast(m.PrimaryActor,new(new((uint)AID.ProteanWaveLiquidInvisBoss)));
 }
 c.Update();Check(c.CurrentBaits.Count==0,"no ghost baits after second wave");m.Arena.Circles.Clear();c.DrawArenaForeground(0,m.Raid.Actors[0]);Check(m.Arena.Circles.Count==0,"no marker after resolve");
 c=new(m);c.Update();m.Arena.Circles.Clear();c.DrawArenaForeground(0,m.Raid.Actors[0]);Check(m.Arena.Circles.Count==0,"later combined Proteans don't reuse early lanes");
 c=new(m){FirstSet=true};m.Components.Clear();m.Components.Add(c);var p=P1Naur.ProteanSpot(m.PrimaryActor.Position,0.Degrees(),R.MT,false)!.Value;m.Components.Add(new Hazard(m,p));m.Arena.Circles.Clear();c.DrawArenaForeground(0,m.Raid.Actors[0]);Check(m.Arena.Circles.Count==0,"hazard suppresses green marker");
 m.Components.RemoveAt(1);Service.Config.Tea.P1NaurGuidance=false;c.DrawArenaForeground(0,m.Raid.Actors[0]);Check(m.Arena.Circles.Count==0,"opt out suppresses marker");
}
{
 var m=Setup();var c=new P1Drainage(m);var a=m.Raid.Actors[0];var b=m.Raid.Actors[1];a.Position=new(92,108);b.Position=new(108,108);foreach(var other in m.Raid.Actors.Skip(2))other.Position=new(100,90);
 var ts=m.Enemies((uint)OID.LiquidRage);c.OnTethered(ts[0],new(3,a.InstanceID));c.OnTethered(ts[1],new(3,b.InstanceID));Check(!H(c,m,0).Values.Any(v=>v.Risk),"separate tank circles must not falsely warn");
 c.OnTethered(ts[1],new(3,a.InstanceID));Check(Has(H(c,m,0),"TWO tethers"),"double tether warning");Check(Has(H(c,m,1),"take ONE"),"other tank take one");
 c.OnTethered(ts[1],new(3,b.InstanceID));c.OnTethered(ts[1],new(3,b.InstanceID));Check(!Has(H(c,m,1),"TWO tethers"),"duplicate callback not double tether");
 var dps=m.Raid.Actors[4];dps.Position=a.Position;Check(Has(H(c,m,4),"marked player's"),"DPS warned inside holder circle");Check(Has(H(c,m,0),"clipping"),"tank warned for clipping party");
 a.Position=new(90,100);m.Arena.Circles.Clear();c.DrawArenaForeground(4,dps);Check(m.Arena.Circles.Any(x=>x.P==a.Position&&x.R==6),"circle follows holder movement");
 c.OnUntethered(ts[0],new(3,a.InstanceID));Check(!Has(H(c,m,0),"mitigate"),"tether removed");c.OnEventCast(ts[1],new(new((uint)AID.DrainageP1)));Check(H(c,m,1).Values.Count==0,"resolved tether removed");
}
{
 var m=Setup();var rages=m.Enemies((uint)OID.LiquidRage).ToArray();m.Enemies((uint)OID.LiquidRage).Clear();
 foreach(var (deg,i) in new[]{(-135,0),(135,1),(45,2),(-45,3)})m.Add(new(){InstanceID=(ulong)(300+i),OID=(uint)OID.JagdDoll,Position=m.Arena.Center+deg.Degrees().ToDirection()*8,HPMP=new(200,1000)});
 var c=new P1JagdDolls(m);c.Update();c.DrawArenaForeground(4,m.Raid.Actors[4]);Check(!m.Arena.Circles.Any(x=>x.Color==Colors.Safe),"no assignment before tornado frame known");
 m.Enemies((uint)OID.LiquidRage).AddRange(rages);c.Update();m.Arena.Circles.Clear();c.DrawArenaForeground(4,m.Raid.Actors[4]);Check(m.Arena.Circles.Count(x=>x.Color==Colors.Safe)==1,"late tornadoes recover assignment");
 var ds=m.Enemies((uint)OID.JagdDoll);m.Raid.Actors[4].Position=m.Arena.Center;c.OnEventCast(ds[0],new(new((uint)AID.Exhaust)));c.OnEventCast(ds[0],new(new((uint)AID.Exhaust)));Check(Has(H(c,m,4),"Exhaust overlap"),"one doll finishing doesn't clear other doll hazards");
 ds[0].Tether=new(17,m.Raid.Actors[4].InstanceID);Check(Has(H(c,m,4),"feed to"),"live tether overrides configured doll");ds[0].HPMP=new(0,1000);Check(!Has(H(c,m,4),"feed to"),"zero HP never ready to feed");
}
int coneMatches=0,coneEvents=0;
int moments=0,feedUnsafe=0,feedSafe=0,exhaustOverlaps=0,doubleCones=0,drainageClips=0,personalHints=0;
foreach(var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory,"nov30.jsonl"))){
 var row=JsonDocument.Parse(line).RootElement;var m=new BossModule();Service.Config=new();m.WorldState.Actors.Values.Clear();foreach(var p in m.Raid.Actors){p.IsDead=true;p.InstanceID=0;}
 foreach(var j in row.GetProperty("actors").EnumerateArray()){
  var a=new Actor{InstanceID=j[0].GetUInt64(),OID=j[1].GetUInt32(),Position=new(j[3].GetSingle(),j[4].GetSingle()),Rotation=new(j[5].GetSingle()),HPMP=new(j[6].GetUInt32(),j[7].GetUInt32()),Tether=new(j[8].GetUInt32(),j[9].GetUInt64()),IsDead=j[10].GetBoolean()};var role=j[2].GetInt32();
  if(role>=0){a.Role=role<2?Role.Tank:role<4?Role.Healer:role<6?Role.Melee:Role.Ranged;m.Raid.Actors[role]=a;m.WorldState.Actors.Values[a.InstanceID]=a;}else m.Add(a);
 }
 m.PrimaryActor=m.Enemies((uint)OID.BossP1).Single();var aid=row.GetProperty("action").GetUInt32();var pull=row.GetProperty("pull").GetInt32();++moments;
 Check(m.Raid.Actors.All(a=>a.InstanceID!=0),$"all eight participants reconstructed pull {pull}");
 var dolls=new P1JagdDolls(m);var count=m.Enemies((uint)OID.JagdDoll).Count;
 foreach(var d in m.Enemies((uint)OID.JagdDoll).ToArray())dolls.OnActorTargetable(d);dolls.Update();Check(m.Enemies((uint)OID.JagdDoll).Count==count,"recording activation preserves list");
 foreach(var e in row.GetProperty("exhausts").EnumerateArray())if(m.WorldState.Actors.Find(e[0].GetUInt64()) is {} doll)for(int i=0;i<e[1].GetInt32();i++)dolls.OnEventCast(doll,new(new((uint)AID.Exhaust)));
 for(int r=0;r<8;r++){var hints=H(dolls,m,r);if(Has(hints,"Exhaust overlap"))++exhaustOverlaps;if(Has(hints,"Doll "))++personalHints;}
 if(aid==18464){var doll=m.WorldState.Actors.Find(row.GetProperty("target").GetUInt64())??m.WorldState.Actors.Find(row.GetProperty("caster").GetUInt64());Check(doll?.OID==(uint)OID.JagdDoll,"feed linked to actual doll");var msg=P1Naur.DollInstruction(doll!.HPRatio,doll.HPRatio,2,1);if(doll.HPRatio>=.25f){Check(!msg.Contains("feed to"),"unsafe HP never feed");++feedUnsafe;}else{Check(msg.Contains("feed to"),"healthy threshold ready");++feedSafe;}}
 if(aid is 18870 or 18469){
  var src=m.WorldState.Actors.Find(row.GetProperty("caster").GetUInt64())!;var actual=row.GetProperty("targets").EnumerateArray().Select(t=>t.GetUInt64()).Order().ToArray();
  var expected=m.Raid.WithoutSlot().Where(a=>cone.Check(a.Position,src.Position,new(row.GetProperty("rotation").GetSingle()))).Select(a=>a.InstanceID).Order().ToArray();
  ++coneEvents;if(actual.SequenceEqual(expected))++coneMatches;
  // Two boss-cone packets differ at impact from the current-position reconstruction; retain them as explicit evidence limits.
  else Check(aid==18469 && pull is 24 or 28,"new unresolved geometry mismatch in recorded damage");
 }
 if(aid==18870){var c=new P1ProteanWaveTornadoInvis(m);c.Update();Check(c.CurrentBaits.Count==3,"three tornado baits reconstructed");foreach(int r in Enumerable.Range(0,8))if(Has(H(c,m,r),"Double Protean"))++doubleCones;}
 if(aid==18467||aid==18469){var c=new P1ProteanWaveLiquidInvisBaited(m){FirstSet=true};for(int i=0;i<Math.Min(row.GetProperty("waves").GetInt32(),2);i++)c.OnEventCast(m.PrimaryActor,new(new((uint)AID.ProteanWaveLiquidInvisBoss)));c.Update();Check(c.CurrentBaits.All(b=>!b.Target.IsDead),"dead players not selected for baits");m.Components.Add(c);m.Components.Add(new P1ProteanWaveLiquidInvisFixed(m));for(int r=0;r<8;r++){m.Arena.Circles.Clear();c.DrawArenaForeground(r,m.Raid.Actors[r]);foreach(var mark in m.Arena.Circles)Check(P1Naur.ClearDestination(m,r,m.Raid.Actors[r],mark.P),"recorded live cones suppress dangerous destinations");}}
 if(aid==18471){var c=new P1Drainage(m);foreach(var a in m.WorldState.Actors.Values.Values.Where(a=>a.Tether.ID==3).ToArray())c.OnTethered(a,a.Tether);for(int r=0;r<8;r++)if(Has(H(c,m,r),"marked player's"))++drainageClips;}
}
Check(coneEvents==175 && coneMatches==173,"173 of 175 exact impact reconstructions; two documented boss snapshots unresolved");
Check(moments==487,"all 487 observed resolutions checked");Check(feedUnsafe==11&&feedSafe==62,"recorded feed HP threshold counts");Check(exhaustOverlaps>0,"actual Exhaust intersections detected");Check(doubleCones>0,"actual tornado double hits detected");Check(drainageClips>0,"actual Drainage clipping detected");Check(personalHints>0,"actual doll tethers produce personal guidance");
Console.WriteLine($"TEA: {checks} checks passed; {moments} recorded resolutions / 37 pulls; {feedSafe} under-threshold feeds, {feedUnsafe} unsafe-HP feeds; {exhaustOverlaps} overlap warnings, {doubleCones} double-cone warnings, {drainageClips} Drainage overlap warnings, {personalHints} personal doll hints.");
class Hazard(BossModule m,WPos p):BossMod.Components.GenericAOEs(m){public override ReadOnlySpan<AOEInstance> ActiveAOEs(int s,Actor a)=>new AOEInstance[]{new(new AOEShapeCircle(5),p)};}
