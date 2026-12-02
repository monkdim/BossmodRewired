namespace BossMod.Dawntrail.Savage.M12S2Lindwurm;

// Visual walking guidance only. Pending hazards remain blocked after their predicted snapshot
// until their resolution event removes them; the planner never assumes a missing packet is safe.
static class Replication2Route
{
    public readonly record struct Hazard(Func<WPos, float> Distance, float ActivatesIn, bool AllowEscape = false, WPos? EscapeCenter = null);
    public const float Clearance = 0.65f;
    public const float Speed = 5.5f; // conservative normal running speed; never requires Sprint
    const float Lead = 1.1f; // includes the 150ms display cache and a movement/snapshot margin
    const int Width = 41, Cells = Width * Width, Start = Cells, Goal = Cells + 1;

    public static bool SegmentClear(WPos a, WPos b, float elapsed, Func<WPos, bool> inside, IReadOnlyList<Hazard> hazards)
    {
        foreach (var h in hazards)
            if (h.AllowEscape && h.EscapeCenter is { } center && h.Distance(a) < Clearance)
            {
                // Exact radial check prevents a nearly tangent grid edge dipping inward between samples.
                var radial = a - center;
                var movement = b - a;
                if (radial.X * movement.X + radial.Z * movement.Z < 0)
                    return false;
            }
            else if (h.AllowEscape && h.EscapeCenter is { } circleCenter)
            {
                var delta = b - a;
                var offset = a - circleCenter;
                var lengthSq = delta.LengthSq();
                var t = lengthSq > 0 ? Math.Clamp(-(offset.X * delta.X + offset.Z * delta.Z) / lengthSq, 0, 1) : 0;
                if (h.Distance(a + t * delta) < Clearance)
                    return false;
            }
        var distance = Replication1Positions.Distance(a, b);
        var samples = Math.Max(1, (int)MathF.Ceiling(distance / 0.2f));
        for (var i = 0; i <= samples; ++i)
        {
            var f = (float)i / samples;
            var p = a + f * (b - a);
            if (!inside(p))
                return false;
            foreach (var h in hazards)
                // Distance fields are 1-Lipschitz. Half the 0.2y sampling interval reserves
                // clearance between samples, including the narrow minimum behind a cone apex.
                if (elapsed + f * distance / Speed + Lead >= h.ActivatesIn && h.Distance(p) < Clearance + (h.AllowEscape ? 0 : 0.1f))
                {
                    // Starting inside the boss ring permits an outward exit, never a shortcut across it.
                    var previous = a + Math.Max(0, (float)(i - 1) / samples) * (b - a);
                    if (!h.AllowEscape || h.Distance(a) >= Clearance || h.Distance(p) + 0.001f < h.Distance(previous))
                        return false;
                }
        }
        return true;
    }

    public static WPos[] Find(WPos start, WPos goal, WPos center, Func<WPos, bool> inside, IReadOnlyList<Hazard> hazards, float deadline = 30)
    {
        if (!inside(start) || !inside(goal) || deadline <= 0)
            return [];
        // Hold at the destination through its resolution, including hazards that activate after arrival.
        foreach (var h in hazards)
            if (h.ActivatesIn <= deadline + Lead && h.Distance(goal) < Clearance)
                return [];
        if (SegmentClear(start, goal, 0, inside, hazards))
            return Replication1Positions.Distance(start, goal) / Speed <= deadline ? [start, goal] : [];

        WPos Point(int node) => node == Start ? start : node == Goal ? goal
            : center + new WDir(node % Width - 20, node / Width - 20);
        var distance = new float[Cells + 2];
        Array.Fill(distance, float.PositiveInfinity);
        var previous = new int[Cells + 2];
        Array.Fill(previous, -1);
        var open = new PriorityQueue<(int Node, float Cost), float>();
        distance[Start] = 0;
        open.Enqueue((Start, 0), 0);
        void Visit(int from, int to)
        {
            var a = Point(from); var b = Point(to);
            var cost = distance[from] + Replication1Positions.Distance(a, b) / Speed;
            if (cost >= distance[to] || cost > deadline || !SegmentClear(a, b, distance[from], inside, hazards))
                return;
            distance[to] = cost;
            previous[to] = from;
            open.Enqueue((to, cost), cost + Replication1Positions.Distance(b, goal) / Speed);
        }
        while (open.TryDequeue(out var next, out _))
        {
            var node = next.Node;
            if (next.Cost > distance[node])
                continue;
            if (node == Goal)
            {
                var route = new List<WPos>();
                for (var n = Goal; n != -1; n = previous[n])
                    route.Add(Point(n));
                route.Reverse();
                // Remove collinear grid points only: no unvalidated corner-cutting during smoothing.
                for (var i = route.Count - 2; i > 0; --i)
                {
                    var a = route[i] - route[i - 1]; var b = route[i + 1] - route[i];
                    if (MathF.Abs(a.X * b.Z - a.Z * b.X) < 0.001f && a.X * b.X + a.Z * b.Z > 0)
                        route.RemoveAt(i);
                }
                return [.. route];
            }
            if (Replication1Positions.Distance(Point(node), goal) <= 2)
                Visit(node, Goal);
            var p = Point(node) - center;
            var x = (int)MathF.Round(p.X) + 20; var z = (int)MathF.Round(p.Z) + 20;
            for (var dz = -1; dz <= 1; ++dz)
                for (var dx = -1; dx <= 1; ++dx)
                {
                    var nx = x + dx; var nz = z + dz;
                    if (nx is < 0 or >= Width || nz is < 0 or >= Width || dx == 0 && dz == 0 && node != Start)
                        continue;
                    Visit(node, nz * Width + nx);
                }
        }
        return [];
    }
}
