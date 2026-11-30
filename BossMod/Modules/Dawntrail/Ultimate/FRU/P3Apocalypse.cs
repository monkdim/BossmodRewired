namespace BossMod.Dawntrail.Ultimate.FRU;

sealed class P3Apocalypse(BossModule module) : Components.GenericAOEs(module)
{
    public Angle? Starting;
    public Angle Rotation;
    private readonly List<AOEInstance> _aoes = [];

    private static readonly AOEShapeCircle _shape = new(9f);

    public void Show(float delay)
    {
        void addAOE(WPos pos, DateTime activation) => _aoes.Add(new(_shape, pos, default, activation));
        void addPair(WDir offset, DateTime activation)
        {
            addAOE(Arena.Center + offset, activation);
            addAOE(Arena.Center - offset, activation);
        }
        void addAt(int position, DateTime activation)
        {
            if (position >= 0 && Starting != null)
                addPair(14 * (Starting.Value + Rotation * position).ToDirection(), activation);
            else if (position == -1)
                addPair(default, activation);
        }

        var activation = WorldState.FutureTime(delay);
        for (var i = -1; i < 5; ++i)
        {
            addAt(i + 1, activation);
            addAt(i, activation);
            addAt(i - 1, activation);
            activation = activation.AddSeconds(2d);
        }
    }

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var count = _aoes.Count;
        if (count == 0)
            return [];
        var max = count > 6 ? 6 : count;
        return CollectionsMarshal.AsSpan(_aoes)[..max];
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { } // we have dedicated components for this...

    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID == (uint)OID.ApocalypseLight)
        {
            if (actor.Position.AlmostEqual(Arena.Center, 1f))
            {
                if (Starting == null)
                    Starting = actor.Rotation;
            }
            else
            {
                var rot = 0.5f * (actor.Rotation - Angle.FromDirection(actor.Position - Arena.Center)).Normalized();
                if (Rotation == default)
                    Rotation = rot;
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.ApocalypseAOE)
        {
            ++NumCasts;
            var index = _aoes.FindIndex(aoe => aoe.Origin.AlmostEqual(caster.Position, 1));
            if (index >= 0)
                _aoes.RemoveAt(index);
        }
    }
}


sealed class P3ApocalypseSpiritTaker(BossModule module) : SpiritTaker(module)
{
    private readonly P3ApocalypseDarkWater? _water = module.FindComponent<P3ApocalypseDarkWater>();
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (Service.Config.Get<FRUConfig>().NaurP3P5 && Spreads.Count > 0)
            hints.Add("Spread in your water-group box for Spirit Taker; then move to STATIC Apocalypse spreads", false);
    }
    public override void DrawArenaForeground(int slot, Actor actor)
    {
        base.DrawArenaForeground(slot, actor);
        if (!Service.Config.Get<FRUConfig>().NaurP3P5 || actor.IsDead || Spreads.Count == 0 || _water == null)
            return;
        var state = _water.States[slot];
        if (state.AssignedGroup > 0)
        {
            var x = (state.AssignedPosition < 2 ? 5f : 11f) * (state.AssignedGroup == 1 ? -1 : 1);
            Arena.ZoneCircleOutline(Arena.Center + new WDir(x, (state.AssignedPosition & 1) == 0 ? -3f : 3f), 0.7f, Colors.Safe);
        }
    }
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        hints.AddForbiddenZone(new SDCircle(Arena.Center, 6), DateTime.MaxValue); // don't dodge into center...
    }
}

sealed class P3ApocalypseDarkEruption(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.DarkEruption, (uint)AID.DarkEruption, 6, 5.1f)
{
    private readonly FRUConfig _config = Service.Config.Get<FRUConfig>();
    private readonly P3Apocalypse? _apoc = module.FindComponent<P3Apocalypse>();
    private readonly P3ApocalypseDarkWater? _water = module.FindComponent<P3ApocalypseDarkWater>();

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var safeSpot = SafeOffset(slot, out _);
        if (safeSpot != default)
        {
            hints.PathfindMapBounds = FRU.PathfindHugBorderBounds;
            hints.AddForbiddenZone(new SDPrecisePosition(Arena.Center + safeSpot, new(0, 1), Arena.Bounds.MapResolution, actor.Position, 0.1f), Spreads.Count != 0 ? Spreads.Ref(0).Activation : DateTime.MaxValue);
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (_config.NaurP3P5 && Spreads.Count > 0)
            hints.Add("Dark Eruption: take your STATIC spread spot, regardless of water swaps", false);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (pc.IsDead)
            return;

        // draw safespots
        var safeSpot = SafeOffset(pcSlot, out var refSafeSpot);
        if (safeSpot != default)
        {
            Arena.ZoneCircleOutline(Arena.Center + safeSpot, 1f, Colors.Safe);
            if (refSafeSpot != safeSpot)
                Arena.ZoneCircleOutline(Arena.Center + refSafeSpot, 1f);
        }
        else if (refSafeSpot != default)
        {
            // we don't have assignments, at least draw two reference ones
            Arena.ZoneCircleOutline(Arena.Center + refSafeSpot, 1f);
            Arena.ZoneCircleOutline(Arena.Center - refSafeSpot, 1f);
        }
    }

