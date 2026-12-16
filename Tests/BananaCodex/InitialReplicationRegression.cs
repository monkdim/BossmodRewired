using BossMod;
using BossMod.Dawntrail.Savage.M12S2Lindwurm;
using System.Text.Json;

static class InitialReplicationRegression
{
    public static int Run()
    {
        int checks = 0;
        void Check(bool ok, string why) { ++checks; if (!ok) throw new Exception(why); }
        using var data = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures/replication1-initial-dec09.json")));
        var center = new WPos(100, 100);
        foreach (var row in data.RootElement.EnumerateArray())
        {
            WPos Point(JsonElement a) => new(a[0].GetSingle(), a[1].GetSingle());
            var preferred = row.GetProperty("preferred").EnumerateArray().Select(Point).ToArray();
            var sources = row.GetProperty("sources").EnumerateArray().Select(s => new Replication1InitialPositions.Source(Point(s.GetProperty("position")), s.GetProperty("stack").GetBoolean())).ToArray();
            var cones = row.GetProperty("cones").EnumerateArray().Select(c => new Replication1Positions.Cone(Point(c.GetProperty("origin")), new(c.GetProperty("rotation").GetSingle()))).ToArray();
            var result = Replication1InitialPositions.Solve(center, preferred, sources, cones);
            Check(result != null, $"Recorded first-volley pattern {row.GetProperty("at")} finds a complete safe formation");
            int Group(WPos p) => (p.X >= 100 ? 1 : 0) + (p.Z >= 100 ? 2 : 0);
            float Dist(WPos a, WPos b) => MathF.Sqrt((a-b).LengthSq());
            foreach (var src in sources)
            {
                var expectedTargets = Enumerable.Range(0,8).OrderBy(i => MathF.Round(Dist(preferred[i], src.Position),1)).ThenBy(i => preferred[i].X).ThenBy(i => preferred[i].Z).Take(src.Stack ? 1 : 2).ToArray();
                var targets = Enumerable.Range(0,8).OrderBy(i => Dist(result![i], src.Position)).Take(src.Stack ? 1 : 2).ToArray();
                Check(targets.Order().SequenceEqual(expectedTargets.Order()), "Initial clone keeps the intended quadrant pair");
                foreach (var i in targets)
                {
                    var hit = Enumerable.Range(0,8).Where(j => Dist(result![i], result[j]) <= 5).ToArray();
                    Check(src.Stack ? hit.Length == 2 && hit.All(j => Group(preferred[j]) == Group(preferred[i])) : hit.Length == 1, "Initial fire hits exactly two, dark spreads hit one each");
                }
            }
            for (var i = 0; i < 8; ++i)
            {
                Check(Dist(result![i], preferred[i]) <= 4.51f && Group(result[i]) == Group(preferred[i]), "Adjustment keeps the role quadrant and stays nearby");
                foreach (var cone in cones)
                {
                    var d = result[i] - cone.Origin;
                    var delta = MathF.Atan2(d.X,d.Z) - cone.Rotation.Rad;
                    Check(MathF.Abs(MathF.Atan2(MathF.Sin(delta),MathF.Cos(delta))) > MathF.PI/12, "First-volley spot avoids recorded cone");
                }
            }
            var reordered = Replication1InitialPositions.Solve(center, preferred.Reverse().ToArray(), sources.Reverse().ToArray(), cones.Reverse().ToArray());
            Check(reordered != null && result!.SequenceEqual(reordered.Reverse()), "Party-list and event arrival order do not change anyone's destination");
            Check(Replication1InitialPositions.Solve(center, preferred, sources, cones[..3]) == null, "Incomplete first-volley pattern is not guessed");
        }
        return checks;
    }
}
