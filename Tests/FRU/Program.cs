using BossMod;
using BossMod.Dawntrail.Ultimate.FRU;

var checks = 0;
void Check(bool condition, string message) { ++checks; if (!condition) throw new Exception(message); }
void Near(WPos? p, float x, float z, string message) => Check(p is { } v && v.InCircle(new(x,z),0.02f),message);
var roles = Enumerable.Range(0,8).ToArray();
var config = new FRUConfig();
Check(config.NaurP1P2 && config.P1FixedTethers && config.P1FallOfFaithEW && config.P2DiamondDustSupportsCCW && config.P3ApocalypseStaticSpreads && config.P4NaurDarklit,"fresh defaults are NAUR");
using (var legacy = System.Text.Json.JsonDocument.Parse("{}")) {
 var migrated=new FRUConfig();migrated.Deserialize(legacy.RootElement,new());
 Check(!migrated.NaurP1P2 && !migrated.P1FixedTethers && !migrated.P4NaurDarklit,"legacy configuration does not silently mix new routes with old assignments");
 migrated.ApplyNaurDefaults();Check(migrated.NaurP1P2 && migrated.P1FixedTethers && migrated.P4NaurDarklit,"explicit preset enables complete NAUR setup");
}
// A reset of mechanic settings must not change any AI-only fields.
var aiFields = typeof(FRUConfig).GetFields().SkipWhile(f=>f.Name!="P1CyclonicBreakSpots").ToArray();
var before = aiFields.Select(f=>f.GetValue(config)).ToArray();
var initialLR = config.P2LightRampantAssignment;
config.ApplyRebornPriorities();
Check(config.P2DiamondDustCardinals.Assignments.SequenceEqual(new[] {0,1,3,2,7,6,4,5}), "Reborn Diamond Dust pairs");
Check(config.P4CrystallizeTimeAssignments.Assignments.SequenceEqual(new[] {2,0,3,1,4,6,5,7}), "Reborn CT priority");
Check(ReferenceEquals(initialLR,config.P2LightRampantAssignment), "Changing priorities leaves Light Rampant alone");
config.ApplyNaurDefaults();
Check(config.P2DiamondDustCardinals.Assignments.SequenceEqual(new[] {0,1,3,2,6,5,7,4}) && config.P4CrystallizeTimeAssignments.Assignments.SequenceEqual(new[] {3,2,1,0,4,5,6,7}), "Restored Rewired priorities");

Check(aiFields.Select((f,i)=>Equals(f.GetValue(config),before[i])).All(x=>x),"preset leaves AI-only preferences untouched");
Check(config.P3UltimateRelativityAssignment.Assignments[2]>config.P3UltimateRelativityAssignment.Assignments[3],"two long-fire healers: H1 east");
Check(config.P3UltimateRelativityAssignment.Assignments[0]<config.P3UltimateRelativityAssignment.Assignments[1],"two long-fire tanks: MT west");
Check(config.P3UltimateRelativityAssignment.Assignments[6]>config.P3UltimateRelativityAssignment.Assignments[7],"two short-fire ranged: R1 east");
Check(config.P1FallOfFaithAssignment.Assignments.Select((p,r)=>(p,r)).OrderBy(x=>x.p).Select(x=>x.r).SequenceEqual(new[]{6,2,4,0,1,5,3,7}),"RHMTTMHR conga");

for(var n=0;n<8;n++) for(var s=0;s<8;s++) if(n!=s) {
 var a=FRUNaur.FixedTethers(roles,n,s);
 Check(a.Count(x=>x<0)==4 && a.Count(x=>x>0)==4,"fixed tethers form two four-player groups");
 Check(a[n]==-1&&a[s]==1,"fixed tethers preserve long north/short south");
 if(n<4&&s<4)Check(a[4]==-1,"two support tethers: M1 flex north");
 if(n>=4&&s>=4)Check(a[0]==1,"two DPS tethers: MT flex south");
}
Check(FRUNaur.FixedTethers(roles,-1,2).All(x=>x==0),"missing tether yields no assignments");
Check(FRUNaur.FixedTethers([0,0,2,3,4,5,6,7],1,2).All(x=>x==0),"duplicate roles yield no assignments");