    private WDir SafeOffset(int slot, out WDir reference)
    {
        reference = default;
        if (_apoc?.Starting == null || _water == null)
            return default;

        var midDir = (_apoc.Starting.Value - _apoc.Rotation).Normalized();
        reference = 10 * midDir.ToDirection();

        ref var state = ref _water.States[slot];
        var (group, pos) = _config.P3ApocalypseStaticSpreads ? (state.InitialGroup, state.InitialPosition) : (state.AssignedGroup, state.AssignedPosition);
        if (group == 0)
            return default; // no assignments - oh well, at least we know reference directions

        // G1 takes dir CCW from N, G2 takes 0/45/90/135
        var midIsForG2 = midDir.Deg is >= -20 and < 160;
        if (midIsForG2 != (group == 2))
        {
            midDir += 180f.Degrees();
            reference = -reference;
        }

        if ((pos & 2) == 0)
        {
            // melee spot; note that non-reference melee goes in right after second apoc (max range is 14-9)
            var altPos = _apoc.Rotation.Rad < 0f ? 1 : 0;
            return pos == altPos ? (_apoc.NumCasts > 4 ? 4.5f : 10f) * (midDir - _apoc.Rotation).ToDirection() : reference;
        }
        else
        {
            // ranged spot
            var offset = (pos == 2 ? -15f : +15f).Degrees();
            return 19f * (midDir + offset).ToDirection();
        }
    }
}

sealed class P3DarkestDanceBait(BossModule module) : Components.GenericBaitAway(module, (uint)AID.DarkestDanceBait, centerAtTarget: true)
{
    private Actor? _source;
    private DateTime _activation;

    private static readonly AOEShapeCircle _shape = new(8);

    public override void Update()
    {
        CurrentBaits.Clear();
        if (_source != null && Raid.WithoutSlot(false, true, true).Farthest(_source.Position) is var target && target != null)
        {
            CurrentBaits.Add(new(_source, target, _shape, _activation));
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { } // we have dedicated components for this...

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.DarkestDance)
        {
            ForbiddenPlayers = Raid.WithSlot(true, true, true).WhereActor(p => p.Role != Role.Tank).Mask();
            _source = caster;
            _activation = Module.CastFinishAt(spell, 0.4d);
        }
    }
}

sealed class P3DarkestDanceKnockback(BossModule module) : Components.GenericKnockback(module, (uint)AID.DarkestDanceKnockback)
{
    public Actor? Caster;
    public DateTime Activation;

    public override ReadOnlySpan<Knockback> ActiveKnockbacks(int slot, Actor actor)
    {
        if (Caster != null)
            return new Knockback[1] { new(Caster.Position, 21f, Activation, ignoreImmunes: true) };
        return [];
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.DarkestDanceBait:
                Caster = caster;
                Activation = WorldState.FutureTime(2.8d);
                break;
            case (uint)AID.DarkestDanceKnockback:
                ++NumCasts;
                break;
        }
    }
}

// Positions for the first water; manual NAUR guidance uses support-west / DPS-east with swaps.
sealed class P3ApocalypseAIWater1(BossModule module) : BossComponent(module)
{
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_config.NaurP3P5 && _water?.States[slot].AssignedGroup is > 0)
            hints.Add($"First water: stack {(_water.States[slot].AssignedGroup == 1 ? "WEST" : "EAST")} with your swapped group", false);
    }
    public override void DrawArenaForeground(int slot, Actor actor)
    {
        if (_config.NaurP3P5 && !actor.IsDead && _water?.States[slot].AssignedGroup is > 0)
            Arena.ZoneCircleOutline(Arena.Center + new WDir(_water.States[slot].AssignedGroup == 1 ? -6f : 6f, 0), 0.7f, Colors.Safe);
    }
    private readonly FRUConfig _config = Service.Config.Get<FRUConfig>();
    private readonly P3ApocalypseDarkWater? _water = module.FindComponent<P3ApocalypseDarkWater>();

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_water == null)
            return;
        ref var state = ref _water.States[slot];
        if (state.AssignedGroup == 0)
            return; // no assignment (yet?)

        var (dir, range) = state.AssignedPosition switch
        {
            0 => (-15f.Degrees(), 5f),
            1 => (15f.Degrees(), 5f),
            2 => (-10f.Degrees(), 8f),
            3 => (10f.Degrees(), 8f),
            _ => (default, default)
        };
        dir += _config.P3ApocalypseDarkWater1ReferenceDirection.Degrees();
        if (state.AssignedGroup == 2)
            dir += 180f.Degrees();
        hints.AddForbiddenZone(new SDInvertedCircle(Arena.Center + range * dir.ToDirection(), 1f), _water.Stacks.Count > 0 ? _water.Stacks.Ref(0).Activation : DateTime.MaxValue);
    }
}

