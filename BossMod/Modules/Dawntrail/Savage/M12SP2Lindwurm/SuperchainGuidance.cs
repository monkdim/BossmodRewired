namespace BossMod.Dawntrail.Savage.M12S2Lindwurm;

sealed class SuperchainGuidance(BossModule module) : BossComponent(module), IM12PersonalGuide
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
            if (mana.PlayerContacts.GetValueOrDefault(actor.InstanceID) > 0)
                return new(Module.Center, "YOUR CANDY IS DONE - move clear; do not touch a second object", "wait");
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

    public WPos? PersonalDestination(int slot, Actor actor) => GetPlan(slot, actor).Position;
    private void BetaHints(int slot, Actor actor, TextHints hints, Plan plan)
    {
        var now = plan.Stage switch
        {
            "pop" => "POP YOUR MARKED ORB",
            "wait" => plan.Instruction.StartsWith("YOUR CANDY") ? "CANDY DONE - AVOID A SECOND" : "WAIT AT CENTER - LEAVE ORBS ALONE",
            "missed" => "STOP CHASING — YOUR ORB WAS ABSORBED",
            "dodge" => "DODGE AT YOUR GREEN CIRCLE",
            "wait-stack" => "DODGES DONE — WAIT FOR STACK",
            "stack" => plan.Instruction.StartsWith("Beta") ? "JOIN YOUR MARKED STACK" : "TAKE YOUR SEPARATE SAFE SPOT",
            "uncertain" => "PATTERN UNCERTAIN — DODGE LIVE ATTACKS",
            _ => "WAIT FOR YOUR ASSIGNMENT"
        };
        var next = plan.Stage switch
        {
            "pop" => "Move clear once your orb pops",
            "wait" => "Move when your dodge circle appears",
            "dodge" => "Wait for the hit before moving to the next step",
            "stack" => "Hold until the stack resolves",
            _ => (string?)null
        };
        if (Module.FindComponent<ManaSphere>()?.PlayerContacts.GetValueOrDefault(actor.InstanceID) > 0)
            next = "Candy taken: do not touch another object. " + next;
        DateTime? impact = null;
        if (plan.Stage == "dodge" && Module.FindComponent<BloodWakeningReplay>() is { } replay)
            foreach (ref readonly var aoe in replay.ActiveAOEs(slot, actor))
                if (aoe.Activation != default && (impact == null || aoe.Activation < impact)) impact = aoe.Activation;
        M12Readability.Show(Module, slot, actor, hints, now, next, plan.Position, impact, hold: plan.Stage != "pop");
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var plan = GetPlan(slot, actor);
        if (M12Readability.Enabled)
        { if (!string.IsNullOrEmpty(plan.Instruction)) BetaHints(slot, actor, hints, plan); TankHints(actor, hints); return; }
        if (!string.IsNullOrEmpty(plan.Instruction))
            hints.Add(plan.Instruction, plan.Stage is "uncertain" or "missed" || plan.Position is { } p && !actor.Position.InCircle(p, 1f));
        TankHints(actor, hints);
    }

    private readonly Dictionary<ulong, DateTime> _shirkedAlpha = [];
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == 7537 && caster.Role == Role.Tank)
        { if (caster.FindStatus((uint)SID.MutationA) is { } status && WorldState.Actors.Find(spell.MainTargetID) is { Role: Role.Tank }) _shirkedAlpha[caster.InstanceID] = status.ExpireAt; }
    }
    private void TankHints(Actor actor, TextHints hints)
    {
        if (actor.IsDead || Module.FindComponent<ManaSphere>() is not { } mana) return;
        if (mana.PlayerContacts.GetValueOrDefault(actor.InstanceID) > 0)
            hints.Add("CANDY TAKEN - avoid every other moving object", false);
        if (actor.Role != Role.Tank) return;
        var alpha = actor.FindStatus((uint)SID.MutationA) != null;
        var beta = actor.FindStatus((uint)SID.MutationB) != null;
        var mutating = actor.FindStatus((uint)SID.MutatingCells) != null;
        var other = Raid.WithoutSlot().FirstOrDefault(p => p != actor && !p.IsDead && p.Role == Role.Tank);
        if (other == null) return;
        var otherSafe = other.FindStatus((uint)SID.MutationB) != null || other.FindStatus((uint)SID.MutatingCells) != null;
        var target = Module.PrimaryActor.TargetID;
        if ((beta || mutating) && target != actor.InstanceID && other.FindStatus((uint)SID.MutationA) != null)
            hints.SetGuidance("PROVOKE NOW - take the boss from the alpha tank", "Then return to your marked position; do not take a second candy", true, 100);
        else if (alpha && otherSafe && target == other.InstanceID && (!_shirkedAlpha.TryGetValue(actor.InstanceID, out var expiry) || expiry != actor.FindStatus((uint)SID.MutationA)!.Value.ExpireAt))
            hints.SetGuidance("SHIRK YOUR CO-TANK - stay off boss aggro", "Alpha: avoid damage and do not touch candy", true, 100);
        else if (alpha && target == actor.InstanceID)
            hints.SetGuidance("ALPHA: CO-TANK MUST PROVOKE", "Shirk after the boss switches to your co-tank", true, 100);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (M12Readability.Enabled)
        {
            var plan = GetPlan(pcSlot, pc);
            M12Readability.Draw(Module, pcSlot, pc, plan.Position, plan.Stage == "pop" ? "YOUR ORB" : plan.Stage == "stack" && plan.Instruction.StartsWith("Beta") ? "YOUR STACK" : "YOUR SPOT", plan.Stage != "pop");
            return;
        }
        if (GetPlan(pcSlot, pc).Position is { } point)
        {
            Arena.ZoneCircleOutline(point, 0.75f, Colors.Safe);
            Arena.AddLine(pc.Position, point, Colors.Safe);
        }
    }
}