var lr=config.P2LightRampantAssignment.Assignments;
Check(FRUNaur.LightRampantTowers(lr,2,4).SequenceEqual(new[]{4,0,-1,2,-1,3,5,1}),"NAUR 3/3 hexagon: N/S and NW/NE exchange fixture");
for(var a=0;a<8;a++) for(var b=a+1;b<8;b++) {
 var towers=FRUNaur.LightRampantTowers(lr,a,b);
 Check(towers.Where(x=>x>=0).Order().SequenceEqual(Enumerable.Range(0,6)),"six unique towers");
 Check(towers[a]==-1&&towers[b]==-1,"puddles never assigned a tower");
 Check(FRUNaur.PuddleSide(lr[a],lr[b])==-FRUNaur.PuddleSide(lr[b],lr[a]),"puddles split E/W, including same-column cases");
 var chain=roles.Where(i=>i!=a&&i!=b).OrderBy(i=>lr[i]<4?lr[i]:11-lr[i]).ToArray();
 for(var i=0;i<6;i++) {
  WPos Tower(int slot) {var d=(240f-towers[slot]*60).Degrees().ToDirection();return new(16*d.X,16*d.Z);}
  Check(!Tower(chain[i]).InCircle(Tower(chain[(i+1)%6]),25),"NAUR star keeps each chain longer than 25y");
 }
}
for(var side=-1;side<=1;side+=2)for(var i=0;i<5;i++){
 var (x,z)=FRUNaur.PuddleSpot(side,i);Check(x*x+z*z<400,"puddle marker inside arena");
 for(var j=0;j<i;j++){var(px,pz)=FRUNaur.PuddleSpot(side,j);Check((x-px)*(x-px)+(z-pz)*(z-pz)>6.2f*6.2f,"next drop clears all previous puddles");}
}

// All legal tether-role choices and all three healer-anchored Darklit patterns.
for(var h=2;h<4;h++)for(var t=0;t<2;t++)for(var d1=4;d1<8;d1++)for(var d2=d1+1;d2<8;d2++){
 int[] group=[h,t,d1,d2];var tethered=roles.Select(r=>group.Contains(r)).ToArray();
 foreach(var opposite in group.Where(r=>r!=h)){
  var neighbors=group.Where(r=>r!=h&&r!=opposite).ToArray();
  var p=FRUNaur.Darklit(roles,tethered,[(h,neighbors[0]),(neighbors[0],opposite),(opposite,neighbors[1]),(neighbors[1],h)]);
  Check(p[h]==0&&p[opposite]==1,"Darklit healer anchors NW, opposite takes NE");
  Check(group.Select(i=>p[i]).Order().SequenceEqual(new[]{0,1,2,3}),"four unique tether quadrants");
  Check(roles.Where(i=>!tethered[i]).Select(i=>p[i]).Order().SequenceEqual(new[]{0,1,2,3}),"four unique cone quadrants");
  Check(p[5-h]==0&&p[1-t]==1,"untethered healer west, tank east");
 }
}

