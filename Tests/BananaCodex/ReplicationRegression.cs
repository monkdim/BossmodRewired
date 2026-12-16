using BossMod;
using BossMod.Dawntrail.Savage.M12S2Lindwurm;
using System.Reflection;
using System.Text.Json;

static class ReplicationRegression
{
    public static int Run()
    {
        var checks = 0;
        void Check(bool pass, string message) { if (!pass) throw new Exception(message); ++checks; }
        var center = new WPos(100, 100);
        float Dist(WPos a, WPos b) => MathF.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Z-b.Z)*(a.Z-b.Z));
        using var data = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures/replication1-formations.json")));
        var formations = 0;
        foreach (var row in data.RootElement.EnumerateArray())
        {
            ++formations;
            for (var turn = 0; turn < 4; ++turn)
            {
                var angle = turn * MathF.PI / 2;
                WPos Rotate(float x, float z) => new(100+(x-100)*MathF.Cos(angle)-(z-100)*MathF.Sin(angle), 100+(x-100)*MathF.Sin(angle)+(z-100)*MathF.Cos(angle));
                var clones = row.GetProperty("fire").EnumerateArray().Concat(row.GetProperty("dark").EnumerateArray())
                    .Select(p => Rotate(p[0].GetSingle(), p[1].GetSingle())).ToArray();
                var cones = row.GetProperty("cones").EnumerateArray().Select(c => new Replication1Positions.Cone(
                    Rotate(c[0].GetSingle(),c[1].GetSingle()), new(c[2].GetSingle()-angle))).ToArray();
                var points = Replication1Positions.Solve(center, clones, cones);
                Check(points is { Length: 6 }, $"Recorded Rep1 formation {formations}, rotation {turn}: complete plan");
                // Expand both fire locations to two distinct assigned players. Check targeting independently
                // of the production Compatible/Clear methods, including all eight party members.
                int[] locations = [0,0,1,1,2,3,4,5];
                int[] groups = [0,0,1,1,2,2,3,3];
                var party = locations.Select(i => points![i]).ToArray();
                for (var c = 0; c < 4; ++c)
                {
                    var nearest = Enumerable.Range(0,8).OrderBy(i => Dist(party[i],clones[c])).Take(c < 2 ? 1 : 2);
                    Check(nearest.All(i => groups[i] == c), "All clones select their intended elemental group");
                }
                for (var i = 0; i < 8; ++i)
                {
                    Check(Dist(party[i], center) < 20, "Rep1 destination inside arena");
                    var nearby = Enumerable.Range(0,8).Where(j => Dist(party[i],party[j]) <= 5).ToArray();
                    Check(groups[i] < 2 ? nearby.Length == 2 && nearby.All(j => groups[j] == groups[i]) : nearby.Length == 1,
                        "Fire hits exactly its pair; dark hits only its recipient");
                    foreach (var cone in cones)
                    {
                        var dx=party[i].X-cone.Origin.X; var dz=party[i].Z-cone.Origin.Z;
                        var angularDelta = MathF.Atan2(dx,dz)-cone.Rotation.Rad;
                        var separation = MathF.Abs(MathF.Atan2(MathF.Sin(angularDelta),MathF.Cos(angularDelta)));
                        Check(separation > MathF.PI/12, "Destination outside recorded Winged Scourge cone");
                    }
                }
                Check(Replication1Positions.Solve(center, clones, cones[..7]) == null, "Incomplete cone pattern withholds green positions");
            }
        }
        Check(formations == 85, "All 85 complete recorded Rep1 formations covered");

        var module = new BossModule();
        var staging = new Replication2Staging { PlayersAssigned=true, WurmsAssigned=true };
        module.Components[typeof(Replication2Staging)] = staging;
        Replication2Role[] roles = [Replication2Role.Boss,Replication2Role.None,Replication2Role.Cone1,Replication2Role.Cone2,
            Replication2Role.Stack1,Replication2Role.Stack2,Replication2Role.Defam1,Replication2Role.Defam2];
        for (var i=0;i<8;++i)
        {
            staging.PlayersBySlot[i] = new();
            staging.WurmsBySlot[i] = roles[i] == Replication2Role.None ? null : new() { AssignedRole=roles[i] };
            module.Raid.Actors[i].Position=BananaCodexPositions.Stack(roles[i],module.PrimaryActor.Position);
        }
        module.Components[typeof(Replication2HeavySlam)] = new Replication2HeavySlam
        {
            Stacks=[new(module.Raid.Actors[4]),new(module.Raid.Actors[5])]
        };
        var guide = new BananaCodexGuidance(module);
        var destination = typeof(BananaCodexGuidance).GetMethod("Destination",BindingFlags.NonPublic|BindingFlags.Instance)!;
        (WPos? Position,string Instruction) Plan(int i) => ((WPos?,string))destination.Invoke(guide,[i,module.Raid.Actors[i]])!;
        var facing = typeof(BananaCodexGuidance).GetMethod("SafeFacing",BindingFlags.NonPublic|BindingFlags.Instance)!;
        void Hit(AID id) => guide.OnEventCast(module.PrimaryActor,new(new((uint)id)));
        guide.OnCastStarted(module.PrimaryActor,new(new((uint)AID.FirefallSplashCast)));
        Hit(AID.ManaBurstAOE);Hit(AID.ManaBurstAOE);Hit(AID.ManaBurstAOE);
        for (var i=0;i<8;++i)
            Check(Plan(i).Position == module.Raid.Actors[i].Position, "All eight players receive the intended stack assembly position");
        foreach (var stackSlot in new[]{4,5})
            Check(module.Raid.Actors.Count(p => p.Position.InCircle(module.Raid.Actors[stackSlot].Position,5))==4,
                "Each Heavy Slam covers exactly four players without overlap");
        foreach(var coneSlot in new[]{2,3})
        {
            var actor=module.Raid.Actors[coneSlot];
            var green=(WDir?)facing.Invoke(guide,[actor]);
            Check(green.HasValue,"Cone holder receives facing before stacks resolve");
            var toBoss=module.PrimaryActor.Position-actor.Position;
            Check((green!.Value.X*toBoss.X+green.Value.Z*toBoss.Z)/Dist(actor.Position,module.PrimaryActor.Position) > MathF.Cos(MathF.PI/6),
                "Banana cone faces toward boss, as raidplan slide 21 requires");
            foreach(var other in module.Raid.Actors.Where(p=>p!=actor))
            {
                var delta=other.Position-actor.Position;
                Check((delta.X*green.Value.X+delta.Z*green.Value.Z)/Dist(actor.Position,other.Position) < MathF.Cos(MathF.PI/6),
                    "Recommended cone clears every other living player with margin");
            }
            module.Arena.LineColors.Clear();guide.DrawArenaForeground(coneSlot,actor);
            Check(module.Arena.LineColors.Contains(0xff0000ff),"Red current facing is visible during stack preparation");
        }
        Hit(AID.HeavySlam);Hit(AID.HeavySlam);
        Check(Plan(2).Position==module.Raid.Actors[2].Position,"Cone position stays stable after stack resolution");
        module.Raid.Actors[2].Position=new(110,110);
        Check(Plan(2).Position!=module.Raid.Actors[2].Position,"Projection marker does not blindly bless current position");
        for(var i=0;i<8;++i) module.Raid.Actors[i].Position=BananaCodexPositions.Netherwrath(roles[i],module.PrimaryActor.Position);
        var order=Enumerable.Range(0,8).OrderBy(i=>Dist(module.Raid.Actors[i].Position,module.PrimaryActor.Position)).ToArray();
        Check(order.Take(2).Order().SequenceEqual(new[]{4,5}),"Near Netherwrath selects the two stack holders");
        Check(order.TakeLast(2).Order().SequenceEqual(new[]{2,3}),"Far Netherwrath selects the two cone holders");
        foreach(var target in new[]{2,3,4,5})
            Check(module.Raid.Actors.Count(p=>p.Position.InCircle(module.Raid.Actors[target].Position,6))==2,
                "Each near/far stack covers exactly its pair");
        Hit(AID.TimelessSpite);
        module.Raid.Actors[1].Position=center;
        module.Components[typeof(Replication2ReenactmentTowers)]=new Replication2ReenactmentTowers { Towers=[new(new(86,114),module.WorldState.FutureTime(2))] };
        module.Components[typeof(Replication2ReenactmentAOEs)]=new Replication2ReenactmentAOEs { AOEs=[new(new(93,107))] };
        Check(Plan(1).Position==new WPos(86,114),"Blocked direct route retains the clear stack destination");
        Check(guide.Route(1,module.Raid.Actors[1],new(86,114)).Points.Length==0,"Impossible arrival deadline withholds the route rather than drawing through the hazard");
        guide.OnCastStarted(module.PrimaryActor,new(new((uint)AID.FirefallSplashCast)));
        guide.OnEventCast(module.PrimaryActor,new(new((uint)AID.FirefallSplash),new(90,100)));
        module.Raid.Actors[0].Position=new(120,100);
        Check(Plan(1).Position==new WPos(119,100) && Plan(1).Instruction.StartsWith("BLOCKED:"),"Contested farthest bait retains the east assignment with a blocked warning");
        module.Raid.Actors[0].Position=new(100,100);
        Check(Plan(1).Position==new WPos(119,100),"Uncontested east defamation retains its marker");
        return checks;
    }
}
