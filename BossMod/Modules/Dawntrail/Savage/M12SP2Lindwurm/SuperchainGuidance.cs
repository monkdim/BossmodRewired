namespace BossMod.Dawntrail.Savage.M12S2Lindwurm;

sealed class SuperchainGuidance(BossModule module) : BossComponent(module)
{
    public readonly record struct Plan(WPos? Position, string Instruction, string Stage);
    private bool Enabled => Service.Config.Get<M12S2LindwurmConfig>().SuperchainPersonalGuidance;
    private static readonly WDir[] StackDirections = [new(0, 1), new(0, -1), new(1, 0), new(-1, 0)];

    public Plan GetPlan(int slot, Actor actor)
    {
        if (!Enabled || actor.IsDead || slot is < 0 or >= 8 || Module.FindComponent<ManaSphere>() is not { } mana)
            return default;
        var initial = mana.InitialMutation(actor);
        if (initial == 0)
            return new(null, "Wait for your mutation debuff", "unknown");
        var replay = Module.FindComponent<BloodWakeningReplay>();
        var aoes = replay?.ActiveAOEs(slot, actor).ToArray() ?? [];
        if (!mana.PopReliable)
            return new(null, "Orb contact uncertain — follow the live attacks; no validated spot", "uncertain");

        // The final stack follows the CURRENT mutation, which swaps during this mechanic.
        // Check both groups together so an alternative for a late cone cannot put them on top of one another.
        if (Module.FindComponent<Netherworld>() is { StackPending: true } stack)
        {
            if (!mana.LayoutReady || replay is not { Started: true })
                return new(null, "Incomplete orb evidence — dodge live attacks and follow your current near/far debuff", "uncertain");
            var beta = actor.FindStatus((uint)SID.MutationB) != null;
            var alpha = actor.FindStatus((uint)SID.MutationA) != null;
            if (!alpha && !beta)
                return new(null, "Wait for your swapped mutation before the near/far stack", "unknown");
            foreach (var dir in StackDirections)
            {
                var betaSpot = Module.PrimaryActor.Position + dir * (stack.Far ? 7.5f : 1f);
                var alphaSpot = Module.PrimaryActor.Position - dir * (stack.Far ? 1f : 7.5f);
                if (Clear(betaSpot, aoes) && Clear(alphaSpot, aoes))
                    return new(beta ? betaSpot : alphaSpot, beta
                        ? $"Beta now: {(stack.Far ? "FAR" : "NEAR")} stack — join the green circle"
                        : $"Alpha now: avoid the {(stack.Far ? "FAR" : "NEAR")} stack — {(stack.Far ? "get under the boss" : "stay at max melee")}", "stack");
            }
            return new(null, "Late orb attacks overlap the stack positions — dodge first; no validated stack spot", "uncertain");
        }

        if (replay is not { Started: true } && !mana.SwapDone)
        {
            if (initial == (uint)SID.MutationA)
                return new(Module.Center, "Alpha: wait mid; stay away from the objects while betas pop them", "wait");
            var target = mana.PopTarget(actor);
            if (target == null)
                return new(null, "Beta: wait for the objects to identify your pop", "unknown");
            if (target.Popped)
                return new(Module.Center, "Your object is handled — move clear and wait mid for the dodge", "wait");
            if (target.Absorbed || target.Actor.IsDeadOrDestroyed)
                return new(null, "Your object was absorbed — do not chase it; wait for the dodge", "missed");
            var side = mana.PopSide == 0 ? "WEST" : "EAST";
            var lane = actor.Role == Role.Tank ? "NORTH" : "SOUTH";
            var shape = target.Shape switch { ManaSphere.Shape.BlueSphere => "blue orb", ManaSphere.Shape.GreenDonut => "green donut", ManaSphere.Shape.PurpleBowtie => "purple bowtie", _ => "orange bowtie" };
            return new(target.Actor.Position, $"Beta: pop the {lane} {shape} on the {side} side{(actor.Role == Role.Tank ? "" : " with the other non-tank betas")}, then move clear", "pop");
        }

        if (!mana.LayoutReady)
            return new(null, "Waiting for a complete orb pattern — no validated dodge spot", "unknown");
        if (replay is { Complete: true })
            return new(Module.Center, "Dodges done — wait for the near/far stack instruction", "wait-stack");
        if (replay is not { Started: true })
        {
            var order = mana.AllSpheres.Min(s => s.Order);
            aoes = mana.AllSpheres.Where(s => s.Order == order).SelectMany(s => BloodWakeningReplay.Shapes(s)).ToArray();
        }
        if (aoes.Length == 0)
            return new(null, "Waiting for the next orb attacks — no validated dodge spot", "unknown");
        var north = actor.Role == Role.Tank;
        // The intended pattern has N/S safe pockets inside one black hole's donut.
        // Search both holes against the actual pending shapes, including incorrect or delayed pops.
        for (var side = 0; side < 2; ++side)
        {
            var spot = ManaSphere.HolePos(side) + new WDir(0, north ? -3.5f : 3.5f);
            if (Clear(spot, aoes))
            {
                var crossed = replay is { NumCasts: > 0 };
                return new(spot, $"{(crossed ? "Next dodge" : "First dodge")}: {(side == 0 ? "WEST" : "EAST")} black hole, {(north ? "NORTH" : "SOUTH")} pocket — {(crossed ? "move to the green circle" : "hold until the attacks resolve")}", "dodge");
            }
        }
        return new(null, "Orb pops changed the pattern — no safe dodge pocket; follow the live attacks", "uncertain");
    }

    private bool Clear(WPos point, ReadOnlySpan<Components.GenericAOEs.AOEInstance> aoes)
    {
        if (!Arena.InBounds(point))
            return false;
        foreach (ref readonly var aoe in aoes)
            if (aoe.Risky && aoe.Shape.Distance(aoe.Origin, aoe.Rotation).Distance(point) < 0.35f)
                return false;
        return true;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var plan = GetPlan(slot, actor);
        if (!string.IsNullOrEmpty(plan.Instruction))
            hints.Add(plan.Instruction, plan.Stage is "uncertain" or "missed" || plan.Position is { } p && !actor.Position.InCircle(p, 1f));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (GetPlan(pcSlot, pc).Position is { } point)
        {
            Arena.ZoneCircleOutline(point, 0.75f, Colors.Safe);
            Arena.AddLine(pc.Position, point, Colors.Safe);
        }
    }
}
