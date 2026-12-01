namespace BossMod.Dawntrail.Savage.M12S2Lindwurm;

// Six locations: inner/outer fire pairs, inner support/DPS dark, outer support/DPS dark.
// Validate the whole formation: a locally clear point can still steal another clone's bait.
static class Replication1Positions
{
    public readonly record struct Cone(WPos Origin, Angle Rotation);
    public static float Distance(WPos a, WPos b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
    public static int Group(int index) => index < 2 ? index : index < 4 ? 2 : 3;

    public static WPos[] Preferred(WPos center, WPos[] clones)
    {
        WPos Outer(int index) => center + (index switch
        {
            0 => new WDir(0, -14), 1 => new WDir(14, 0), 2 => new WDir(0, 14), _ => new WDir(-14, 0)
        });
        (int CW, int CCW) Flanks(WPos p) => p.X >= center.X
            ? (p.Z < center.Z ? (1, 0) : (2, 1)) : (p.Z >= center.Z ? (3, 2) : (0, 3));
        WPos Inner(int index)
        {
            var p = center + (index switch
            {
                0 => new WDir(0, -8), 1 => new WDir(8, 0), 2 => new WDir(0, 8), _ => new WDir(-8, 0)
            });
            return index is 0 or 2
                ? p + new WDir(p.X > clones[2].X ? 1 : -1, center.Z > p.Z ? 1 : -1)
                : p + new WDir(center.X > p.X ? 1 : -1, p.Z > clones[2].Z ? 1 : -1);
        }
        var distance = Distance(center, clones[0]);
        if (distance < 1)
            return [];
        var near = Flanks(clones[2]);
        var far = Flanks(clones[3]);
        return [center + (1.5f / distance) * (clones[0] - center), Outer(Flanks(clones[1]).CCW),
            Inner(near.CCW), Inner(near.CW), Outer(far.CCW), Outer(far.CW)];
    }

    public static bool Clear(WPos p, WPos center, Cone[] cones)
    {
        if (Distance(p, center) > 19.5f)
            return false;
        foreach (var cone in cones)
        {
            var delta = p - cone.Origin;
            var direction = cone.Rotation.ToDirection();
            var forward = delta.X * direction.X + delta.Z * direction.Z;
            var side = MathF.Abs(delta.X * direction.Z - delta.Z * direction.X);
            // Half-yalm clearance from a 50y, 15-degree-half-angle Winged Scourge.
            if (forward >= -0.5f && forward < 50.5f && side * MathF.Cos(MathF.PI / 12) - forward * MathF.Sin(MathF.PI / 12) < 0.5f)
                return false;
        }
        return true;
    }

    public static bool Compatible(WPos a, int aIndex, WPos b, int bIndex, WPos[] clones)
    {
        if (Distance(a, b) < 5.5f)
            return false;
        var ag = Group(aIndex);
        var bg = Group(bIndex);
        return ag == bg || (Distance(a, clones[ag]) + 0.5f <= Distance(b, clones[ag])
            && Distance(b, clones[bg]) + 0.5f <= Distance(a, clones[bg]));
    }

    public static WPos[]? Solve(WPos center, WPos[] clones, Cone[] cones)
    {
        if (clones.Length != 4 || cones.Length < 8)
            return null; // Wait for the complete second-volley pattern.
        var preferred = Preferred(center, clones);
        if (preferred.Length != 6)
            return null;
        var candidates = new List<WPos>[6];
        for (var i = 0; i < candidates.Length; ++i)
        {
            var list = candidates[i] = [];
            for (var x = -8; x <= 8; ++x)
                for (var z = -8; z <= 8; ++z)
                {
                    var p = preferred[i] + new WDir(x * 0.5f, z * 0.5f);
                    if (x * x + z * z <= 64 && Clear(p, center, cones))
                        list.Add(p);
                }
            var target = preferred[i];
            list.Sort((a, b) =>
            {
                var distance = Distance(a, target).CompareTo(Distance(b, target));
                return distance != 0 ? distance : a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z);
            });
        }
        var result = new WPos[6];
        var visits = 0;
        bool Search(int index)
        {
            if (index == result.Length)
                return true;
            foreach (var candidate in candidates[index])
            {
                if (++visits > 200000)
                    return false;
                var valid = true;
                for (var j = 0; j < index && valid; ++j)
                    valid = Compatible(candidate, index, result[j], j, clones);
                if (!valid)
                    continue;
                result[index] = candidate;
                if (Search(index + 1))
                    return true;
            }
            return false;
        }
        return Search(0) ? result : null;
    }
}
