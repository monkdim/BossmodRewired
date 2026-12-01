namespace BossMod.Shadowbringers.Ultimate.TEA;

sealed class P1ProteanWaveLiquid(BossModule module) : Components.SimpleAOEGroups(module, [(uint)AID.ProteanWaveLiquidVisBoss, (uint)AID.ProteanWaveLiquidVisHelper], new AOEShapeCone(40f, 15f.Degrees()));

// single protean ("shadow") that fires in the direction the boss is facing
sealed class P1ProteanWaveLiquidInvisFixed(BossModule module) : Components.GenericAOEs(module, (uint)AID.ProteanWaveLiquidInvisBoss)
{
    private readonly AOEShapeCone cone = new(40f, 15f.Degrees());

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        return new AOEInstance[1] { new(cone, Module.PrimaryActor.Position, Module.PrimaryActor.Rotation) };
    }
}

// proteans baited on 4 closest targets
sealed class P1ProteanWaveLiquidInvisBaited(BossModule module) : Components.GenericBaitAway(module, (uint)AID.ProteanWaveLiquidInvisHelper)
{
    private readonly AOEShapeCone cone = new(40f, 15f.Degrees());
    // The later combined Proteans have different lanes; never reuse the first-set destinations there.
    public bool FirstSet;
    private int _waves;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action.ID == (uint)AID.ProteanWaveLiquidInvisBoss)
            ++_waves;
    }

    private WPos? Destination(int slot, Actor actor)
    {
        if (!FirstSet || _waves >= 2 || actor.IsDead || !Service.Config.Get<TEAConfig>().P1NaurGuidance || P1Naur.RelativeSouth(Module) is not { } south)
            return null;
        var role = P1Naur.Role(Module, slot);
        var spot = P1Naur.ProteanSpot(Module.PrimaryActor.Position, south, role, _waves == 1);
        if (spot is not { } p || !P1Naur.ClearDestination(Module, slot, actor, p))
            return null;
        // Moving the bait also rotates its cone. Do not mark a destination that would aim it through a teammate.
        if (P1Naur.BaitsFirst(role) != (_waves == 1)
            && Raid.WithoutSlot(false, true, true).Any(other => other != actor && cone.Check(other.Position, Module.PrimaryActor.Position, (p - Module.PrimaryActor.Position).ToAngle())))
            return null;
        return p;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (!Service.Config.Get<TEAConfig>().P1NaurGuidance || actor.IsDead || _waves >= 2)
            return;
        var role = P1Naur.Role(Module, slot);
        if (role == PartyRolesConfig.Assignment.Unassigned)
        {
            hints.Add("Set unique party roles for NAUR personal guidance", false);
            return;
        }
        var shouldBait = P1Naur.BaitsFirst(role) != (_waves == 1);
        var baiting = CurrentBaits.Any(b => b.Target == actor);
        hints.Add(shouldBait ? "Protean: IN - be one of the four closest; aim away from others"
            : _waves == 0 ? "Protean: OUT - bait Sluice, then dodge its puddle"
            : FirstSet ? "Protean: OUT to max melee with your tank" : "Protean: OUT - prepare the tornado baits", shouldBait != baiting);
        if (FirstSet && Destination(slot, actor) == null)
            hints.Add("NAUR destination unavailable or obstructed - follow live danger zones", false);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (Destination(pcSlot, pc) is { } spot)
        {
            Arena.ZoneCircleOutline(spot, 1f, Colors.Safe);
            Arena.AddLine(pc.Position, spot, Colors.Safe);
        }
    }

    public override void Update()
    {
        CurrentBaits.Clear();
        if (_waves >= 2)
            return;
        foreach (var target in Raid.WithoutSlot(false, true, true).SortedByRange(Module.PrimaryActor.Position).Take(4))
            CurrentBaits.Add(new(Module.PrimaryActor, target, cone));
    }
}
