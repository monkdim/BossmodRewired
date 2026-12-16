using System.Numerics;
using System.Text.Json;
using BossMod;
using BossMod.Components;

static class Checks {
    static int count;
    static void Check(bool value, string message) {if(!value)throw new Exception(message);++count;}
    static Actor Actor(ulong id, uint oid, WPos pos, float radius=.5f) => new(id,oid,0,0,"",0,ActorType.Player,Class.WHM,100,new(pos.X,0,pos.Z,0),radius);
    static BossComponent Component(BossModule m,string name) => (BossComponent)Activator.CreateInstance(m.GetType().Assembly.GetType(m.GetType().Namespace+"."+name)!,m)!;
    static BossModule Module(string suffix) {
        var info=BossModuleRegistry.RegisteredModules.Values.Single(x=>x.ModuleType.FullName!.EndsWith(suffix));
        var ws=new WorldState(TimeSpan.TicksPerSecond,"fixture");ws.Frame.Timestamp=new DateTime(2026,12,2,0,0,0,DateTimeKind.Utc);
        return info.ModuleFactory(ws,Actor(1,info.PrimaryActorOID,default));
    }
    static ActorCastInfo Cast(uint action,WPos pos,float duration=3) => new(){Action=new(ActionType.Spell,action),Location=new(pos.X,0,pos.Z),TotalTime=duration};
    static ActorCastEvent Event(uint action,ulong target,WPos pos) => new(new(ActionType.Spell,action),target,0,0,new(pos.X,0,pos.Z),0,0,default);
    public static void Go(string[] args) {
        Service.Config.Initialize();Service.LuminaGameData=new Lumina.GameData(args[0]);
        using var fixture=JsonDocument.Parse(File.ReadAllText(args[1]));
        foreach(var seq in fixture.RootElement.GetProperty("chases").EnumerateArray()) {
            using var m=Module("A34CloudofDarkness.A34CloudofDarkness");
            var c=(StandardChasingAOEs)Component(m,"FeintParticleBeam");
            var events=seq.GetProperty("events").EnumerateArray().ToArray();
            WPos Pos(JsonElement e)=>new(e.GetProperty("position")[0].GetSingle(),e.GetProperty("position")[1].GetSingle());
            var pc=Actor(2,0,Pos(events[0]));c.OnEventIcon(pc,197,pc.InstanceID);
            c.OnCastStarted(m.PrimaryActor,Cast(3298,pc.Position));
            Check(c.Chasers.Count==1 && c.Chasers[0].Shape is AOEShapeCircle {Radius:8},"Initial chasing blast uses the game's 8y circle");
            foreach(var e in events) {
                m.WorldState.Frame.Timestamp=e.GetProperty("at").GetDateTime();
                var action=e.GetProperty("action").GetUInt32();
                var pos=Pos(e);pc.PosRot.X=pos.X;pc.PosRot.Z=pos.Z;
                c.OnEventCast(m.PrimaryActor,Event(action,0,pos));
                if(c.Chasers.Count>0) {
                    Check(c.Chasers[0].Shape is AOEShapeCircle {Radius:3},"Followups use the game's 3y circle");
                    Check((c.Chasers[0].PrevPos-pos).Length()<.05f,"Chase advances from recorded impact");
                    var hints=new BossComponent.TextHints();c.AddHints(0,pc,hints);
                    Check(hints.Any(h=>h.Item1.Contains("Keep moving")),"Target retains its movement instruction");
                }
            }
            Check(c.Chasers.Count==(events.Length==17?0:1),"Full chase clears after all 17 blasts; truncated capture does not imply completion");
        }
        foreach(var test in new[]{("A24Xande.A24Xande","Imperium",317u,2367u,7.1),("A32FiveheadedDragon.A32FiveheadedDragon","BreathOfThunder",318u,3287u,6.1)}) {
            using var m=Module(test.Item1);var c=(IconStackSpread)Component(m,test.Item2);var pc=Actor(2,0,m.Center);
            for(int cycle=0;cycle<3;++cycle) {
                c.OnEventIcon(pc,test.Item3,pc.InstanceID);
                Check(c.Stacks.Count==1 && c.StackRadius==6,"Recorded stack icon creates a 6y stack");
                Check(Math.Abs((c.Stacks[0].Activation-m.WorldState.CurrentTime).TotalSeconds-test.Item5)<.001,"Recorded stack timing");
                pc.PosRot.X+=3;
                Check(c.Stacks[0].Target.Position==pc.Position,"Stack follows its marked player");
                c.OnEventCast(m.PrimaryActor,Event(test.Item4,0,pc.Position));
                Check(c.Stacks.Count==0,"Canonical uploads with an invalid main target still clear the stack");
            }
        }
        using(var m=Module("D071Face.D071Face")) {
            var c=(GenericAOEs)Component(m,"FaceLines");var pc=Actor(2,0,m.Center);
            var a=Actor(3,0,m.Center);a.CastInfo=Cast(26423,m.Center);var b=Actor(4,0,m.Center+new WDir(10,0));b.CastInfo=Cast(26422,b.Position);
            c.OnCastStarted(a,a.CastInfo);c.OnCastStarted(b,b.CastInfo);
            foreach(uint status in new uint[]{0,2763,2764,0,2764,2763}) {
                pc.Statuses[0]=new(status,0,DateTime.MaxValue,0);
                var aoes=c.ActiveAOEs(0,pc).ToArray();
                Check(aoes.Length==2 && aoes[0].Risky==(status==2763) && aoes[1].Risky==(status==2764),"Face risk follows this player's debuff without leaking between viewpoints");
            }
            c.OnCastFinished(a,a.CastInfo);c.OnCastFinished(b,b.CastInfo);
            Check(c.ActiveAOEs(0,pc).IsEmpty,"Interrupted/completed face lanes clear");
        }
        using(var m=Module("A23Construct7.A23Construct7")) {
            var c=(GenericAOEs)Component(m,"ComputationMode");var pc=Actor(2,0,m.Center);
            foreach(var (action,divisor) in new[]{(11466u,3),(11468u,4),(11469u,5),(11467u,1)}) {
                // Use the enum for the prime instruction; the fixture's independent oracle is arithmetic.
                var actual=divisor==1?Convert.ToUInt32(Enum.Parse(m.Info!.ActionIDType!,"Indivisible")):action;
                c.OnCastStarted(m.PrimaryActor,Cast(actual,m.Center));
                for(uint hp=1;hp<=9;++hp) {
                    pc.HPMP=new(hp,hp,0,0,0);
                    bool Good(uint n)=>divisor==1?new uint[]{2,3,5,7,11,13}.Contains(n):n%divisor==0;
                    var aoes=c.ActiveAOEs(0,pc).ToArray();
                    var x=new[]{782.5f,794f,806f,817.5f};
                    for(uint t=1;t<=4;++t)Check(aoes.Any(a=>a.Risky&&a.Check(new(x[t-1],-137)))==(Good(hp)||!Good(hp+t)),"Math circles agree with independent prime/divisibility answers");
                }
                c.OnEventCast(m.PrimaryActor,Event(actual,0,default));
                Check(c.ActiveAOEs(0,pc).IsEmpty,"Math overlay clears at resolution");
            }
        }
        using(var m=Module("D071Face.D071Face")) {
            var pc=Actor(2,0,m.Center+new WDir(19,0),.2f);var kb=new WallKnockback(m);
            foreach(var radius in new[]{0f,.2f,.5f,1.5f}) {
                pc.HitboxRadius=radius;var moves=kb.CalculateMovements(0,pc);
                Check(moves.Count==1 && moves[0].Item2.X>=pc.Position.X && m.Arena.InBounds(moves[0].Item2),"Small and transformed actors stop at walls without crashing or moving backward");
            }
            var stay=new StayMove(m);pc.TargetID=0;
            foreach(var req in new[]{StayMove.Requirement.Stay,StayMove.Requirement.Stay2,StayMove.Requirement.Move})foreach(var moving in new[]{false,true}) {
                pc.PrevPosRot=pc.PosRot;if(moving)pc.PrevPosRot.X-=1;
                stay.PlayerStates[0]=new(req,m.WorldState.CurrentTime);
                var hints=new BossComponent.TextHints();stay.AddHints(0,pc,hints);
                Check(hints.Single().Item2==(req==StayMove.Requirement.Move?!moving:moving),"Movement warning compares the current and previous positions");
            }
        }
        if(args.Length>2) {
            using var catalog=JsonDocument.Parse(File.ReadAllText(args[2]));
            var enabled=0;
            foreach(var row in catalog.RootElement.EnumerateArray()) {
                var info=BossModuleRegistry.FindByTypeName(row.GetProperty("module").GetString()!)!;
                var ready=row.GetProperty("enabled").GetBoolean();
                Check((info.Maturity>=BossModuleInfo.Maturity.Contributed)==ready,"Only reviewed ready modules pass the default maturity gate");
                if(ready)++enabled;
            }
            Check(enabled==48 && catalog.RootElement.GetArrayLength()==49,"All 49 reviewed; 48 enabled, DMU retained WIP");
            foreach (var id in new[] { "A10Trash1", "A10Trash2", "A10Trash3" })
                Check(BossModuleRegistry.RegisteredModules.Values.Single(m => m.ModuleType.Name == id).Maturity == BossModuleInfo.Maturity.WIP, "Unfinished Labyrinth packs stay gated");
            Check(Service.Config.Get<BossModuleConfig>().MinMaturity==BossModuleInfo.Maturity.Contributed,"Global WIP activation remains off by default");
        }
        Console.WriteLine($"{count} production mechanic checks passed");
    }
    sealed class WallKnockback(BossModule m) : GenericKnockback(m,stopAtWall:true) {
        private readonly Knockback[] sources=[new(m.Center,8,kind:Kind.DirForward,direction:90f.Degrees())];
        public override ReadOnlySpan<Knockback> ActiveKnockbacks(int slot,Actor actor)=>sources;
    }
}