// position for second dark water & darkest dance - for simplicity, we position in the direction tank would take darkest dance
/*
sealed class P3ApocalypseAIWater2(BossModule module) : BossComponent(module)
{
    private readonly FRUConfig _config = Service.Config.Get<FRUConfig>();
    private readonly P3Apocalypse? _apoc = module.FindComponent<P3Apocalypse>();
    private readonly P3ApocalypseDarkWater? _water = module.FindComponent<P3ApocalypseDarkWater>();

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_apoc?.Starting == null || _water == null)
            return;

        // add imminent apoc aoes
        foreach (var aoe in _apoc.ActiveAOEs(slot, actor))
            hints.AddForbiddenZone(aoe.Shape.Distance(aoe.Origin, aoe.Rotation), aoe.Activation);

        ref var state = ref _water.States[slot];
        if (state.AssignedGroup == 0)
            return; // no assignments - oh well

        var midDir = (_apoc.Starting.Value - _apoc.Rotation).Normalized();

        // G1 takes dir CCW from N, G2 takes 0/45/90/135
        var midIsForG2 = midDir.Deg is >= -20 and < 160;
        if (midIsForG2 != (state.AssignedGroup == 2))
            midDir += 180.Degrees();

        var distance = 4.5f;
        if (_apoc.NumCasts >= 28 && assignment == (_config.P3DarkestDanceOTBait ? PartyRolesConfig.Assignment.OT : PartyRolesConfig.Assignment.MT))
        {
            // bait darkest dance (but make sure to share water first!)
            distance = _water.Stacks.Count == 0 ? 19 : 8;
        }

        var destOff = distance * (midDir - _apoc.Rotation).ToDirection();
        hints.AddForbiddenZone(new SDInvertedCircle(Arena.Center + destOff, 1f), DateTime.MaxValue);
    }
}
*/
sealed class P3ApocalypseAIWater2(BossModule module) : BossComponent(module)
{
    private readonly FRUConfig _config = Service.Config.Get<FRUConfig>();
    private readonly P3Apocalypse? _apoc = module.FindComponent<P3Apocalypse>();
    private readonly P3ApocalypseDarkWater? _water = module.FindComponent<P3ApocalypseDarkWater>();

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_apoc?.Starting == null || _water == null)
            return;

        // add imminent apoc aoes
        foreach (var aoe in _apoc.ActiveAOEs(slot, actor))
            hints.AddForbiddenZone(aoe.Shape.Distance(aoe.Origin, aoe.Rotation), aoe.Activation);

        ref var state = ref _water.States[slot];
        if (state.AssignedGroup == 0)
            return; // no assignments - oh well

        var midDir = (_apoc.Starting.Value - _apoc.Rotation).Normalized();

        // G1 takes dir CCW from N, G2 takes 0/45/90/135
        var midIsForG2 = midDir.Deg is >= -20 and < 160;
        if (midIsForG2 != (state.AssignedGroup == 2))
            midDir += 180.Degrees();

        var distance = 4.5f;
        if (_apoc.NumCasts >= 28 && assignment == (_config.P3DarkestDanceOTBait ? PartyRolesConfig.Assignment.OT : PartyRolesConfig.Assignment.MT))
        {
            // bait darkest dance (but make sure to share water first!)
            distance = _water.Stacks.Count == 0 ? 19 : 8;
        }

        var destOff = distance * (midDir - _apoc.Rotation).ToDirection();
        hints.AddForbiddenZone(new SDInvertedCircle(Arena.Center + destOff, 1f), DateTime.MaxValue);
    }

    private WPos? PersonalSpot(int slot, Actor actor)
    {
        if (!_config.NaurP3P5 || actor.IsDead || _apoc?.Starting == null || _apoc.Rotation == default || _water == null || _water.States[slot].AssignedGroup == 0)
            return null;
        var mid = (_apoc.Starting.Value - _apoc.Rotation).Normalized();
        if ((mid.Deg is >= -20 and < 160) != (_water.States[slot].AssignedGroup == 2))
            mid += 180f.Degrees();
        var baiter = FRUNaurLate.Role(Module, slot) == (_config.NaurDarkestDanceOT ? 1 : 0);
        var distance = baiter && _apoc.NumCasts >= 28 && _water.Stacks.Count == 0 ? 19f : 4.5f;
        var spot = Arena.Center + distance * (mid - _apoc.Rotation).ToDirection();
        foreach (var aoe in _apoc.ActiveAOEs(slot, actor))
            if (aoe.Check(spot))
                return null;
        return spot;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_config.NaurP3P5 && _water != null)
            hints.Add(_water.Stacks.Count > 0 ? "Stack for SECOND water — use your swapped group; wait for explosions to clear"
                : FRUNaurLate.Role(Module, slot) == (_config.NaurDarkestDanceOT ? 1 : 0) ? "Water done: go OUT to bait Darkest Dance" : "Water done: stay IN; let the assigned tank bait", false);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_config.NaurP3P5)
        {
            if (PersonalSpot(pcSlot, pc) is { } spot)
                Arena.ZoneCircleOutline(spot, 0.7f, Colors.Safe);
            return;
        }
        if (pc.Role != Role.Tank || _apoc?.Starting == null || _water == null || _apoc.NumCasts < 16)
            return;

        var midDir = (_apoc.Starting.Value - _apoc.Rotation).Normalized();
        var destOff = (_water.Stacks.Count == 0 ? 19f : 8f) * (midDir - _apoc.Rotation).ToDirection();

        Arena.ZoneCircleOutline(Arena.Center + destOff, 1f, Colors.Safe);
        Arena.ZoneCircleOutline(Arena.Center - destOff, 1f, Colors.Safe);
    }
}
// position for darkest dance knockback & third dark water
sealed class P3ApocalypseAIWater3(BossModule module) : BossComponent(module)
{
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Service.Config.Get<FRUConfig>().NaurP3P5 && _water?.States[slot].AssignedGroup is > 0)
            hints.Add(_knockback?.NumCasts == 0 ? "Take knockback toward arena CENTER, angled into your swapped group" : "THIRD water: regroup with your marked stack target", false);
    }
    public override void DrawArenaForeground(int slot, Actor actor)
    {
        if (!Service.Config.Get<FRUConfig>().NaurP3P5 || actor.IsDead || _water == null || _knockback?.Caster == null || _water.States[slot].AssignedGroup == 0)
            return;
        var origin = _knockback.Caster.Position;
        var toCenter = Arena.Center - origin;
        if (toCenter.LengthSq() < 1)
            return;
        var dir = (Angle.FromDirection(toCenter) + (_water.States[slot].AssignedGroup == 1 ? -20f : 20f).Degrees()).ToDirection();
        if (_knockback.NumCasts == 0)
        {
            var spot = origin + 2f * dir;
            var landing = spot + 21f * dir;
            if (landing.InCircle(Arena.Center, 19.5f))
            {
                Arena.ZoneCircleOutline(spot, 0.7f, Colors.Safe);
                Arena.AddLine(spot, landing, Colors.Safe);
            }
        }
        else
        {
            var target = _water.Stacks.FirstOrDefault(s => !s.ForbiddenPlayers[slot]).Target;
            if (target != null && !target.IsDead)
                Arena.ZoneCircleOutline(target.Position, 0.7f, Colors.Safe);
        }
    }
    private readonly P3ApocalypseDarkWater? _water = module.FindComponent<P3ApocalypseDarkWater>();
    private readonly P3DarkestDanceKnockback? _knockback = module.FindComponent<P3DarkestDanceKnockback>();

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_water == null || _knockback?.Caster == null)
            return;

        var toCenter = Arena.Center - _knockback.Caster.Position;
        if (toCenter.LengthSq() < 1f)
            return; // did not jump yet, wait...

        var angle = 20f.Degrees(); //(_knockback.NumCasts == 0 ? 30 : 45).Degrees();
        var dir = Angle.FromDirection(toCenter) + _water.States[slot].AssignedGroup switch
        {
            1 => -angle,
            2 => angle,
            _ => default
        };

        if (_knockback.NumCasts == 0)
        {
            // preposition for knockback
            hints.AddForbiddenZone(new SDPrecisePosition(_knockback.Caster.Position + 2f * dir.ToDirection(), new(0, 1), Arena.Bounds.MapResolution, actor.Position, 0.1f), _knockback.Activation);
        }
        else if (_water.Stacks.Count > 0)
        {
            // stack at maxmelee
            hints.AddForbiddenZone(new SDInvertedCircle(_knockback.Caster.Position + 10f * dir.ToDirection(), 1f), _water.Stacks.Ref(0).Activation);
        }
    }
}
