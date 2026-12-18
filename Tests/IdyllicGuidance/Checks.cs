using BossMod;
using BossMod.Components;
using System.Collections;

static class Checks
{
    static int checks;
    static void Check(bool ok,string why){++checks;if(!ok)throw new Exception(why);}
    static Type T(string name)=>typeof(BossModule).Assembly.GetType("BossMod.Dawntrail.Savage.M12S2Lindwurm."+name)!;
    static object? V(object x,string n)=>x.GetType().GetField(n)?.GetValue(x)??x.GetType().GetProperty(n)?.GetValue(x);
    static void Set(object x,string n,object value)=>x.GetType().GetField(n)!.SetValue(x,value);
    static Actor Actor(ulong id,uint oid,WPos p,Class job=Class.WHM)=>new(id,oid,0,0,"",0,ActorType.Player,job,100,new(p.X,0,p.Z,0));
    static ActorCastEvent Event(uint action,Actor source,ulong target=0)=>new(new(ActionType.Spell,action),target,0,0,new(source.Position.X,0,source.Position.Z),0,0,source.Rotation);
    sealed class M(WorldState ws,Actor boss):BossModule(ws,boss,new(100,100),new ArenaBoundsCircle(20));
    sealed class Case:IDisposable
    {
        public readonly M Module;
        public readonly Actor[] Party=new Actor[8];
        public readonly BossComponent Guide,Staging;
        public readonly Actor[] Wurms=new Actor[8];
        public readonly Dictionary<ulong,Actor> Targets=[];
        public Case()
        {
            var ws=new WorldState(TimeSpan.TicksPerSecond,"Idyllic fixture");ws.Frame.Timestamp=new(2026,12,2);
            Module=new(ws,Actor(10000,0,new(100,100)));Staging=Add("IdyllicDreamStaging");Guide=Add("IdyllicDreamGuidance");
            Class[] jobs=[Class.PLD,Class.GNB,Class.WHM,Class.SGE,Class.MNK,Class.SAM,Class.DNC,Class.SMN];
            Service.Config.Get<PartyRolesConfig>().Assignments.Clear();
            for(var i=0;i<8;++i){var a=Actor((ulong)i+1,0,new(100,108),jobs[i]);ws.Execute(new ActorState.OpCreate(a.InstanceID,0,0,0,"",0,ActorType.Player,a.Class,100,a.PosRot,.5f,new(100,100,0,0,0),true,false,0,0,0));ws.Execute(new PartyState.OpModify(i,new((ulong)i+1,a.InstanceID,false)));Party[i]=ws.Actors.Find(a.InstanceID)!;Service.Config.Get<PartyRolesConfig>().Assignments[(ulong)i+1]=(PartyRolesConfig.Assignment)i;}
        }
        public BossComponent Add(string n){var c=(BossComponent)Activator.CreateInstance(T(n),Module)!;Module.Components.Add(c);return c;}
        public void Stage(string stage)=>Set(Guide,"Stage",Enum.Parse(T("IdyllicDreamGuidance+Step"),stage));
        public (WPos? point,string text,string stage) Plan(int slot){var p=Guide.GetType().GetMethod("GetPlan")!.Invoke(Guide,[slot,Party[slot]])!;return(V(p,"Position")as WPos?,(string?)V(p,"Instruction")??"",(string?)V(p,"Stage")??"");}
        public void Layout(bool defamFirst,bool cardinalFirst)
        {
            int[] clocks=cardinalFirst?[0,2,4,6,1,3,5,7]:[1,3,5,7,0,2,4,6];
            foreach(var clock in clocks){var pos=new WPos(100,100)+(180-clock*45).Degrees().ToDirection()*14;var a=Actor((ulong)100+ (ulong)clock,19210,pos);Staging.OnActorPlayActionTimelineEvent(a,0x11d2);Staging.OnTethered(a,new(373,Party[clock].InstanceID));}
            int[] spawn=[0,4,1,5,2,6,3,7];
            foreach(var clock in spawn){var a=Actor((ulong)200+(ulong)clock,19204,new WPos(100,100)+(180-clock*45).Degrees().ToDirection()*10);Wurms[clock]=a;Staging.OnActorPlayActionTimelineEvent(a,0x1e46);}
            foreach(var clock in spawn){var spread=(clock%2==0)==defamFirst;var quadrant=clock/2;var target=Party[quadrant+(spread?4:0)];Targets[Wurms[clock].InstanceID]=target;Staging.OnTethered(Wurms[clock],new(spread?368u:369u,target.InstanceID));}
        }
        public void Lock(){foreach(var w in Wurms)Staging.OnTethered(w,new(373,Targets[w.InstanceID].InstanceID));}
        public void Dispose()=>Module.Dispose();
    }
    public static void Run()
    {
        var size = new System.Numerics.Vector2(1920,1080);
        Check(MiniArena.EdgeBearing(new(0,0,0,1),size)==null,"On-screen spot needs no pointer");
        Check(MiniArena.EdgeBearing(new(0,0,0,-1),size) is { Y: > 0 },"Behind camera points down");
        Check(MiniArena.EdgeBearing(new(4,3,0,1),size) is { X: > 0, Y: < 0 },"Northeast edge");
        Check(MiniArena.EdgeBearing(new(-4,-3,0,1),size) is { X: < 0, Y: > 0 },"Southwest edge");
        Check(MiniArena.EdgeBearing(new(float.NaN,0,0,1),size)==null,"Invalid camera frame");
        foreach(var defamFirst in new[]{true,false})foreach(var cardinal in new[]{true,false})
        {
            using var c=new Case();c.Layout(defamFirst,cardinal);
            for(var slot=0;slot<8;++slot){var p=c.Plan(slot);Check(p.stage=="tether"&&p.point!=null,"Every player gets their specific grab/keep tether marker");Check(p.text.Contains(slot<4?"STACK":"DEFAMATION"),"Tether type follows DN player-clone clock");}
            c.Lock();c.Stage("Platforms");
            var points=new List<WPos>();
            for(var slot=0;slot<8;++slot){var p=c.Plan(slot);Check(p.stage=="platform"&&p.point!=null,"Platform marker for all eight configured roles");var point=p.point!.Value;points.Add(point);Check((point.X<100)==(slot%2==0),"True G1 west / G2 east");Check((point.Z<100)==((slot<4)==(slot%2==0)),"Supports left and DPS right looking at boss");}
            for(var i=0;i<8;++i)for(var j=i+1;j<8;++j)Check((points[i]-points[j]).Length()>6,"Personal platform spread spots do not overlap");
            var sequence=(UniformStackSpread)c.Add("IdyllicDreamWurmStackSpread");c.Stage("CloneSequence");
            for(var wave=0;wave<4;++wave)
            {
                var spread=(wave%2==0)==defamFirst;var active=new[]{c.Wurms[wave],c.Wurms[wave+4]};
                // Put the active targets at independently specified DN destinations before checking joiners.
                foreach(var source in active){var target=c.Targets[source.InstanceID];var east=(source.Position.X>=99&&source.Position.Z<=100)||(source.Position.X>100);var point=spread?new WPos(east?113.5f:86.5f,86.5f):new WPos(east?108:92,100);target.PosRot.X=point.X;target.PosRot.Z=point.Z;}
                sequence.Update();
                for(var slot=0;slot<8;++slot){var p=c.Plan(slot);var activeTarget=active.Any(w=>c.Targets[w.InstanceID]==c.Party[slot]);Check(p.point!=null,$"Validated DN destination wave {wave} slot {slot}: {p.text}");Check(p.stage==(spread?(activeTarget?"defamation":"avoid-defamation"):"stack"),"Step follows current attack, not a fixed player timetable");if(spread&&activeTarget)Check(p.point!.Value.Z<90,"Active defamation is at the north edge");if(spread&&!activeTarget)Check(p.point!.Value.Z>=108,"Other players wait south during defamations");}
                var fixedSpots=Enumerable.Range(0,8).Select(i=>c.Plan(i).point).ToArray();
                foreach(var source in active)
                {
                    var carrier=c.Targets[source.InstanceID];
                    carrier.PosRot.X=100;
                    carrier.PosRot.Z=108;
                }
                sequence.Update();
                for(var slot=0;slot<8;slot++)
                {
                    var plan=c.Guide.GetType().GetMethod("GetPlan")!.Invoke(c.Guide,[slot,c.Party[slot]])!;
                    var assigned=(V(plan,"Position") as WPos?) ?? (V(plan,"Blocked") as WPos?);
                    Check(assigned==fixedSpots[slot],"Misplaced carriers never move the DN marker");
                    if(!spread)Check(assigned is { Z:100, X:92 or 108 },"Stack stays at marker 2 or 4");
                    else if(fixedSpots[slot] is { Z:108 })Check(V(plan,"Blocked")!=null,"Obstructed wait spot stays visible in red");
                }
                foreach(var source in active.Reverse()){var action=spread?46360u:46361u;sequence.OnEventCast(source,Event(action,source,c.Targets[source.InstanceID].InstanceID));sequence.OnEventCast(source,Event(action,source,c.Targets[source.InstanceID].InstanceID));}
                Check(((IEnumerable)V(sequence,"Stored")!).Cast<object>().Count()==6-wave*2,"Only matching pair clears; duplicate or reversed packets do not remove future mechanics");
            }
            Check(c.Plan(0).stage=="wait-towers","Finished clone sequence advances to tower instruction");
            c.Party[0].IsDead=true;Check(c.Plan(0).point==null,"No personal marker while dead");
        }
        using(var c=new Case())
        {
            c.Stage("Platforms");Service.Config.Get<PartyRolesConfig>().Assignments.Clear();Check(c.Plan(0).stage=="missing-role"&&c.Plan(0).point==null,"Missing true party roles do not invent a platform");
            c.Layout(true,true);c.Lock();var sequence=(UniformStackSpread)c.Add("IdyllicDreamWurmStackSpread");c.Stage("CloneSequence");
            foreach(var w in new[]{c.Wurms[0],c.Wurms[4]}){c.Targets[w.InstanceID].IsDead=true;sequence.OnEventCast(w,Event(46359,w));}sequence.Update();
            Check(((IEnumerable)V(sequence,"Stored")!).Cast<object>().Count()==6,"Dead-target defamation visuals advance to the next pair without missing damage events");
            var cfg=Service.Config._nodes.Single(n=>n.Key.Name=="M12S2LindwurmConfig").Value;Set(cfg,"IdyllicPersonalGuidance",false);Check(c.Plan(0).point==null&&c.Plan(0).text=="","Opt-out removes personal guide");Set(cfg,"IdyllicPersonalGuidance",true);
        }
        TowersAndReplays();
        PortalPockets();
        Console.WriteLine($"{checks} production Idyllic guidance checks passed");
    }

