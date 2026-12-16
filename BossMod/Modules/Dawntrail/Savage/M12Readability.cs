namespace BossMod;

// Presentation only: switching the beta never resets encounter state or changes assignments.
public interface IM12PersonalGuide
{
    WPos? PersonalDestination(int slot, Actor actor);
    int PersonalPriority => 20;
    bool PersonalDestinationBlocked(int slot, Actor actor) => false;
}

public static class M12Readability
{
    public static bool Enabled => BossModule.WindowConfig.M12SBetaGuidance;
    public static uint DestinationColor(bool arrived) => Enabled || !arrived ? Colors.Safe : Colors.Danger;

    public static WPos? Destination(BossModule module, int slot, Actor actor)
    {
        if (actor.IsDead || slot is < 0 or >= 8) return null;
        WPos? result = null;
        var priority = int.MinValue;
        foreach (var component in module.Components)
            if (component is IM12PersonalGuide guide && guide.PersonalPriority > priority && guide.PersonalDestination(slot, actor) is { } point)
            { result = point; priority = guide.PersonalPriority; }
        return result;
    }

    public static bool Relevant(BossModule module, int slot, Actor actor, AOEShape shape, WPos origin, Angle rotation, ulong targetID)
    {
        if (!Enabled || targetID == actor.InstanceID || Destination(module, slot, actor) is not { } destination) return true;
        var distance = shape.Distance(origin, rotation);
        // Retain hazards around the player, destination and the entire intervening corridor.
        // This filters drawings only, never hints, mechanics or movement calculations.
        var steps = Math.Max(1, (int)MathF.Ceiling((destination - actor.Position).Length()));
        for (var i = 0; i <= steps; ++i)
            if (distance.Distance(WPos.Lerp(actor.Position, destination, (float)i / steps)) < 6f) return true;
        return false;
    }

    public static bool Clear(BossModule module, int slot, Actor actor, WPos point)
    {
        if (!module.Arena.InBounds(point)) return false;
        foreach (var c in module.Components)
        {
            if (c is Components.GenericAOEs aoes)
                foreach (ref readonly var aoe in aoes.ActiveAOEs(slot, actor))
                    if (aoe.Risky && aoe.Shape.Distance(aoe.Origin, aoe.Rotation).Distance(point) < 0.4f) return false;
            if (c is Components.UniformStackSpread ss)
                foreach (var spread in ss.Spreads)
                    if (spread.Target != actor && !spread.Target.IsDead && point.InCircle(spread.Target.Position, spread.Radius + 0.4f)) return false;
            if (c is Components.GenericBaitAway baits)
                foreach (var bait in baits.CurrentBaits)
                    if (bait.Target != actor && bait.Source != actor && !bait.Source.IsDead && !bait.Target.IsDead
                        && bait.Shape.Distance((baits.CenterAtTarget ? bait.Target.Position : bait.Source.Position) + bait.Offset, bait.Rotation).Distance(point) < 0.4f) return false;
        }
        return true;
    }

    public static bool DirectRouteClear(BossModule module, int slot, Actor actor, WPos point)
    {
        var steps = Math.Max(1, (int)MathF.Ceiling((point - actor.Position).Length() / 0.2f));
        for (var i = 0; i <= steps; ++i)
            if (!Clear(module, slot, actor, WPos.Lerp(actor.Position, point, (float)i / steps))) return false;
        return true;
    }

    public static bool AssignedSpotBlocked(BossModule module, int slot, Actor actor, WPos point)
        => !Clear(module, slot, actor, point) || module.Components.OfType<IM12PersonalGuide>()
            .Where(g => g.PersonalDestination(slot, actor) == point).OrderByDescending(g => g.PersonalPriority)
            .FirstOrDefault()?.PersonalDestinationBlocked(slot, actor) == true;

    public static void Draw(BossModule module, int slot, Actor actor, WPos? destination, string label = "YOUR SPOT", bool hold = true, bool prominent = false, bool blocked = false)
    {
        if (actor.IsDead || destination is not { } point) return;
        var clear = !blocked && Clear(module, slot, actor, point);
        var color = clear ? Colors.Safe : Colors.Danger;
        module.Arena.ZoneCircleOutline(point, 0.8f, color, prominent ? 3f : 1f);
        var arrived = actor.Position.InCircle(point, 1f);
        module.Arena.TextWorld(point + new WDir(0, -1.5f), !clear ? "YOUR SPOT - BLOCKED" : arrived && hold ? "HOLD" : label, color);
        if (prominent && !arrived)
        {
            var distance = (point - actor.Position).Length();
            var tag = clear ? label : "BLOCKED";
            module.Arena.DestinationPointer(point, $"{tag} {distance:f0}y", color);
            if (distance > 8 && !Service.Config.Get<StaticSyncConfig>().GroupView)
                module.Arena.WorldWaymark(point, tag, color);
        }
        if (clear && !arrived && DirectRouteClear(module, slot, actor, point))
            module.Arena.AddLine(actor.Position, point, Colors.Safe, 2f);
    }

    public static void Show(BossModule module, int slot, Actor actor, BossComponent.TextHints hints, string now, string? next = null,
        WPos? destination = null, DateTime? resolves = null, int priority = 20, bool hold = true)
    {
        if (actor.IsDead) return;
        var risk = false;
        if (destination is { } point)
        {
            if (!Clear(module, slot, actor, point))
            { next = now; now = "YOUR SPOT IS BLOCKED - AVOID THE DANGER"; risk = true; priority = Math.Max(priority, 90); }
            else if (hold && actor.Position.InCircle(point, 1f)) now = "HOLD — " + now;
            else risk = !actor.Position.InCircle(point, 1f);
        }
        if (resolves is { } at && at != default)
        {
            var seconds = (at - module.WorldState.CurrentTime).TotalSeconds;
            now += seconds > 0 ? $" · {seconds:f1}s" : " · WAIT FOR RESOLUTION";
        }
        hints.SetGuidance(now, next, risk, priority);
    }
}
