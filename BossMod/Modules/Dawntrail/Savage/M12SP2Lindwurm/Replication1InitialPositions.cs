namespace BossMod.Dawntrail.Savage.M12S2Lindwurm;

// Move the complete initial formation, never chase another player's current position.
static class Replication1InitialPositions
{
    public readonly record struct Source(WPos Position, bool Stack);
    public static WPos[]? Solve(WPos center, WPos[] preferred, Source[] sources, Replication1Positions.Cone[] cones)
    {
        if (preferred.Length != 8 || sources.Length != 2 || cones.Length != 4 || sources.Count(s => s.Stack) != 1) return null;
        // The first volley has one fire clone, one dark clone and two cone clones.
        // Keep all four role pairs in their quadrants; the chosen fire pair stacks while other pairs remain separated.
        int Quadrant(WPos p) => (p.X >= center.X ? 1 : 0) + (p.Z >= center.Z ? 2 : 0);
        var groups = preferred.Select(Quadrant).ToArray();
        if (Enumerable.Range(0, 4).Any(g => groups.Count(x => x == g) != 2)) return null;
        // First fire targets the nearest player for one pair stack; dark targets the nearest two separately.
        var targets = sources.Select(s => Enumerable.Range(0, 8).OrderBy(i => MathF.Round(Replication1Positions.Distance(preferred[i], s.Position), 1)).ThenBy(i => preferred[i].X).ThenBy(i => preferred[i].Z).Take(s.Stack ? 1 : 2).ToArray()).ToArray();
        var fire = Array.FindIndex(sources, s => s.Stack);
        var fireGroups = targets[fire].Select(i => groups[i]).ToArray();
        if (fireGroups.Distinct().Count() != 1) return null;
        var candidates = preferred.Select(p =>
        {
            var result = new List<WPos>();
            for (var x = -9; x <= 9; ++x)
                for (var z = -9; z <= 9; ++z)
                {
                    var q = p + new WDir(x * .5f, z * .5f);
                    if (x * x + z * z <= 81 && (q.X - center.X) * (p.X - center.X) > 0 && (q.Z - center.Z) * (p.Z - center.Z) > 0
                        && Replication1Positions.Clear(q, center, cones)) result.Add(q);
                }
            return result.OrderBy(q => (q - p).LengthSq()).ThenBy(q => q.X).ThenBy(q => q.Z).ToArray();
        }).ToArray();
        var positions = new WPos[8]; var visits = 0;
        bool Compatible(int i, WPos p, int j, WPos q)
        {
            var distance = Replication1Positions.Distance(p, q);
            if (groups[i] == groups[j])
            {
                if (fireGroups.Contains(groups[i]) ? distance > 4.5f : distance < 5.5f) return false;
            }
            else if (distance < 5.5f) return false;
            for (var c = 0; c < sources.Length; ++c)
            {
                var it = targets[c].Contains(i); var jt = targets[c].Contains(j);
                if (it && !jt && Replication1Positions.Distance(p, sources[c].Position) + .5f > Replication1Positions.Distance(q, sources[c].Position)) return false;
                if (jt && !it && Replication1Positions.Distance(q, sources[c].Position) + .5f > Replication1Positions.Distance(p, sources[c].Position)) return false;
            }
            return true;
        }
        bool Search(int[] remaining, WPos[][] choices)
        {
            if (remaining.Length == 0) return true;
            var i = remaining.OrderBy(n => choices[n].Length).ThenBy(n => preferred[n].X).ThenBy(n => preferred[n].Z).First();
            var rest = remaining.Where(n => n != i).ToArray();
            foreach (var p in choices[i])
            {
                if (++visits > 200000) return false;
                var next = (WPos[][])choices.Clone(); var valid = true;
                foreach (var j in rest)
                {
                    next[j] = choices[j].Where(q => Compatible(i, p, j, q)).ToArray();
                    if (next[j].Length == 0) { valid = false; break; }
                }
                if (valid) { positions[i] = p; if (Search(rest, next)) return true; }
            }
            return false;
        }
        return Search(Enumerable.Range(0, 8).ToArray(), candidates) ? positions : null;
    }
}
