using BossMod;
using BossMod.Dawntrail.Savage.M12S2Lindwurm;

static class RouteRegression
{
    public static int Run()
    {
        int checks=0;
        void Check(bool ok,string why){++checks;if(!ok)throw new Exception(why);}
        float Distance(WPos a,WPos b)=>MathF.Sqrt((a-b).LengthSq());
        WPos center=new(100,100),boss=new(90,100);
        bool Inside(WPos p)=>Distance(p,center)<=19.6f;
        Replication2Route.Hazard Circle(WPos p,float radius,float at=-1,bool escape=false)=>new(x=>Distance(p,x)-radius,at,escape,p);
        void Validate(WPos[] route,List<Replication2Route.Hazard> hazards,float deadline)
        {
            float elapsed=0;
            for(int i=1;i<route.Length;++i)
            {
                var a=route[i-1];var b=route[i];var distance=Distance(a,b);
                for(int sample=0;sample<=100;++sample)
                {
                    var f=sample/100f;var p=a+f*(b-a);
                    Check(Inside(p),"Every displayed segment remains in the arena");
                    foreach(var hazard in hazards)
                        if(elapsed+distance*f/5.5f+.85f>=hazard.ActivatesIn)
                            Check(hazard.Distance(p)>=.64f,"Independently sampled route clears pending hazards with margin");
                }
                elapsed+=distance/5.5f;
            }
            Check(elapsed<=deadline,"Route arrives before stack snapshot without Sprint");
        }
        foreach(var mirrored in new[]{false,true})
        {
            WPos start=new(90.1f,mirrored?90.1f:109.9f),goal=new(90.1f,mirrored?109.9f:90.1f);
            List<Replication2Route.Hazard> hazards=[Circle(boss,5.25f),Circle(new(110,100),20,3)];
            var path=Replication2Route.Find(start,goal,center,Inside,hazards,8);
            Check(path.Length>2,"Stack-to-stack path bends around the boss and east defamation");
            Check(path[0]==start&&path[^1]==goal,"Route ends at the assigned stack, not an intermediate waypoint");
            Validate(path,hazards,8);
            Check(Replication2Route.Find(start,goal,center,Inside,hazards,1).Length==0,"Impossible deadline does not fabricate a safe route");
            hazards.Add(Circle(goal,3));
            Check(Replication2Route.Find(start,goal,center,Inside,hazards,8).Length==0,"Covered endpoint is never advertised as safe");
        }
        var clear=Replication2Route.Find(new(100,110),new(100,90),center,Inside,[],8);
        Check(clear.Length==2,"Clear route uses one simple line");
        Check(Replication2Route.Find(new(100,110),new(100,90),center,Inside,[Circle(new(100,90),3,5)],8).Length==0,"Do not arrive early and wait in an upcoming hazard");
        Check(Replication2Route.Find(new(90,103),new(90,111),center,Inside,[Circle(boss,5.25f,-1,true)],8).Length>0,"Player inside boss ring can exit outward");
        Check(!Replication2Route.SegmentClear(new(88,106),new(85,106),0,Inside,[Circle(new(87.87671f,100.1449f),5.25f,-1,true)]),"Captured near-tangent edge cannot dip back into boss clearance between samples");
        Check(!Replication2Route.SegmentClear(new(100,100),new(101,100),0,Inside,[new(p=>MathF.Abs(p.X-100.1f)+.61f,-1)]),"Reserve clearance for a narrow cone-distance minimum between samples");
        var m=new BossModule();var staging=new Replication2Staging{PlayersAssigned=true,WurmsAssigned=true};
        m.Components[typeof(Replication2Staging)]=staging;
        staging.PlayersBySlot[0]=new();m.Raid.Actors[0].Position=new(90.1f,109.9f);
        var towers=new Replication2ReenactmentTowers{Towers=[new(new(90.1f,109.9f),m.WorldState.FutureTime(2)),new(new(90.1f,90.1f),m.WorldState.FutureTime(10))]};
        m.Components[typeof(Replication2ReenactmentTowers)]=towers;
        var guide=new BananaCodexGuidance(m);guide.OnEventCast(m.PrimaryActor,new(new((uint)AID.TimelessSpite)));
        var hints=new TextHints();guide.AddHints(0,m.Raid.Actors[0],hints);
        Check(hints.Values.Any(x=>x.Item1.StartsWith("HOLD:")),"Stay in current stack until it resolves");
        towers.Towers.RemoveAt(0);m.WorldState.Now=m.WorldState.Now.AddSeconds(2);
        var route=guide.Route(0,m.Raid.Actors[0],towers.Towers[0].Position);
        Check(route.Points.Length>2,"After resolution guide routes to second stack around boss");
        guide.DrawArenaForeground(0,m.Raid.Actors[0]);
        Check(m.Arena.Labels.Contains("STACK HERE"),"Destination explicitly identifies required stack");
        Check(m.Arena.Lines.Count>route.Points.Length-1,"Route has directional arrowheads");
        Check(!guide.Relevant(0,m.Raid.Actors[0],p=>Distance(p,new(115,100))-1),"Unrelated remote hazard is quiet in personal view");
        Check(guide.Relevant(0,m.Raid.Actors[0],p=>Distance(p,route.Points[1])-1),"Hazard intersecting route remains visible");
        Service.Config.Current.Rep2PersonalFocus=false;
        Check(guide.Relevant(0,m.Raid.Actors[0],p=>Distance(p,new(115,100))-1),"Full overview setting restores remote hazard");
        Service.Config.Current.Rep2PersonalFocus=true;
        var proteans=new Replication2ReenactmentScaldingWaves();
        m.Components[typeof(Replication2ReenactmentScaldingWaves)]=proteans;
        var movingBait=new Replication2ReenactmentScaldingWaves.Bait(m.Raid.Actors[1]){Activation=m.WorldState.FutureTime(3)};
        proteans.CurrentBaits.Add(movingBait);
        var beforeTurn=guide.Route(0,m.Raid.Actors[0],towers.Towers[0].Position);
        movingBait.Rotation=90.Degrees();
        var afterTurn=guide.Route(0,m.Raid.Actors[0],towers.Towers[0].Position);
        Check(!ReferenceEquals(beforeTurn,afterTurn),"Another player's changed cone immediately invalidates the displayed route");
        Check(ReferenceEquals(afterTurn,guide.Route(0,m.Raid.Actors[0],towers.Towers[0].Position)),"Unchanged geometry reuses the same route within one display update");
        m.Raid.Actors[0].Position=towers.Towers[0].Position;
        movingBait.Source.Position=m.Raid.Actors[0].Position-new WDir(0,5);
        movingBait.Rotation=0.Degrees();
        m.Arena.Markers.Clear();m.Arena.Labels.Clear();
        guide.DrawArenaForeground(0,m.Raid.Actors[0]);
        Check(m.Arena.Markers.Count>0&&m.Arena.MarkerColors[^1]==Colors.Danger&&!m.Arena.Labels.Contains("HOLD"),"Never show HOLD or a green destination inside another player's imminent cone");
        hints=new();guide.AddHints(0,m.Raid.Actors[0],hints);
        Check(hints.Values.Any(x=>x.Item1.Contains("BLOCKED:")),"Covered personal destination gives an explicit cone warning");
        Check(guide.Relevant(0,m.Raid.Actors[0],p=>Distance(p,new(115,100))-1),"Unsafe destination restores the full danger overview");
        movingBait.Activation=m.WorldState.FutureTime(30);
        m.Arena.Markers.Clear();m.Arena.MarkerColors.Clear();
        guide.DrawArenaForeground(0,m.Raid.Actors[0]);
        Check(m.Arena.Markers.Count==1,"A cone after the current stack deadline does not hide the current assignment");
        proteans.CurrentBaits.Clear();
        staging.DefamationsRecorded=false;
        m.Arena.Markers.Clear();guide.DrawArenaForeground(0,m.Raid.Actors[0]);
        Check(m.Arena.Markers.Count==0&&!guide.HasAssignment(0),"Incomplete replay evidence withholds personal marker");
        Check(guide.Relevant(0,m.Raid.Actors[0],p=>Distance(p,new(115,100))-1),"Incomplete assignment restores full danger overview");
        staging.DefamationsRecorded=true;staging.ReplayAssignmentsChanged=true;
        Check(!guide.HasAssignment(0),"Stolen far bait cannot retain a normal-strategy assignment");
        hints=new();guide.AddHints(0,m.Raid.Actors[0],hints);
        Check(hints.Values.Any(x=>x.Item1.Contains("changed")),"Unexpected replay assignment gives an explicit warning");
        return checks;
    }
}