    static void TowersAndReplays()
    {
        using(var c=new Case())
        {
            c.Stage("Towers");var arena=c.Add("IdyllicDreamArena");arena.OnMapEffect(0x21,0x00800040);var shared=c.Add("IdyllicDreamSharedState");var towers=(GenericTowers)c.Add("IdyllicDreamElementalMeteor");
            uint[] oids=[0x1ebf25,0x1ebf25,0x1ebf28,0x1ebf28,0x1ebf27,0x1ebf27,0x1ebf26,0x1ebf26];
            WPos[] positions=[new(91f,96.5f),new(109f,103.5f),new(82.5f,96.5f),new(117.5f,103.5f),new(91f,103.5f),new(109f,96.5f),new(82.5f,103.5f),new(117.5f,96.5f)];
            for(var i=0;i<8;++i){towers.OnActorEAnim(Actor((ulong)i+500,oids[i],positions[i]),0x00010002);if(i<4){var status=new ActorStatus(4164,0,DateTime.MaxValue,0);towers.OnStatusGain(c.Party[i],ref status);}}
            towers.GetType().GetMethod("CreateTowers")!.Invoke(towers,null);
            for(var slot=0;slot<8;++slot)
            {
                var plan=c.Plan(slot);var expectedIndex=slot<2?slot+4:slot is 4 or 5?slot-4:slot;
                Check(plan.stage=="tower"&&plan.point is {} p&&p.InCircle(positions[expectedIndex],3),$"Tower guide follows role and light-vulnerability swap: slot={slot} assigned={towers.GetType().GetMethod("GetAssignedTower")!.Invoke(towers,[slot])} expected={expectedIndex} stage={plan.stage} point={plan.point} text={plan.text}");
                var point=plan.point!.Value;c.Party[slot].PosRot.X=point.X;c.Party[slot].PosRot.Z=point.Z;
                if(slot is 4 or 5){var direction=(point-positions[expectedIndex]).Normalized();var landing=point+direction*23.5f;Check(c.Module.Arena.InBounds(landing)&&(landing.X<100)!=(point.X<100),"Wind marker produces a landing on the other actual platform");}
                if(slot is 6 or 7){var direction=(point-positions[expectedIndex]).ToAngle();var beam=new AOEShapeRect(50,5);Check(positions.Where((_,i)=>i!=expectedIndex).All(p=>!beam.Check(p,positions[expectedIndex],direction)),"Dark tower aims outside without clipping neighboring tower centers");}
            }
            towers.Update();c.Stage("Elements");c.Party[2].Statuses[0]=new(4768,0,DateTime.MaxValue,0);Check(c.Plan(2).stage=="hold"&&c.Plan(2).point==c.Party[2].Position,"Pyretic explicitly holds position");
            Check(c.Plan(4).point==null,"Wind does not send player back to the old tower before knockback movement arrives");
            c.Party[4].PosRot.X=114;c.Party[4].PosRot.Z=100;Check(c.Plan(4).point==new WPos(109,100),"After wind knockback, guide stays on the new platform");
        }
        foreach(var cardinal in new[]{true,false})foreach(var wave in new[]{1,2})
        {
            using var c=new Case();c.Stage(wave==1?"Reenactment1":"Reenactment2");var towers=(GenericTowers)c.Add("IdyllicDreamHeavySlamPlayer");var burst=(GenericAOEs)c.Add("IdyllicDreamManaBurstPlayer");
            var useCardinal=wave==1?cardinal:!cardinal;
            WPos[] stacks=useCardinal?[new(100,86),new(114,100)]:[new(110,90),new(110,110)];
            WPos[] defams=useCardinal?[new(100,114),new(86,100)]:[new(90,90),new(90,110)];
            foreach(var point in stacks)towers.Towers.Add(new(point,5,2,6));
            var predicted=(List<GenericAOEs.AOEInstance>)burst.GetType().GetField("_predicted",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(burst)!;
            foreach(var point in defams)predicted.Add(new(new AOEShapeCircle(20),point));
            for(var slot=0;slot<8;++slot){var plan=c.Plan(slot);var assigned=slot<2?stacks[1]:stacks[0];Check(plan.stage=="reenactment"&&plan.point is {} p&&p.InCircle(assigned,5),"DN replay gives tanks and party their distinct live clone stack");Check(defams.All(p=>!plan.point!.Value.InCircle(p,20)),"Replayed clone marker is outside both independent defamation circles");}
        }
    }
    static void PortalPockets()
    {
        foreach(var step in new[]{"PortalDodge","FinalDodge"})
        {
            using var c=new Case();c.Stage(step);
            var arena=c.Add("IdyllicDreamArena");if(step=="PortalDodge")arena.OnMapEffect(0x21,0x00800040);
            Check(c.Plan(0).point==null,"No portal marker before the stored attack pattern is known");
            var stored=c.Add("IdyllicDreamPowerGusherSnakingKick");Set(stored,"Visible",true);Set(stored,"Risky",true);Set(stored,"WatchTeleport",true);
            var predicted=(List<GenericAOEs.AOEInstance>)stored.GetType().GetField("_predicted",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(stored)!;
            predicted.Add(new(new AOEShapeCircle(10),new(86,100)));
            predicted.Add(new(new AOEShapeCone(60,45.Degrees()),new(114,112)));
            for(var slot=0;slot<8;++slot)
            {
                var p=c.Plan(slot);Check(p.stage=="dodge"&&p.point!=null,"Portal/final stage gives an observed-pattern destination");
                Check(p.point!.Value.X>100&&p.point.Value.Z<112&&c.Module.Arena.InBounds(p.point.Value),"Portal pocket stays on the uncovered platform and north of the recorded-direction cone");
            }
        }
    }

}
