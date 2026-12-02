namespace BossMod.Dawntrail.Savage.M12S2Lindwurm;

sealed partial class BananaCodexGuidance
{
    internal sealed record RouteResult(WPos Start, WPos Destination, DateTime Calculated, WPos[] Points, int GeometryStamp);
    readonly Dictionary<int, RouteResult> _routes = [];
    bool Navigating => _step is Step.Replay or Step.Netherwrath;
    public bool PersonalFocus => Enabled && Service.Config.Get<M12S2LindwurmConfig>().Rep2PersonalFocus;
    public bool ReplayStacksActive => Enabled && _step == Step.Replay;
    public bool HasAssignment(int slot) => Role(slot) != null
        && (!Navigating || _staging.DefamationsRecorded && !_staging.ReplayAssignmentsChanged);

    float Deadline(int slot, Actor actor, WPos target)
    {
        var now = WorldState.FutureTime(0);
        if (_step == Step.Netherwrath)
            return Math.Max(0, (float)(_netherwrathDeadline - now).TotalSeconds);
        foreach (var tower in Module.FindComponent<Replication2ReenactmentTowers>()?.Towers ?? [])
            if (tower.Position.InCircle(target, 0.5f))
                return Math.Max(0, (float)(tower.Activation - now).TotalSeconds - 0.25f);
        foreach (var bait in Module.FindComponent<Replication2ReenactmentScaldingWaves>()?.CurrentBaits ?? [])
            if (bait.Target == actor)
                return Math.Max(0, (float)(bait.Activation - now).TotalSeconds - 0.25f);
        return 8;
    }

    internal RouteResult Route(int slot, Actor actor, WPos target)
    {
        var now = WorldState.FutureTime(0);
        var proteans = Module.FindComponent<Replication2ReenactmentScaldingWaves>();
        var geometry = new HashCode();
        geometry.Add(Module.PrimaryActor.Position);
        geometry.Add(Module.PrimaryActor.HitboxRadius);
        if (proteans != null)
            foreach (var bait in proteans.CurrentBaits)
            {
                geometry.Add(bait.Source.Position);
                geometry.Add(bait.Rotation);
                geometry.Add(bait.Target.InstanceID);
                geometry.Add(bait.Target.IsDead);
                geometry.Add(bait.Activation);
            }
        var stamp = geometry.ToHashCode();
        if (_routes.TryGetValue(slot, out var cached) && cached.Destination == target
            && cached.GeometryStamp == stamp
            && (now - cached.Calculated).TotalSeconds < 0.15 && actor.Position.InCircle(cached.Start, 0.25f))
            return cached;
        var hazards = new List<Replication2Route.Hazard>();
        var deadline = Deadline(slot, actor, target);
        if (_step == Step.Replay)
        {
            // Do not draw shortcuts through the boss. Starting inside its ring permits only an outward exit.
            var boss = Module.PrimaryActor.Position;
            var radius = Math.Max(5, Module.PrimaryActor.HitboxRadius) + 0.25f;
            hazards.Add(new(p => Replication1Positions.Distance(p, boss) - radius, -1, true, boss));
        }
        var aoes = Module.FindComponent<Replication2ReenactmentAOEs>();
        if (aoes != null)
            foreach (var aoe in aoes.PendingAOEs)
            {
                var field = aoe.Shape.Distance(aoe.Origin, aoe.Rotation);
                hazards.Add(new(p => field.Distance(p), (float)(aoe.Activation - now).TotalSeconds));
            }
        if (proteans != null)
            foreach (var bait in proteans.CurrentBaits)
                if (bait.Target != actor && !bait.Target.IsDead)
                {
                    var field = bait.Shape.Distance(bait.Source.Position, bait.Rotation);
                    hazards.Add(new(p => field.Distance(p), (float)(bait.Activation - now).TotalSeconds));
                }
        bool Inside(WPos p) => Module.Bounds.Contains(p - Module.Center)
            && (p - Module.Center).LengthSq() <= 19.6f * 19.6f;
        var points = Replication2Route.Find(actor.Position, target, Module.Center, Inside, hazards, deadline);
        return _routes[slot] = new(actor.Position, target, now, points, stamp);
    }

    // Visual filtering only. Mechanics, damage warnings, targeting and AI hints are unchanged.
    public bool Relevant(int slot, Actor actor, Func<WPos, float> distance)
    {
        if (!PersonalFocus || actor.IsDead)
            return true;
        var (destination, _) = Destination(slot, actor);
        if (destination is not { } target || distance(actor.Position) < 2 || distance(target) < 2)
            return true;
        var route = Navigating ? Route(slot, actor, target).Points : [actor.Position, target];
        if (route.Length == 0)
            return true; // when routing cannot be established, preserve the full danger picture
        for (var i = 1; i < route.Length; ++i)
        {
            var samples = Math.Max(1, (int)MathF.Ceiling(Replication1Positions.Distance(route[i - 1], route[i]) / 0.5f));
            for (var j = 0; j <= samples; ++j)
                if (distance(route[i - 1] + ((float)j / samples) * (route[i] - route[i - 1])) < 2)
                    return true;
        }
        return false;
    }
}