// Real component event methods and overlay output, using small framework stand-ins.
for(var safe=-1;safe<=1;safe+=2)foreach(var reverse in new[]{false,true}){
 Service.Config.Current=new();var m=new BossModule();var c=new P1BoundOfFaith(m);
 c.OnCastStarted(new(),new(new((uint)AID.TurnOfHeavensFire)));
 var first=new Actor{Position=new(100+safe*15,115)};var second=new Actor{Position=new(100-safe*15,115)};
 var a=new ActorTetherInfo((uint)TetherID.Fire,3);var b=new ActorTetherInfo((uint)TetherID.Fire,4);
 if(reverse){c.OnTethered(second,b);c.OnTethered(first,a);}else{c.OnTethered(first,a);c.OnTethered(second,b);}
 Check(c.PersonalSpot(2)==null,"no invented safe side before halos");
 m.EnemiesByOID[(uint)OID.HaloOfLevin]=[new(){Position=new(100+safe*18,100)}];c.Update();
 Check(c.AssignedGroups[2]==1&&c.AssignedGroups[3]==-1,"tethers use clone side, independent of event order");
 Check(c.PersonalSpot(2)==null,"wait for fire line before standing in knockback lane");
 c.OnCastFinished(first,new(new((uint)AID.TurnOfHeavensBurntStrikeFire)));
 Near(c.PersonalSpot(2),100+safe*3.2f,105.4f,"pre-knockback standing position");
 c.OnCastFinished(first,new(new((uint)AID.TurnOfHeavensBlastburn)));
 Near(c.PersonalSpot(2),100+safe*18.2f,105.4f,"15y knockback lands at circle");
 c.OnEventCast(first,new(new((uint)AID.BrightfireSmall)));
 Near(c.PersonalSpot(2),100,105.4f,"circles cleared: move to four-player stack");
 c.OnEventCast(first,new(new((uint)AID.BoundOfFaithSinsmoke)));
 Check(c.PersonalSpot(2)==null,"no stale marker after stack resolves");
}
for(var a=0;a<8;a++)for(var b=a+1;b<8;b++){
 Service.Config.Current=new();var m=new BossModule();var c=new P2NaurLightRampant(m);
 c.OnEventIcon(m.Raid[a]!, (uint)IconID.LuminousHammer,0);c.Update();Check(c.Guidance(a,m.Raid[a]!).spot==null,"wait for second icon");
 c.OnEventIcon(m.Raid[b]!, (uint)IconID.LuminousHammer,0);c.Update();
 var side=FRUNaur.PuddleSide(lr[a],lr[b]);
 for(var drop=0;drop<5;drop++){
  var(x,z)=FRUNaur.PuddleSpot(side,drop);Near(c.Guidance(a,m.Raid[a]!).spot,100+x,100+z,"event-driven E/W drop");
  m.Raid[a]!.Position=new(100+x,100+z);c.OnEventCast(new(),new(new((uint)AID.LuminousHammer),(ulong)a+1));
  c.OnEventCast(new(),new(new((uint)AID.LuminousHammer),(ulong)a+1)); // duplicate must not advance twice
  m.WorldState.CurrentTime=m.WorldState.FutureTime(1);c.Update();
 }
 var hints=new TextHints();c.AddHints(a,m.Raid[a]!,hints);Check(hints.Values.Single().Contains("group"),"after fifth drop: regroup instruction");
}
{
 Service.Config.Current=new();var m=new BossModule();var c=new P2NaurLightRampant(m);
 c.OnEventIcon(m.Raid[2]!, (uint)IconID.LuminousHammer,0);c.OnEventIcon(m.Raid[4]!, (uint)IconID.LuminousHammer,0);c.Update();
 var dest=c.Guidance(2,m.Raid[2]!).spot!.Value;
 m.EnemiesByOID[(uint)OID.SinboundHolyVoidzone]=[new(){Position=dest}];
 c.DrawArenaForeground(2,m.Raid[2]!);Check(m.Arena.Markers.Count==0,"actual danger suppresses green");
 m.EnemiesByOID[(uint)OID.SinboundHolyVoidzone][0].EventState=7;c.DrawArenaForeground(2,m.Raid[2]!);Check(m.Arena.Markers.Count==1,"disappeared puddle no longer blocks marker");
 m.Raid[2]!.IsDead=true;Check(c.Guidance(2,m.Raid[2]!).spot==null,"dead player has no route");
}
// Full party puddles -> tower completion -> both orb patterns: stack destinations must be
// reachable outside all deposited puddles and form four-person groups outside active orbs.
for(var a=0;a<8;a++)for(var b=a+1;b<8;b++)foreach(var fastNorth in new[]{true,false}) {
 Service.Config.Current=new();var m=new BossModule();var c=new P2NaurLightRampant(m);
 c.OnEventIcon(m.Raid[a]!, (uint)IconID.LuminousHammer,0);c.OnEventIcon(m.Raid[b]!, (uint)IconID.LuminousHammer,0);c.Update();
 for(var drop=0;drop<5;drop++) {
  foreach(var slot in new[]{a,b}) {
   var spot=c.Guidance(slot,m.Raid[slot]!).spot;Check(spot!=null,"both puddle routes remain clear");
   m.Raid[slot]!.Position=spot!.Value;c.OnEventCast(new(),new(new((uint)AID.LuminousHammer),(ulong)slot+1));
  }
  m.WorldState.CurrentTime=m.WorldState.FutureTime(1);c.Update();
 }
 c.OnEventCast(new(),new(new((uint)AID.BrightHunger)));
 var pre=roles.Select(slot=>c.Guidance(slot,m.Raid[slot]!).spot).ToArray();
 Check(pre.All(p=>p!=null),"regroup markers clear the fifth puddle");
 Check(pre.Count(p=>p!.Value.Z<100)==4,"four players per stack camp");
 var orbs=new P2HolyLightBurst();var sign=fastNorth?-1:1;
 orbs.Casters.AddRange(new[]{new P2HolyLightBurst.Cast(new(100,100+sign*16)),new(new(86.144f,100-sign*8)),new(new(113.856f,100-sign*8))});
 m.Components[typeof(P2HolyLightBurst)]=orbs;
 var dest=roles.Select(slot=>c.Guidance(slot,m.Raid[slot]!).spot).ToArray();
 Check(dest.All(p=>p!=null),"fast and slow group both get a safe marker");
 foreach(var spot in dest)Check(orbs.Casters.All(o=>!spot!.Value.InCircle(o.Origin,12)),"stack markers clear actual orbs with margin");
 Check(dest.Distinct().Count()==2 && dest.Count(p=>p==dest[0])==4,"exactly two four-player stack points");
}
LateTests.Run(Check);
Console.WriteLine($"FRU NAUR: {checks} checks passed (assignment matrices, source event sequences, marker safety, defaults).");
