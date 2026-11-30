namespace BossMod.Dawntrail.Ultimate.FRU;

sealed class P4DarklitDragonsongBrightHunger(BossModule module) : Components.GenericTowers(module, (uint)AID.BrightHunger)
{
    private readonly P4DarklitDragonsong? _darklit = module.FindComponent<P4DarklitDragonsong>();
    private int _numTethers;
    private readonly HashSet<ulong> _tetherSources = [];

    private const float TowerOffset = 8f;

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_darklit == null || Towers.Count == 0 || _darklit.AssignS.None() || !_darklit.TowerSoakers[slot])
            return; // we only provide hints for soakers

        // stay on the far side of assigned tower, on the correct E/W side
        var towerPos = Arena.Center + new WDir(0, _darklit.AssignS[slot] ? +TowerOffset : -TowerOffset);
        hints.AddForbiddenZone(new SDInvertedCircle(towerPos, 3f), Towers[0].Activation);
        hints.AddForbiddenZone(new SDCircle(Arena.Center, TowerOffset), Towers[0].Activation);
        hints.AddForbiddenZone(new SDHalfPlane(Arena.Center, new(_darklit.AssignE[slot] ? +1 : -1, default)), Towers[0].Activation);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (Service.Config.Get<FRUConfig>().NaurP3P5 && _darklit?.AssignmentsReady == true && _darklit.TowerSoakers[slot] && Towers.Count > 0)
            hints.Add($"Soak {(_darklit.AssignS[slot] ? "SOUTH" : "NORTH")} tower, {(_darklit.AssignE[slot] ? "east" : "west")} outer edge", false);
    }

    public override void DrawArenaForeground(int slot, Actor actor)
    {
        base.DrawArenaForeground(slot, actor);
        if (Service.Config.Get<FRUConfig>().NaurP3P5 && !actor.IsDead && _darklit?.AssignmentsReady == true && _darklit.TowerSoakers[slot] && Towers.Count > 0)
            Arena.ZoneCircleOutline(Arena.Center + new WDir(_darklit.AssignE[slot] ? 1.5f : -1.5f, _darklit.AssignS[slot] ? 10f : -10f), 0.7f, Colors.Safe);
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.LightRampantChains && _tetherSources.Add(source.InstanceID) && ++_numTethers == 4 && _darklit != null)
        {
            var allowedN = _darklit.TowerSoakers & ~_darklit.AssignS;
            var allowedS = _darklit.TowerSoakers & _darklit.AssignS;
            if (_darklit.AssignS.None())
                allowedN = allowedS = _darklit.TowerSoakers; // no assignments, just mark both towers as good

            var towerOffset = new WDir(default, TowerOffset);
            var act = WorldState.FutureTime(10.4d);
            Towers.Add(new(Arena.Center - towerOffset, 4f, 2, 2, new BitMask(0xFF) ^ allowedN, act));
            Towers.Add(new(Arena.Center + towerOffset, 4f, 2, 2, new BitMask(0xFF) ^ allowedS, act));
        }
    }
}

sealed class P4DarklitDragonsongPathOfLight(BossModule module) : Components.GenericBaitAway(module, (uint)AID.PathOfLightAOE)
{
    private readonly P4DarklitDragonsong? _darklit = module.FindComponent<P4DarklitDragonsong>();
    private Actor? _source;
    private DateTime _activation;

    private static readonly AOEShapeCone _shape = new(60f, 30f.Degrees());

    public override void Update()
    {
        CurrentBaits.Clear();
        if (_source != null && ForbiddenPlayers.Any())
            foreach (var p in Raid.WithoutSlot(false, true, true).SortedByRange(_source.Position).Take(4))
                CurrentBaits.Add(new(_source, p, _shape, _activation));
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Service.Config.Get<FRUConfig>().NaurP3P5 && _darklit?.AssignmentsReady == true && !_darklit.TowerSoakers[slot])
            hints.Add($"Bait cone CLOSE: {(_darklit.AssignS[slot] ? "S" : "N")}{(_darklit.AssignE[slot] ? "E" : "W")}", false);
        if (CurrentBaits.Count == 0)
            return;

        var baitIndex = CurrentBaits.FindIndex(b => b.Target == actor);
        if (ForbiddenPlayers[slot])
        {
            if (baitIndex >= 0)
                hints.Add("Stay farther away!");
        }
        else
        {
            if (baitIndex < 0)
                hints.Add("Stay closer to bait!");
            else if (PlayersClippedBy(ref CurrentBaits.Ref(baitIndex)).Count != 0)
                hints.Add("Bait cone away from raid!");
        }

        if (ActiveBaitsNotOn(actor).Any(b => IsClippedBy(actor, ref b)))
            hints.Add("GTFO from baited cone!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_darklit == null || _source == null || _darklit.AssignS.None() || ForbiddenPlayers[slot])
            return; // we only provide hints for baiters

        // do not clip either tower (it's visible at half-angle = asin(4/8) = 30) or each other
        var dir = (_darklit.AssignE[slot] ? +1 : -1) * (_darklit.AssignS[slot] ? 60f : 120f).Degrees();
        hints.AddForbiddenZone(new SDPrecisePosition(Arena.Center + 4f * dir.ToDirection(), new(default, 1f), Arena.Bounds.MapResolution, actor.Position, 0.1f), _activation);
    }

