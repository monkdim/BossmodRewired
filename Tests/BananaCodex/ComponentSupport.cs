namespace BossMod
{
    readonly partial record struct WDir
    {
        public static WDir operator /(WDir d,float n)=>new(d.X/n,d.Z/n);
        public float LengthSq()=>X*X+Z*Z;
        public WDir Normalized()=>this/MathF.Sqrt(LengthSq());
        public Angle ToAngle()=>new(MathF.Atan2(X,Z));
    }
    readonly partial record struct Angle
    {
        public static Angle operator -(Angle a)=>new(-a.Rad);
        public static Angle operator +(Angle a,Angle b)=>new(a.Rad+b.Rad);
        public static Angle operator -(Angle a,Angle b)=>new(a.Rad-b.Rad);
        public Angle Normalized()=>new(MathF.Atan2(MathF.Sin(Rad),MathF.Cos(Rad)));
        public float Deg=>Rad*180/MathF.PI;
    }
    static class Extensions
    {
        public static Angle Degrees(this float n)=>new(n*MathF.PI/180);
        public static Angle Degrees(this int n)=>((float)n).Degrees();
    }
    record struct ActorStatus(uint ID);
    partial class Actor
    {
        public readonly HashSet<uint> Statuses=[];
        public ActorStatus? FindStatus(uint id,DateTime t)=>Statuses.Contains(id)?new(id):null;
        public ActorStatus? FindStatus(Dawntrail.Savage.M12S2Lindwurm.SID id,DateTime t)=>FindStatus((uint)id,t);
    }
    partial class Arena { public void ActorInsideBounds(WPos p,Angle a,uint color){} }
    class ActorRegistry { public Dictionary<ulong,Actor> Values=[]; public Actor? Find(ulong id)=>Values.GetValueOrDefault(id); }
    partial class WorldState { public ActorRegistry Actors=new(); public object Party=new(); }
    partial class Party
    {
        public (int,Actor)[] WithSlot(bool includeDead=false,bool excludeAlliance=false,bool excludeNPCs=false)
            =>Actors.Select((a,i)=>(i,a)).Where(p=>includeDead||!p.a.IsDead).ToArray();
    }
    partial class BossComponent
    {
        public virtual void Update(){}
        public virtual void OnActorPlayActionTimelineSync(Actor actor,List<(ulong InstanceID,ushort ID)> events){}
    }
    class PartyRolesConfig
    {
        public enum Assignment { MT,OT,H1,H2,M1,M2,R1,R2,Unassigned }
        public Assignment[] AssignmentsPerSlot(object party)=>Enumerable.Range(0,8).Select(i=>(Assignment)i).ToArray();
    }
    readonly record struct ShapeDistance(Func<WPos,float> Function) { public float Distance(WPos p)=>Function(p); }
    class TestConeShape
    {
        public ShapeDistance Distance(WPos origin,Angle angle)=>new(p=>
        {
            var d=p-origin;var v=angle.ToDirection();var forward=d.X*v.X+d.Z*v.Z;
            return forward<0?1:MathF.Abs(d.X*v.Z-d.Z*v.X)*MathF.Cos(MathF.PI/12)-forward*MathF.Sin(MathF.PI/12);
        });
    }
    record struct AOEInstance(TestConeShape Shape,WPos Origin,Angle Rotation);
}
namespace BossMod.Components
{
    class UniformStackSpread(BossModule module,float stackRadius,float spreadRadius,bool includeDeadTargets=false):BossComponent(module)
    {
        public record Spread(Actor Target,float Radius,DateTime Activation);
        public readonly List<Spread> Spreads=[];
        protected void AddSpread(Actor actor,DateTime time)=>Spreads.Add(new(actor,spreadRadius,time));
    }
}
namespace BossMod.Dawntrail.Savage.M12S2Lindwurm
{
    partial class M12S2LindwurmConfig
    {
        public readonly record struct Replication1Effective(bool IsStatic=false,bool IsDN=false);
        public Replication1Effective GetReplication1()=>new();
        public Replication2Effective GetReplication2()=>new();
    }
    enum Clockspot { W }
    class Replication2Effective { public Clockspot RelativeNorth=>Clockspot.W; }
    static class ClockspotExtensions { extension(Clockspot c) { public Angle Angle=>new(-MathF.PI/2); } }
    class WingedScourge
    {
        public AOEInstance[] AOEs=[];
        public ReadOnlySpan<AOEInstance> ActiveAOEs(int slot,Actor actor)=>AOEs;
    }
    class WingedScourgeSecond:WingedScourge;
}
