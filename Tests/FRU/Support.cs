#pragma warning disable CS9113
namespace Dalamud.Bindings.ImGui { public static class ImGui { public static bool Button(string s)=>false; public static void TextWrapped(string s){} } }
namespace BossMod {
public static class PartyState { public const int MaxPartySize=8; }
public class UITree;
public class ConfigNode { public Event Modified=new(); public virtual void DrawCustom(UITree t,WorldState w){} public virtual void Deserialize(System.Text.Json.JsonElement j,System.Text.Json.JsonSerializerOptions options) { foreach(var p in j.EnumerateObject()) { var f=GetType().GetField(p.Name); if(f!=null) f.SetValue(this,System.Text.Json.JsonSerializer.Deserialize(p.Value,f.FieldType,options)); } } }
public class Event { public void Fire(){} }
[AttributeUsage(AttributeTargets.Class)] public class ConfigDisplayAttribute:Attribute { public int Order{get;set;} public Type? Parent{get;set;} }
[AttributeUsage(AttributeTargets.Field)] public class PropertyDisplayAttribute(string s,string tooltip=""):Attribute;
[AttributeUsage(AttributeTargets.Field)] public class SectionStartAttribute(string s):Attribute;
[AttributeUsage(AttributeTargets.Field)] public class PropertySliderAttribute(float a,float b):Attribute;
[AttributeUsage(AttributeTargets.Field)] public class PropertyComboAttribute(string a,string b):Attribute;
[AttributeUsage(AttributeTargets.Field)] public class GroupDetailsAttribute(string[] s):Attribute;
[AttributeUsage(AttributeTargets.Field,AllowMultiple=true)] public class GroupPresetAttribute(string s,int[] a):Attribute;
public class GroupAssignment { public int[] Assignments=Enumerable.Range(0,8).ToArray(); public int this[PartyRolesConfig.Assignment r]=>Assignments[(int)r]; public List<(int slot,int group)> Resolve(Party p)=>p.RoleBySlot.Order().SequenceEqual(Enumerable.Range(0,8))?p.RoleBySlot.Select((role,slot)=>(slot,Assignments[role])).ToList():[]; }
public class GroupAssignmentUnique:GroupAssignment { public static GroupAssignmentUnique DefaultRoles()=>new(); }
public class GroupAssignmentDDSupportPairs:GroupAssignment { public static GroupAssignmentDDSupportPairs DefaultMeleeTogether()=>new(); }
public class GroupAssignmentLightParties:GroupAssignment { public static GroupAssignmentLightParties DefaultLightParties()=>new(){Assignments=[0,1,0,1,0,1,0,1]}; }
public class PartyRolesConfig { public enum Assignment {MT,OT,H1,H2,M1,M2,R1,R2,Unassigned} }
public readonly partial record struct WDir(float X,float Z) {
 public static WDir operator*(float a,WDir b)=>new(a*b.X,a*b.Z); public static WDir operator*(WDir b,float a)=>a*b;
 public static WDir operator+(WDir a,WDir b)=>new(a.X+b.X,a.Z+b.Z); public static WDir operator-(WDir a)=>new(-a.X,-a.Z);
 public float LengthSq()=>X*X+Z*Z;
}
public readonly partial record struct WPos(float X,float Z) {
 public static WPos operator+(WPos a,WDir b)=>new(a.X+b.X,a.Z+b.Z); public static WPos operator-(WPos a,WDir b)=>new(a.X-b.X,a.Z-b.Z);
 public static WDir operator-(WPos a,WPos b)=>new(a.X-b.X,a.Z-b.Z);
 public bool InCircle(WPos p,float r)=>(this-p).LengthSq()<=r*r;
}
public readonly partial record struct Angle(float Rad) { public WDir ToDirection()=>new(MathF.Sin(Rad),MathF.Cos(Rad)); }
public static class Extensions { public static Angle Degrees(this float f)=>new(f*MathF.PI/180); public static Angle Degrees(this int f)=>((float)f).Degrees(); }
public record ActionID(uint ID);
public record ActorCastInfo(ActionID Action, Angle Rotation=default);
public record ActorCastEvent(ActionID Action,ulong MainTargetID=0,Angle Rotation=default);
public readonly record struct ActorTetherInfo(uint ID,ulong Target);
public partial class Actor { public ulong InstanceID; public WPos Position; public bool IsDead; public uint EventState; }
public partial class Party {
 public Actor[] Actors=Enumerable.Range(0,8).Select(i=>new Actor{InstanceID=(ulong)i+1,Position=new(100,100)}).ToArray();
 public int[] RoleBySlot=Enumerable.Range(0,8).ToArray();
 public Actor? this[int slot]=>slot>=0&&slot<8?Actors[slot]:null;
 public int FindSlot(ulong id)=>Array.FindIndex(Actors,a=>a.InstanceID==id);
}
public class Actors(Party p) { public Actor? Find(ulong id)=>p.Actors.FirstOrDefault(a=>a.InstanceID==id); }
public class WorldState(Party p) { public DateTime CurrentTime=DateTime.UnixEpoch; public DateTime FutureTime(double s)=>CurrentTime.AddSeconds(s); public Actors Actors=new(p); }
public partial class Arena { public WPos Center=new(100,100); public List<WPos> Markers=[]; public void ZoneCircleOutline(WPos p,float r,uint c)=>Markers.Add(p); }
public static class Colors { public const uint Safe=1; }
public class TextHints { public List<string> Values=[]; public void Add(string s,bool risk=true)=>Values.Add(s); }
public class BossModule {
 public Party Raid=new(); public WorldState WorldState; public Arena Arena=new(); public WPos Center=>Arena.Center; public DateTime CastFinishAt(ActorCastInfo spell,double extra=0)=>WorldState.FutureTime(5+extra); public Dictionary<Type,object> Components=[]; public Dictionary<uint,List<Actor>> EnemiesByOID=[];
 public BossModule(){ WorldState=new(Raid); }
 public List<Actor> Enemies(uint oid)=>EnemiesByOID.GetValueOrDefault(oid)??[];
 public T? FindComponent<T>() where T:class=>Components.GetValueOrDefault(typeof(T)) as T;
}
public class BossComponent(BossModule m) {
 protected BossModule Module=m; protected Party Raid=>m.Raid; protected WorldState WorldState=>m.WorldState; protected Arena Arena=>m.Arena;
 public virtual void Update(){} public virtual void AddHints(int s,Actor a,TextHints h){} public virtual void DrawArenaForeground(int s,Actor a){}
 public virtual void AddAIHints(int s,Actor a,PartyRolesConfig.Assignment ass,AIHints h){} public virtual void OnEventIcon(Actor a,uint id,ulong t){}
 public virtual void OnEventCast(Actor a,ActorCastEvent e){} public virtual void OnCastStarted(Actor a,ActorCastInfo i){} public virtual void OnCastFinished(Actor a,ActorCastInfo i){}
 public virtual void OnTethered(Actor a,in ActorTetherInfo t){} public virtual void OnMapEffect(byte i,uint s){} public virtual void OnStatusGain(Actor a,ref ActorStatus s){} public virtual void OnStatusLose(Actor a,ref ActorStatus s){} public virtual void AddGlobalHints(Actor a,GlobalHints h){} protected void ReportError(string s)=>throw new Exception(s);
}
public static class Service { public static Config Config=new(); }
public class Config { public Dawntrail.Ultimate.FRU.FRUConfig Current=new(); public T Get<T>() where T:class => (Current as T)!; }
public class ShapeDistance;
public class SDCircle(WPos p,float r):ShapeDistance;
public class SDInvertedCircle(WPos p,float r):ShapeDistance;
public class SDHalfPlane(WPos p,WDir d):ShapeDistance;
public class SDInvertedRect(WPos p,WDir d,float f,float b,float w):ShapeDistance;
public class AIHints { public List<object> GoalZones=[]; public void AddForbiddenZone(ShapeDistance s,DateTime t=default){} public static object GoalSingleTarget(WPos p,float r,float weight)=>new(); }
public class AOEShapeRect(float f,float w):AOEShape { public override bool Check(WPos p,WPos o,Angle r) {var off=p-o;var d=r.ToDirection();var along=off.Dot(d);return along>=0&&along<=f&&MathF.Abs(off.Dot(d.OrthoL()))<=w;} public void Outline(Arena a,WPos p,Angle r,uint color){} }
public partial struct BitMask { private ulong value; public bool this[int i] {get=>(value&(1UL<<i))!=0;set{if(value)this.value|=1UL<<i;else this.value&=~(1UL<<i);}} }
}
namespace BossMod.Dawntrail { public class DawntrailConfig; }
namespace BossMod.Components {
public class SimpleAOEs:BossComponent { public SimpleAOEs(BossModule m,uint aid,float radius):base(m){} public SimpleAOEs(BossModule m,uint aid,AOEShapeRect shape):base(m){} }
public class UniformStackSpread(BossModule m,float sr,float spr,int min=0,int max=0,bool includeDeadTargets=false):BossComponent(m) {
 public struct Stack(Actor target,float radius,int minSize=2,int maxSize=int.MaxValue,DateTime activation=default,BitMask forbiddenPlayers=default) {public Actor Target=target;public float Radius=radius;public int MinSize=minSize;public int MaxSize=maxSize;public DateTime Activation=activation;public BitMask ForbiddenPlayers=forbiddenPlayers;}
 public List<Stack> Stacks=[]; public bool Active=>Stacks.Count>0; public bool EnableHints;
 public bool IsStackTarget(Actor? a)=>Stacks.Any(s=>s.Target==a); public void AddStack(Actor a,DateTime d,BitMask forbidden=default)=>Stacks.Add(new(a,sr,min,max,d,forbidden));
}
}
namespace BossMod.Dawntrail.Ultimate.FRU {
public class P2HolyLightBurst { public int NumCasts; public record Cast(WPos Origin); public List<Cast> Casters=[]; public ReadOnlySpan<Cast> ActiveCasters=>CollectionsMarshal.AsSpan(Casters); }
}