    public override void DrawArenaForeground(int slot, Actor actor)
    {
        base.DrawArenaForeground(slot, actor);
        if (Service.Config.Get<FRUConfig>().NaurP3P5 && !actor.IsDead && NumCasts == 0 && _source != null && _darklit?.AssignmentsReady == true && !_darklit.TowerSoakers[slot])
        {
            var dir = (_darklit.AssignE[slot] ? 1 : -1) * (_darklit.AssignS[slot] ? 60f : 120f).Degrees();
            Arena.ZoneCircleOutline(Arena.Center + 4f * dir.ToDirection(), 0.7f, Colors.Safe);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.DarklitDragonsongUsurper)
        {
            _source = caster;
            _activation = Module.CastFinishAt(spell, 12f);
        }
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.LightRampantChains)
            ForbiddenPlayers[Raid.FindSlot(source.InstanceID)] = true;
    }
}

sealed class P4DarklitDragonsongSpiritTaker(BossModule module) : SpiritTaker(module)
{
    private readonly P4DarklitDragonsong? _darklit = module.FindComponent<P4DarklitDragonsong>();

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (Service.Config.Get<FRUConfig>().NaurP3P5 && Spreads.Count > 0)
            hints.Add("Spread for Spirit Taker — keep clear of the north crystal", false);
    }

    public override void DrawArenaForeground(int slot, Actor actor)
    {
        base.DrawArenaForeground(slot, actor);
        if (Service.Config.Get<FRUConfig>().NaurP3P5 && !actor.IsDead && Spreads.Count > 0 && _darklit?.AssignmentsReady == true)
        {
            var off = FRUNaurLate.DarklitSpread(_darklit.TowerSoakers[slot], _darklit.AssignE[slot], _darklit.AssignS[slot], actor.Role is Role.Tank or Role.Healer);
            Arena.ZoneCircleOutline(Arena.Center + off, 0.7f, Colors.Safe);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        //if (_darklit != null && _darklit.AssignS.Any() && Spreads.Count > 0 && Spreads[0].Activation > WorldState.FutureTime(1))
        //{
        //    // preposition
        //    hints.AddForbiddenZone(new SDInvertedCircle(Arena.Center + PrepositionOffset(_darklit, slot, actor), 1)), Spreads[0].Activation);
        //}
        //else
        {
            // just adjust and dodge...
            base.AddAIHints(slot, actor, assignment, hints);
        }
    }

    // TODO: this is very arbitrary...
    //private WDir PrepositionOffset(P4DarklitDragonsong darklit, int slot, Actor actor)
    //{
    //    if (darklit.TowerSoakers[slot])
    //    {
    //        // tower soakers go to fixed spots, skewed not to hit the fragment
    //        var dir = (darklit.AssignE[slot] ? 1 : -1) * (darklit.AssignS[slot] ? 25 : 135).Degrees();
    //        return 9 * dir.ToDirection();
    //    }
    //    else
    //    {
    //        // baiting healer goes far west, tank goes near west, northern dd goes center, southern dd goes near east
    //        var off = actor.Role switch
    //        {
    //            Role.Healer => -12,
    //            Role.Tank => -6,
    //            _ => darklit.AssignS[slot] ? 6 : 0
    //        };
    //        return new(off, 0);
    //    }
    //}
}

sealed class P4DarklitDragonsongDarkWater(BossModule module) : Components.UniformStackSpread(module, 6f, default, 4, includeDeadTargets: true)
{
    private readonly P4DarklitDragonsong? _assignments = module.FindComponent<P4DarklitDragonsong>();
    private bool _resolveImminent;

    public void Show()
    {
        _resolveImminent = true;
        if (_assignments != null && _assignments.AssignS.Any())
        {
            foreach (ref var s in Stacks.AsSpan())
            {
                var isSouth = _assignments.AssignS[Raid.FindSlot(s.Target.InstanceID)];
                s.ForbiddenPlayers = _assignments.AssignS ^ new BitMask(isSouth ? 0xFF : 0u);
            }
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_resolveImminent)
        {
            base.AddHints(slot, actor, hints);
            if (Service.Config.Get<FRUConfig>().NaurP3P5 && _assignments?.AssignmentsReady == true)
                hints.Add($"Stack {(_assignments.AssignS[slot] ? "SOUTH" : "NORTH")} on the safe wing side; wait for water before moving", false);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!_resolveImminent || _assignments == null || _assignments.AssignS.None())
            return;

        var stacks = CollectionsMarshal.AsSpan(Stacks);
        var len = stacks.Length;
        for (var i = 0; i < len; ++i)
        {
            ref var s = ref stacks[i];
            if (!s.ForbiddenPlayers[slot])
            {
                if (s.Target == actor || s.Activation > WorldState.FutureTime(1.5d))
                {
                    // preposition
                    var off = 9 * (_assignments.AssignS[slot] ? 20f : 130f).Degrees().ToDirection();
                    var center = Arena.Center;
                    hints.AddForbiddenZone(new SDInvertedUnion([new SDCircle(center + off, 1f), new SDCircle(center + new WDir(-off.X, off.Z), 1f)]), s.Activation);
                }
                else
                {
                    // otherwise just stack tightly with our target, and avoid other
                    for (var j = 0; j < len; ++j)
                    {
                        ref var st = ref stacks[j];
                        hints.AddForbiddenZone(st.ForbiddenPlayers[slot] ? new SDCircle(st.Target.Position, st.Radius) : new SDInvertedCircle(st.Target.Position, 2f), st.Activation);
                    }
                }
            }
        }
    }

