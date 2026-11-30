#pragma warning disable CS9113
global using System.Text;
using System.Numerics;
namespace BossMod {
public enum Role { Tank, Healer, Melee, Ranged }
public record TestClass(bool Support) { public bool IsSupport()=>Support; }
public partial class Actor { public string Name="Player"; public uint OID; public ulong TargetID; public Role Role; public TestClass Class=new(false); public Angle Rotation; public Vector4 PosRot=>new(Position.X,0,Position.Z,Rotation.Rad); }
public struct ActorStatus(uint id,DateTime expire,ushort extra=0) { public uint ID=id; public DateTime ExpireAt=expire; public ushort Extra=extra; }
public partial class Party { public IEnumerable<(int slot,Actor actor)> WithSlot(bool a=false,bool b=false,bool c=false)=>Actors.Select((p,i)=>(i,p)); public Actor[] WithoutSlot(bool a=false,bool b=false,bool c=false)=>Actors.Where(p=>a||!p.IsDead).ToArray(); }
public static class RaidExtensions { public static IEnumerable<(int slot,Actor actor)> WhereActor(this IEnumerable<(int slot,Actor actor)> p,Func<Actor,bool> test)=>p.Where(x=>test(x.actor)); public static BitMask Mask(this IEnumerable<(int slot,Actor actor)> p) {BitMask mask=default;foreach(var x in p)mask.Set(x.slot);return mask;} public static IEnumerable<(int slot,Actor actor)> Exclude(this IEnumerable<(int slot,Actor actor)> p,int slot)=>p.Where(x=>x.slot!=slot); }
public readonly partial record struct WDir { public float Dot(WDir o)=>X*o.X+Z*o.Z; public WDir OrthoL()=>new(Z,-X); public WDir OrthoR()=>new(-Z,X); public WDir Normalized()=>LengthSq()>0?1/MathF.Sqrt(LengthSq())*this:default; public static WDir operator-(WDir a,WDir b)=>a+-b; }
public readonly partial record struct WPos { public WPos Quantized()=>this; public bool AlmostEqual(WPos p,float d)=>InCircle(p,d); }
public readonly partial record struct Angle { public static Angle operator-(Angle a)=>new(-a.Rad); public float Deg=>Rad*180/MathF.PI; public Angle Normalized()=>new(MathF.Atan2(MathF.Sin(Rad),MathF.Cos(Rad))); public static Angle FromDirection(WDir d)=>new(MathF.Atan2(d.X,d.Z)); public static Angle operator+(Angle a,Angle b)=>new(a.Rad+b.Rad); public static Angle operator-(Angle a,Angle b)=>new(a.Rad-b.Rad); public static Angle operator*(float a,Angle b)=>new(a*b.Rad); public bool AlmostEqual(Angle b,float delta)=>MathF.Abs((this-b).Normalized().Rad)<=delta; }
public partial struct BitMask { public BitMask(ulong raw){value=raw;} public ulong Raw=>value; public void Set(int i){if(i>=0&&i<64)this[i]=true;} public void Clear(int i){if(i>=0&&i<64)this[i]=false;} public void Toggle(int i)=>this[i]=!this[i]; public int NumSetBits()=>BitOperations.PopCount(value); public bool Any()=>value!=0; public bool None()=>value==0; public int LowestSetBit()=>value==0?64:BitOperations.TrailingZeroCount(value); public int HighestSetBit()=>value==0?-1:63-BitOperations.LeadingZeroCount(value); public IEnumerable<int> SetBits(){for(var i=0;i<64;i++)if(this[i])yield return i;} public static BitMask Build(params int[] bits){BitMask b=default;foreach(var i in bits)b.Set(i);return b;} public static BitMask operator|(BitMask a,BitMask b)=>new(a.value|b.value); public static BitMask operator&(BitMask a,BitMask b)=>new(a.value&b.value); public static BitMask operator^(BitMask a,BitMask b)=>new(a.value^b.value); public static BitMask operator~(BitMask a)=>new(~a.value); public static bool operator==(BitMask a,BitMask b)=>a.value==b.value; public static bool operator!=(BitMask a,BitMask b)=>a.value!=b.value; public override bool Equals(object? o)=>o is BitMask b&&this==b; public override int GetHashCode()=>value.GetHashCode(); }
public class GlobalHints {public void Add(string s){} }
public partial class Arena { public class BoundsInfo {public float MapResolution=0.5f;} public BoundsInfo Bounds=new(); public void AddLine(WPos a,WPos b,uint color){} }
public abstract class AOEShape { public abstract bool Check(WPos p,WPos o,Angle r); public ShapeDistance Distance(WPos p,Angle r)=>new(); }
public readonly record struct AOEInstance(AOEShape Shape,WPos Origin,Angle Rotation,DateTime Activation) {public bool Check(WPos p)=>Shape.Check(p,Origin,Rotation);}
public class SDPrecisePosition(WPos p,WDir v,float res,WPos a,float epsilon):ShapeDistance;
public static class Utils {public static void Swap<T>(ref T a,ref T b)=>(a,b)=(b,a);}
}
namespace BossMod.Components {
public class CastCounter(BossModule m,uint aid):BossComponent(m) {public int NumCasts;}
public class GenericAOEs(BossModule m):CastCounter(m,0) {public virtual ReadOnlySpan<AOEInstance> ActiveAOEs(int slot,Actor a)=>[];}
public class GenericTowers(BossModule m,uint aid):CastCounter(m,aid) {public uint WatchedAction=aid; public record Tower(WPos Position,float Radius,int MinSoakers,int MaxSoakers,BitMask ForbiddenSoakers,DateTime Activation); public List<Tower> Towers=[];}
}
namespace BossMod.Dawntrail.Ultimate.FRU {
public class P3Apocalypse {public Angle? Starting;public Angle Rotation;}
public class P3UltimateRelativitySinboundMeltdownAOE {public ReadOnlySpan<AOEInstance> ActiveAOEs(int slot,Actor a)=>[];}
}
