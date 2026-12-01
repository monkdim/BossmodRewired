#pragma warning disable CS9113
namespace BossMod {
public class ConfigNode;
[AttributeUsage(AttributeTargets.Class)] public class ConfigDisplayAttribute:Attribute { public int Order{get;set;} public Type? Parent{get;set;} }
[AttributeUsage(AttributeTargets.Field)] public class PropertyDisplayAttribute(string s,string tooltip=""):Attribute;
[AttributeUsage(AttributeTargets.Field)] public class GroupDetailsAttribute(string[] s):Attribute;
[AttributeUsage(AttributeTargets.Field,AllowMultiple=true)] public class GroupPresetAttribute(string s,int[] a):Attribute;
public class GroupAssignment { public int[] Assignments=new int[8]; public int this[PartyRolesConfig.Assignment r]{get=>Assignments[(int)r];set=>Assignments[(int)r]=value;} public virtual bool Validate()=>true; public List<(int slot,int group)> Resolve(Party p)=>p.Roles.Order().SequenceEqual(Enumerable.Range(0,8))?p.Roles.Select((r,s)=>(s,Assignments[r])).ToList():[]; }
public class GroupAssignmentDDSupportPairs:GroupAssignment { public static GroupAssignmentDDSupportPairs DefaultMeleeTogether()=>new(); }
public class PartyRolesConfig { public enum Assignment{MT,OT,H1,H2,M1,M2,R1,R2,Unassigned} public Assignment[] AssignmentsPerSlot(object party)=>((Party)party).Roles.Select(r=>(Assignment)r).ToArray(); }
public static class Service { public static Config Config=new(); }
public class Config { public Shadowbringers.Ultimate.TEA.TEAConfig Tea=new(); public PartyRolesConfig Roles=new(); public T Get<T>() where T:class=>(typeof(T)==typeof(PartyRolesConfig)?(object)Roles:Tea) as T ?? throw new Exception(); }
public enum Role{Tank,Healer,Melee,Ranged}
public readonly record struct WDir(float X,float Z){public static WDir operator*(WDir d,float n)=>new(d.X*n,d.Z*n); public float LengthSq()=>X*X+Z*Z;public WDir Normalized(){var l=MathF.Sqrt(LengthSq());return l>0?new(X/l,Z/l):default;} public Angle ToAngle()=>new(MathF.Atan2(X,Z));}
public readonly record struct WPos(float X,float Z){ public static WPos operator+(WPos p,WDir d)=>new(p.X+d.X,p.Z+d.Z); public static WPos operator-(WPos p,WDir d)=>new(p.X-d.X,p.Z-d.Z);public static WDir operator-(WPos a,WPos b)=>new(a.X-b.X,a.Z-b.Z); public bool InCircle(WPos p,float r)=>(this-p).LengthSq()<=r*r; }
public readonly record struct Angle(float Rad){public float Deg=>Rad*180/MathF.PI; public Angle Normalized()=>new(MathF.Atan2(MathF.Sin(Rad),MathF.Cos(Rad))); public WDir ToDirection()=>new(MathF.Sin(Rad),MathF.Cos(Rad));public static Angle operator+(Angle a,Angle b)=>new(a.Rad+b.Rad);public static Angle operator-(Angle a,Angle b)=>new(a.Rad-b.Rad);}
public static class Extensions {public static Angle Degrees(this float d)=>new(d*MathF.PI/180);public static Angle Degrees(this int d)=>((float)d).Degrees();public static IEnumerable<Actor> SortedByRange(this IEnumerable<Actor> a,WPos p)=>a.OrderBy(x=>(x.Position-p).LengthSq());public static Actor? Closest(this IEnumerable<Actor> a,WPos p)=>a.MinBy(x=>(x.Position-p).LengthSq());}
public readonly record struct ActorHPMP(uint CurHP,uint MaxHP);
public readonly record struct ActorTetherInfo(uint ID,ulong Target);
public record ActionID(uint ID);
public record ActorCastEvent(ActionID Action,ulong MainTargetID=0);
public class Actor {public ulong InstanceID; public uint OID;public WPos Position;public Angle Rotation;public bool IsDead,IsDestroyed;public bool IsTargetable=true; public bool IsDeadOrDestroyed=>IsDead||IsDestroyed;public ActorHPMP HPMP=new(1000,1000);public ActorTetherInfo Tether;public Role Role;public float? Pending;public float HPRatio=>HPMP.MaxHP==0?0:(float)HPMP.CurHP/HPMP.MaxHP;public float PendingHPRatio=>Pending??HPRatio;public float DistanceToPoint(WPos p)=>MathF.Sqrt((Position-p).LengthSq());}
public class Party {public Actor[] Actors=Enumerable.Range(0,8).Select(i=>new Actor{InstanceID=(ulong)i+1,Role=i<2?Role.Tank:i<4?Role.Healer:i<6?Role.Melee:Role.Ranged}).ToArray();public int[] Roles=Enumerable.Range(0,8).ToArray();public int FindSlot(ulong id)=>Array.FindIndex(Actors,a=>a.InstanceID==id);public Actor[] WithoutSlot(bool dead=false,bool alliance=false,bool npcs=false)=>Actors.Where(a=>dead||!a.IsDead).ToArray();}
public class ActorRegistry { public Dictionary<ulong,Actor> Values=[];public Actor? Find(ulong id)=>Values.GetValueOrDefault(id);}
public class WorldState {public Party Party;public ActorRegistry Actors=new(); public WorldState(Party p)=>Party=p;}
public class Arena {public WPos Center=new(100,100);public List<(WPos P,float R,uint Color)> Circles=[];public void ZoneCircleOutline(WPos p,float r,uint c=0)=>Circles.Add((p,r,c));public void AddLine(WPos a,WPos b,uint c=0){}public void Actor(Actor a,uint c){}public bool InBounds(WPos p)=>p.InCircle(Center,20);}
public static class Colors {public const uint Safe=1,Enemy=2,Object=3,Danger=4;}
public class TextHints {public List<(string Text,bool Risk)> Values=[];public void Add(string s,bool risk=true)=>Values.Add((s,risk));}
public class AIHints { public class Enemy{public Actor Actor=new();public bool ForbidDOTs;public int Priority;public const int PriorityForbidden=-1;}public Enemy? FindEnemy(Actor a)=>null;}
public class BossModule {public Party Raid=new();public WorldState WorldState;public Arena Arena=new();public Actor PrimaryActor=new(){InstanceID=100,Position=new(100,100)};public List<BossComponent> Components=[];public Dictionary<uint,List<Actor>> EnemiesByOID=[];public BossModule(){WorldState=new(Raid);foreach(var a in Raid.Actors)WorldState.Actors.Values[a.InstanceID]=a;}public List<Actor> Enemies(uint oid){if(!EnemiesByOID.ContainsKey(oid))EnemiesByOID[oid]=[];return EnemiesByOID[oid];}public T? FindComponent<T>() where T:BossComponent=>Components.OfType<T>().FirstOrDefault();public void Add(Actor a){Enemies(a.OID).Add(a);WorldState.Actors.Values[a.InstanceID]=a;}}
public class BossComponent(BossModule m){protected BossModule Module=m;protected Party Raid=>m.Raid;protected WorldState WorldState=>m.WorldState;protected Arena Arena=>m.Arena;public virtual void Update(){}public virtual void AddHints(int s,Actor a,TextHints h){}public virtual void DrawArenaForeground(int s,Actor a){}public virtual void OnEventCast(Actor a,ActorCastEvent e){}public virtual void OnActorTargetable(Actor a){}public virtual void AddAIHints(int s,Actor a,PartyRolesConfig.Assignment r,AIHints h){}public virtual void OnTethered(Actor a,in ActorTetherInfo t){}public virtual void OnUntethered(Actor a,in ActorTetherInfo t){}}
public abstract class AOEShape {public abstract bool Check(WPos p,WPos o,Angle r);}
public class AOEShapeCone(float radius,Angle half):AOEShape {public override bool Check(WPos p,WPos o,Angle r){var d=p-o;return d.LengthSq()<=radius*radius && (d.LengthSq()<1e-8 || MathF.Abs((d.ToAngle()-r).Normalized().Rad)<=half.Rad+1e-6);}}
public class AOEShapeCircle(float radius):AOEShape {public override bool Check(WPos p,WPos o,Angle r)=>p.InCircle(o,radius);}
public struct BitMask {private ulong v;public bool this[int i]{get=>(v&(1ul<<i))!=0;set{if(value)v|=1ul<<i;else v&=~(1ul<<i);}}}
}
namespace BossMod.Shadowbringers { public class ShadowbringersConfig; }
namespace BossMod.Components {
public class CastCounter(BossModule m,uint aid):BossComponent(m){public uint WatchedAction=aid;public int NumCasts;public override void OnEventCast(Actor a,ActorCastEvent e){if(e.Action.ID==WatchedAction)++NumCasts;}}
public class GenericAOEs(BossModule m,uint aid=0):CastCounter(m,aid){public record struct AOEInstance(AOEShape Shape,WPos Origin,Angle Rotation=default){public bool Risky=true;public bool Check(WPos p)=>Shape.Check(p,Origin,Rotation);}public virtual ReadOnlySpan<AOEInstance> ActiveAOEs(int s,Actor a)=>[];}
public class SimpleAOEGroups(BossModule m,uint[] ids,AOEShape shape):GenericAOEs(m);
public class SimpleAOEs(BossModule m,uint aid,AOEShape shape):GenericAOEs(m,aid);
public class GenericBaitAway(BossModule m,uint aid):CastCounter(m,aid){public record struct Bait(Actor Source,Actor Target,AOEShape Shape){public Angle Rotation=>(Target.Position-Source.Position).ToAngle();}public List<Bait> CurrentBaits=[];public bool EnableHints=true;}
// Minimal engine adapter only; production P1Drainage implements the behavior under test.
public class TankbusterTether(BossModule m,uint aid,uint tid,float radius):CastCounter(m,aid){public uint TID=tid;protected List<(Actor Player,Actor Enemy)> _tethers=[];protected BitMask _tetheredPlayers;public override void OnTethered(Actor a,in ActorTetherInfo t){var b=WorldState.Actors.Find(t.Target);if(t.ID==TID&&b!=null)_tethers.Add(Raid.FindSlot(a.InstanceID)>=0?(a,b):(b,a));}public override void OnUntethered(Actor a,in ActorTetherInfo t){var target=t.Target;_tethers.RemoveAll(p=>(p.Enemy==a&&p.Player.InstanceID==target)||(p.Player==a&&p.Enemy.InstanceID==target));}}
}