    public override void DrawArenaForeground(int slot, Actor actor)
    {
        base.DrawArenaForeground(slot, actor);
        if (!Service.Config.Get<FRUConfig>().NaurP3P5 || actor.IsDead || !_resolveImminent || _assignments?.AssignmentsReady != true || Stacks.Count == 0)
            return;
        var wings = Module.FindComponent<P4HallowedWings>();
        if (wings == null)
            return;
        var off = 9f * (_assignments.AssignS[slot] ? 20f : 130f).Degrees().ToDirection();
        foreach (var candidate in new[] { Arena.Center + off, Arena.Center + new WDir(-off.X, off.Z) })
        {
            var clear = true;
            var known = false;
            foreach (var aoe in wings.ActiveAOEs(slot, actor))
            {
                known = true;
                clear &= !aoe.Check(candidate);
            }
            if (known && clear)
            {
                Arena.ZoneCircleOutline(candidate, 0.7f, Colors.Safe);
                break;
            }
        }
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        if (status.ID == (uint)SID.SpellInWaitingDarkWater)
            AddStack(actor, status.ExpireAt);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.DarkWater)
            Stacks.Clear();
    }
}

sealed class P4SomberDance(BossModule module) : Components.GenericBaitAway(module, centerAtTarget: true)
{
    private readonly FRUConfig _config = Service.Config.Get<FRUConfig>();
    private Actor? _source;
    private DateTime _activation;

    private static readonly AOEShapeCircle _shape = new(8);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (!_config.NaurP3P5 || _source == null || NumCasts >= 2)
            return;
        var role = FRUNaurLate.Role(Module, slot);
        var farRole = _config.NaurSomberDanceOT ? 1 : 0;
        if (role is 0 or 1)
            hints.Add(NumCasts == 0 ? role == farRole ? "Somber Dance: go FAR after water resolves" : "Let other tank bait FAR; prepare to follow for CLOSE"
                : role != farRole ? "Somber Dance: go CLOSE to bait second hit" : "First bait done: move OUT of boss hitbox", false);
        else
            hints.Add("Stay between tanks; avoid both Somber Dance hits", false);
    }

    public override void DrawArenaForeground(int slot, Actor actor)
    {
        base.DrawArenaForeground(slot, actor);
        if (!_config.NaurP3P5 || actor.IsDead || _source == null || NumCasts >= 2)
            return;
        var role = FRUNaurLate.Role(Module, slot);
        var farRole = _config.NaurSomberDanceOT ? 1 : 0;
        if (NumCasts == 0 && role == farRole)
        {
            var east = (Arena.Center + new WDir(19, 0) - _source.Position).LengthSq() > (Arena.Center + new WDir(-19, 0) - _source.Position).LengthSq();
            Arena.ZoneCircleOutline(Arena.Center + new WDir(east ? 19 : -19, 0), 0.7f, Colors.Safe);
        }
        else if (NumCasts == 1 && role == 1 - farRole)
            Arena.ZoneCircleOutline(_source.Position, 0.7f, Colors.Safe);
    }

    public override void Update()
    {
        CurrentBaits.Clear();
        if (_source == null)
            return;
        var targets = Raid.WithoutSlot(false, true, true);
        var target = NumCasts == 0 ? targets.Farthest(_source.Position) : targets.Closest(_source.Position);
        if (target != null)
            CurrentBaits.Add(new(_source, target, _shape, _activation));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (assignment == (_config.P4SomberDanceOTBait ? PartyRolesConfig.Assignment.OT : PartyRolesConfig.Assignment.MT))
        {
            // go far east/west
            var pos = Arena.Center + new WDir(actor.PosRot.X > Arena.Center.X ? 19f : -19f, default);
            hints.AddForbiddenZone(new SDInvertedCircle(pos, 1f), _activation);
        }
        else
        {
            base.AddAIHints(slot, actor, assignment, hints);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.SomberDance)
        {
            ForbiddenPlayers = Raid.WithSlot(true, true, true).WhereActor(p => p.Role != Role.Tank).Mask();
            _source = caster;
            _activation = Module.CastFinishAt(spell, 0.4d);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.SomberDanceAOE1 or (uint)AID.SomberDanceAOE2)
        {
            ++NumCasts;
            _activation = WorldState.FutureTime(3.2d);
            foreach (var t in spell.Targets)
                ForbiddenPlayers.Set(Raid.FindSlot(t.ID));
        }
    }
}
