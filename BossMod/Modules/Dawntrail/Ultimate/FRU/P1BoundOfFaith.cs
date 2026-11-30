namespace BossMod.Dawntrail.Ultimate.FRU;

abstract class BurntStrike(BossModule module, uint aid) : Components.SimpleAOEs(module, aid, new AOEShapeRect(80f, 5f));
sealed class P1TurnOfHeavensBurntStrikeFire(BossModule module) : BurntStrike(module, (uint)AID.TurnOfHeavensBurntStrikeFire);
sealed class P1TurnOfHeavensBurntStrikeLightning(BossModule module) : BurntStrike(module, (uint)AID.TurnOfHeavensBurntStrikeLightning);

abstract class BurntOut(BossModule module, uint aid) : Components.SimpleAOEs(module, aid, new AOEShapeRect(80f, 10f));
sealed class P1TurnOfHeavensBurnout(BossModule module) : BurntOut(module, (uint)AID.TurnOfHeavensBurnout);

sealed class P1BrightfireSmall(BossModule module) : Components.SimpleAOEs(module, (uint)AID.BrightfireSmall, 5f);
sealed class P1BrightfireLarge(BossModule module) : Components.SimpleAOEs(module, (uint)AID.BrightfireLarge, 10f);

sealed class P1BoundOfFaith(BossModule module) : Components.UniformStackSpread(module, 6f, default, 4, 4)
{
    public WDir SafeSide;
    public DateTime Activation;
    public readonly int[] AssignedGroups = new int[PartyState.MaxPartySize];
    private readonly FRUConfig _config = Service.Config.Get<FRUConfig>();
    private uint _safeHalo;
    private readonly Dictionary<ulong, WPos> _tetherSources = [];
    private bool _fireLineDone;
    private bool _knockbackDone;
    private bool _circlesDone;
    private bool _fettered;

    public override void Update()
    {
        if (_config.P1FixedTethers && Stacks.Count == 2 && AssignedGroups.All(g => g == 0))
            InitAssignments();
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (!_config.NaurP1P2 || !Active)
            return;
        if (AssignedGroups[slot] == 0)
        {
            hints.Add("Waiting for tether assignments / safe side", false);
            return;
        }
        var lane = AssignedGroups[slot] < 0 ? "NORTH" : "SOUTH";
        var tether = IsStackTarget(actor) && _config.P1FixedTethers ? (AssignedGroups[slot] < 0 ? "Long tether: " : "Short tether: ") : "Group: ";
        hints.Add($"{tether}{lane} — {(_circlesDone ? "join your four-player stack" : !_fireLineDone ? "wait for the fire line" : !_knockbackDone ? "green circle, take knockback" : "hold; wait for circles")}", false);
    }

    public WPos? PersonalSpot(int slot)
    {
        if (!Active || AssignedGroups[slot] == 0 || SafeSide.X == 0 || !_fireLineDone)
            return null;
        if (_fettered)
        {
            var stack = Stacks.FirstOrDefault(s => Raid.FindSlot(s.Target.InstanceID) is var targetSlot && targetSlot >= 0 && AssignedGroups[targetSlot] == AssignedGroups[slot]);
            return stack.Target?.Position;
        }
        // Blastburn is a 15y knockback. The green preposition is where to stand, not the landing preview.
        return Arena.Center + SafeSide * (_circlesDone ? 0 : _knockbackDone ? 18.2f : 3.2f) + AssignedLane(slot);
    }

