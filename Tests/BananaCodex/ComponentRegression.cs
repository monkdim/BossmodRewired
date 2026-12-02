using BossMod;
using BossMod.Dawntrail.Savage.M12S2Lindwurm;
using System.Reflection;
using System.Text.Json;

static class ComponentRegression
{
    public static int Run()
    {
        var checks=0;
        void Check(bool pass,string message) { if(!pass)throw new Exception(message); ++checks; }
        using var data=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Fixtures/replication1-formations.json")));
        foreach(var row in data.RootElement.EnumerateArray())
        {
            var module=new BossModule();
            var bait=new Replication1SecondBait(module);
            module.Components[typeof(Replication1SecondBait)]=bait;
            var wings=new WingedScourge();module.Components[typeof(WingedScourge)]=wings;
            var guide=new Replication1Guidance(module);
            var fire=new Actor{InstanceID=100};var dark=new Actor{InstanceID=101};
            bait.OnCastStarted(fire,new(new((uint)AID.TopTierSlamCast)));
            bait.OnCastStarted(dark,new(new((uint)AID.MightyMagicCast)));
            int[] fireSlots=[0,2,4,6]; // MT/M1 inner pair, H1/R1 outer pair.
            foreach(var i in fireSlots) module.Raid.Actors[i].Statuses.Add((uint)SID.DarkResistanceDownII);
            foreach(var i in new[]{1,5}) module.Raid.Actors[i].Statuses.Add((uint)SID.FireResistanceDownII);
            bait.OnEventCast(fire,new(new((uint)AID.TopTierSlamStack)));
            bait.OnEventCast(dark,new(new((uint)AID.MightyMagicSpread)));
            bait.OnEventCast(dark,new(new((uint)AID.MightyMagicSpread)));
            var positions=row.GetProperty("fire").EnumerateArray().Concat(row.GetProperty("dark").EnumerateArray())
                .Select(p=>new WPos(p[0].GetSingle(),p[1].GetSingle())).ToArray();
            var children=positions.Select((p,i)=>new Actor{InstanceID=(ulong)(200+i),Position=p}).ToArray();
            foreach(var child in children)module.WorldState.Actors.Values[child.InstanceID]=child;
            bait.OnActorPlayActionTimelineSync(fire,[(200,0x11D3),(201,0x11D3)]);
            bait.OnActorPlayActionTimelineSync(dark,[(202,0x11D3),(203,0x11D3)]);
            foreach(var child in children)bait.OnEventCast(child,new(new((uint)AID.Dash),child.Position));
            Check(bait.FinalClones.Count==4,"Production component tracks both split children and final dash positions");
            guide.DrawArenaForeground(0,module.Raid.Actors[0]);
            Check(module.Arena.Markers.Count==0,"Actual personal guide waits for complete cone pattern");
            wings.AOEs=row.GetProperty("cones").EnumerateArray().Select(c=>new AOEInstance(new(),new(c[0].GetSingle(),c[1].GetSingle()),new(c[2].GetSingle()))).ToArray();
            var points=Replication1Positions.Solve(module.Center,positions,wings.AOEs.Select(c=>new Replication1Positions.Cone(c.Origin,c.Rotation)).ToArray())!;
            int[] expectedLocations=[0,2,1,4,0,3,1,5];
            for(var i=0;i<8;++i)
            {
                module.Raid.Actors[i].Position=points[expectedLocations[i]];
                module.Arena.Markers.Clear();guide.DrawArenaForeground(i,module.Raid.Actors[i]);
                Check(module.Arena.Markers.SequenceEqual(new[]{points[expectedLocations[i]]}),"Actual guide routes role/debuff to validated destination");
            }
            var hints=new TextHints();guide.AddHints(0,module.Raid.Actors[0],hints);
            Check(hints.Values.All(h=>!h.Item1.Contains("Bait order is wrong")),"Complete intended formation satisfies live bait check");
            module.Raid.Actors[1].Position=new(119,119);module.Raid.Actors[5].Position=new(119,118);
            hints=new();guide.AddHints(0,module.Raid.Actors[0],hints);
            Check(hints.Values.Any(h=>h.Item1.Contains("Bait order is wrong")),"Missing dark baiters trigger warning on fire player");
            foreach(var actor in module.Raid.Actors)actor.Statuses.Clear();
            foreach(var i in fireSlots)module.Raid.Actors[i].Statuses.Add((uint)SID.FireResistanceDownII);
            bait.OnEventCast(children[0],new(new((uint)AID.TopTierSlamStack)));
            bait.OnEventCast(children[1],new(new((uint)AID.TopTierSlamStack)));
            wings.AOEs=[]; // Cones resolved; dark snapshot still pending.
            for(var i=0;i<8;++i)
            {
                module.Arena.Markers.Clear();guide.DrawArenaForeground(i,module.Raid.Actors[i]);
                Check(module.Arena.Markers.SequenceEqual(new[]{points[expectedLocations[i]]}),"Second-volley statuses and disappearing cones cannot flip the established assignment");
            }
        }
        var m=new BossModule();var staging=new Replication2Staging();
        m.Components[typeof(Replication2Staging)]=staging;
        staging.WurmsBySlot[6]=new(){AssignedRole=Replication2Role.Defam1};
        staging.WurmsBySlot[7]=new(){AssignedRole=Replication2Role.Defam2};
        foreach(var actor in m.Raid.Actors)actor.Position=new(100,100);
        m.Raid.Actors[0].Position=new(120,100);
        var burst=new Replication2ManaBurst(m);
        Check(burst.Spreads.Select(s=>s.Target.InstanceID).Order().SequenceEqual(new ulong[]{1,7,8}),"Actual Mana Burst component chooses farthest player plus tethered defamations");
        m.Raid.Actors[1].Position=new(121,100);burst.Update();
        Check(burst.Spreads.Any(s=>s.Target==m.Raid.Actors[1])&&!burst.Spreads.Any(s=>s.Target==m.Raid.Actors[0]),"Far defamation prediction follows changed distance ordering");
        m.Raid.Actors[1].IsDead=true;burst.Update();
        Check(burst.Spreads.All(s=>s.Target!=m.Raid.Actors[1]),"Dead player cannot steal predicted far bait");
        burst.OnEventCast(m.PrimaryActor,new(new((uint)AID.ManaBurstAOE),m.Raid.Actors[0].Position));
        var remaining=burst.Spreads.ToArray();m.Raid.Actors[2].Position=new(122,100);burst.Update();
        Check(burst.Spreads.SequenceEqual(remaining),"Resolving defamations do not retarget during packet sequence");
        foreach(var spread in remaining)
        {
            var packet=new ActorCastEvent(new((uint)AID.ManaBurstAOE)){Targets=[new(spread.Target.InstanceID)]};
            burst.OnEventCast(m.PrimaryActor,packet);
            Check(staging.RecordedDefamations[m.Raid.FindSlot(spread.Target.InstanceID)],"Actual recipient is recorded even without a ground-target position");
        }
        burst.OnEventCast(m.PrimaryActor,new(new((uint)AID.ManaBurstAOE)){Targets=[new(m.Raid.Actors[4].InstanceID)]});
        Check(staging.RecordedDefamations[4],"Actual lone recipient overrides a stale far-bait prediction");
        return checks;
    }
}