    public WDir AssignedLane(int slot) => new(0, AssignedGroups[slot] * 5.4f);

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { } // we have dedicated components for this

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (_config.NaurP1P2)
        {
            if (PersonalSpot(pcSlot) is { } spot)
                Arena.ZoneCircleOutline(spot, 0.7f, Colors.Safe);
            return;
        }
        if (AssignedGroups[pcSlot] != 0 && SafeSide.X != 0)
        {
            Arena.ZoneCircleOutline(Arena.Center + SafeSide * 18.2f + AssignedLane(pcSlot), 1, Colors.Safe);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        _safeHalo = spell.Action.ID switch
        {
            (uint)AID.TurnOfHeavensFire => (uint)OID.HaloOfLevin,
            (uint)AID.TurnOfHeavensLightning => (uint)OID.HaloOfFlame,
            _ => _safeHalo
        };
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.Fire && WorldState.Actors.Find(tether.Target) is var target && target != null)
        {
            Activation = WorldState.FutureTime(10.6d);
            if (_tetherSources.ContainsKey(target.InstanceID))
                return;
            _tetherSources[target.InstanceID] = source.Position;
            AddStack(target, Activation);
            if (Stacks.Count == 2)
                InitAssignments();
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.BrightfireSmall or (uint)AID.BrightfireLarge)
            _circlesDone = true;
        if (spell.Action.ID == (uint)AID.FloatingFetters)
            _fettered = true;
        if (spell.Action.ID == (uint)AID.BoundOfFaithSinsmoke)
            Stacks.Clear();
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.TurnOfHeavensBurntStrikeFire)
            _fireLineDone = true;
        if (spell.Action.ID == (uint)AID.TurnOfHeavensBlastburn)
            _knockbackDone = true;
    }

    private void InitAssignments()
    {
        if (_safeHalo != default)
        {
            WDir averageOffset = default;
            foreach (var aoe in Module.Enemies(_safeHalo))
                averageOffset += aoe.Position - Arena.Center;
            if (_config.P1FixedTethers && Math.Abs(averageOffset.X) < 1)
                return;
            var safeSideX = averageOffset.X > 0 ? 1 : -1;
            SafeSide = new(safeSideX, SafeSide.Z);
        }

        if (_config.P1FixedTethers)
        {
            Array.Clear(AssignedGroups);
            if (SafeSide.X == 0 || _tetherSources.Count != 2)
                return;
            var order = Enumerable.Repeat(-1, 8).ToArray();
            foreach (var (slot, priority) in _config.P1BoundOfFaithAssignment.Resolve(Raid))
                if (slot is >= 0 and < 8)
                    order[slot] = priority;
            int north = -1, south = -1;
            foreach (var (target, source) in _tetherSources)
            {
                if ((source.X - Arena.Center.X) * SafeSide.X > 1)
                    south = Raid.FindSlot(target);
                else if ((source.X - Arena.Center.X) * SafeSide.X < -1)
                    north = Raid.FindSlot(target);
            }
            FRUNaur.FixedTethers(order, north, south).CopyTo(AssignedGroups, 0);
            foreach (ref var stack in CollectionsMarshal.AsSpan(Stacks))
            {
                var targetSlot = Raid.FindSlot(stack.Target.InstanceID);
                if (targetSlot >= 0 && AssignedGroups[targetSlot] != 0)
                    for (var i = 0; i < 8; ++i)
                        stack.ForbiddenPlayers[i] = AssignedGroups[i] != AssignedGroups[targetSlot];
            }
            return;
        }

        // initial assignments
        Span<int> tetherSlots = [-1, -1];
        Span<int> prio = [0, 0, 0, 0, 0, 0, 0, 0];
        foreach (var (slot, group) in _config.P1BoundOfFaithAssignment.Resolve(Raid))
        {
            AssignedGroups[slot] = group < 4 ? -1 : 1;
            prio[slot] = group & 3;
            if (IsStackTarget(Raid[slot]))
                tetherSlots[tetherSlots[0] < 0 ? 0 : 1] = slot;
        }

        // swaps
        if (tetherSlots[0] >= 0 && AssignedGroups[tetherSlots[0]] == AssignedGroups[tetherSlots[1]])
        {
            // flex tether with lower prio
            var tetherFlexSlot = prio[tetherSlots[0]] < prio[tetherSlots[1]] ? tetherSlots[0] : tetherSlots[1];
            AssignedGroups[tetherFlexSlot] = -AssignedGroups[tetherFlexSlot];

            // now the group where we've moved flex slot has 5 people, find untethered with lowest prio
            for (var normalFlexSlot = 0; normalFlexSlot < PartyState.MaxPartySize; ++normalFlexSlot)
            {
                if (normalFlexSlot != tetherFlexSlot && prio[normalFlexSlot] == 0 && AssignedGroups[normalFlexSlot] == AssignedGroups[tetherFlexSlot])
                {
                    AssignedGroups[normalFlexSlot] = -AssignedGroups[normalFlexSlot];
                    break;
                }
            }
        }
    }
}

sealed class P1BoundOfFaithAIKnockback(BossModule module) : BossComponent(module)
{
    private readonly P1BoundOfFaith? _comp = module.FindComponent<P1BoundOfFaith>();
    private bool _horizDone;

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_comp == null || _comp.SafeSide == default)
            return;

        var sideOffset = _horizDone ? 0f : 7f; // before horizonal aoes are done, we don't show knockback, so adjust the unsafe zone
        hints.AddForbiddenZone(new SDHalfPlane(Arena.Center + sideOffset * _comp.SafeSide, _comp.SafeSide), _comp.Activation);

        var lane = _comp.AssignedLane(slot);
        if (_horizDone && lane.Z != 0f)
        {
            hints.AddForbiddenZone(new SDInvertedRect(Arena.Center + lane, new WDir(1f, default), 20f, 20f, 0.7f), _comp.Activation);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.TurnOfHeavensBurnout)
            _horizDone = true;
    }
}

sealed class P1BoundOfFaithAIStack(BossModule module) : BossComponent(module)
{
    private readonly P1BoundOfFaith? _comp = module.FindComponent<P1BoundOfFaith>();
    private bool _haveFetters;

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_comp == null)
            return;

        if (_haveFetters)
        {
            // stack with closest (note: we could also stack with assigned, but that won't work well if people swap and assignments end up wrong)
            //var stackWith = _comp.Stacks.FirstOrDefault(s => _comp.AssignedGroups[Raid.FindSlot(s.Target.InstanceID)] == _comp.AssignedGroups[slot]);
            var stackWith = _comp.Stacks.MinBy(s => (s.Target.Position - actor.Position).LengthSq());
            foreach (var s in _comp.Stacks)
            {
                ShapeDistance zone = s.Target == stackWith.Target
                    ? new SDInvertedCircle(s.Target.Position, 4f) // stay a bit closer to the target to avoid spooking people
                    : new SDCircle(s.Target.Position, 6f);
                hints.AddForbiddenZone(zone, _comp.Activation);
            }

            // all else being equal, try staying closer to center
            hints.GoalZones.Add(AIHints.GoalSingleTarget(Arena.Center, 7.5f, 0.5f));
        }
        else
        {
            // just go to center
            hints.AddForbiddenZone(new SDInvertedRect(Arena.Center, new WDir(1f, default), 1f, 1f, 20f), DateTime.MaxValue);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.FloatingFetters)
            _haveFetters = true;
    }
}
