namespace BossMod.Dawntrail.Savage.M12S2Lindwurm;

class Replication2Staging(BossModule module)
    : StagingAssignment<Replication2Role>(module, playerGroupSize: 2, cloneGroupSize: 6, hasBossTether: true)
{
    readonly M12S2LindwurmConfig _config = Service.Config.Get<M12S2LindwurmConfig>();
    readonly List<WurmClone> _sortedClones = [];
    public readonly bool[] RecordedDefamations = new bool[8];
    public bool DefamationsRecorded;
    public bool ReplayAssignmentsChanged;

    public void RecordDefamation(int slot)
    {
        if (slot is < 0 or >= 8)
            return;
        RecordedDefamations[slot] = true;
        if (WurmsBySlot[slot] is { } clone && !clone.AssignedRole.IsDefam)
            ReplayAssignmentsChanged = true;
    }

    protected override Replication2Role? DeterminePlayerRole(PlayerClone c)
    {
        var eff = _config.GetReplication2();

        var relNorth = eff.RelativeNorth;
        var angleAdj = (c.Position - relNorth.Angle + 180f.Degrees()).Normalized();

        return eff.GetRole(Clockspot.GetClosest(angleAdj));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);

        var p = PlayersBySlot[pcSlot];
        if (p == null || WurmsAssigned)
            return;

        for (var i = 0; i < WurmClones.Count; ++i)
        {
            var w = WurmClones[i];
            if (w.Locked || w.Target == null)
                continue;

            var correct = RoleEq(p.WantedRole, w.AssignedRole);

            if (correct)
                Arena.ZoneCircleOutline(w.Actor.Position, 1.25f, Colors.Safe);
        }
    }

    protected override Replication2Role DetermineCloneRole(WurmClone w)
    {
        var northAngle = _config.GetReplication2().RelativeNorth.Angle;

        _sortedClones.Clear();

        var clones = CollectionsMarshal.AsSpan(WurmClones);
        for (var i = 0; i < clones.Length; ++i)
        {
            _sortedClones.Add(clones[i]);
        }

        var span = CollectionsMarshal.AsSpan(_sortedClones);
        var count = span.Length;
        var center = Module.Center;

        // selection sort descending by adjusted angle
        for (var i = 0; i < count - 1; ++i)
        {
            var maxIdx = i;

            var maxVal = ((span[i].Actor.Position - center).ToAngle() - northAngle + 180f.Degrees()).Normalized().Rad;

            for (var j = i + 1; j < count; ++j)
            {
                var val = ((span[j].Actor.Position - center).ToAngle() - northAngle + 180f.Degrees()).Normalized().Rad;

                if (val > maxVal)
                {
                    maxVal = val;
                    maxIdx = j;
                }
            }

            if (maxIdx != i)
                (span[i], span[maxIdx]) = (span[maxIdx], span[i]);
        }

        Replication2Role[] roles =
        [
            Replication2Role.Boss,
            Replication2Role.Cone1,
            Replication2Role.Defam1,
            Replication2Role.Stack1
        ];

        for (var i = 0; i < count; ++i)
        {
            ref var c = ref span[i];
            var idx = (int)c.Shape!;
            var role = roles[idx]++;
            if (c.Actor == w.Actor)
                return role;
        }

        return Replication2Role.None;
    }
}

class Replication2FirefallSplash : Components.UniformStackSpread
{
    public int NumCasts;

    public Replication2FirefallSplash(BossModule module)
        : base(module, 0, 5, includeDeadTargets: true)
    {
        var tethers = module.FindComponent<Replication2Staging>()!;
        var activation = WorldState.FutureTime(5.9f);

        var party = Raid.WithSlot(true);
        var len = party.Length;

        for (var i = 0; i < len; ++i)
        {
            ref var entry = ref party[i];
            var slot = entry.Item1;
            var player = entry.Item2;

            var worm = tethers.WurmsBySlot[slot];
            if (worm != null && worm.AssignedRole == Replication2Role.Boss)
                AddSpread(player, activation);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.FirefallSplash)
        {
            ++NumCasts;

            // remove only spreads with radius 5 (defensive-safe)
            for (var i = Spreads.Count - 1; i >= 0; --i)
            {
                if (Spreads[i].Radius == 5)
                    Spreads.RemoveAt(i);
            }
        }
    }
}

class Replication2ScaldingWaves : Components.GenericBaitProximity
{
    private Actor? _source;
    private WPos? _sourcePos;
    private readonly DateTime _activation;
    private readonly Replication2Staging _staging;

    public BitMask Targets;

    public static readonly AOEShapeCone Shape = new(50, 5f.Degrees());

    public Replication2ScaldingWaves(BossModule module)
        : base(module)
    {
        _staging = module.FindComponent<Replication2Staging>()!;
        _activation = WorldState.FutureTime(6.2f);

        var party = Raid.WithSlot(true);
        var len = party.Length;

        for (var i = 0; i < len; ++i)
        {
            ref var entry = ref party[i];
            var slot = entry.Item1;
            var player = entry.Item2;

            var clone = _staging.WurmsBySlot[slot];
            if (clone != null && clone.AssignedRole == Replication2Role.Boss)
            {
                _source = player;
                break;
            }
        }
    }

    // jump target should not be warned
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor == _source)
            return;

        base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (actor == _source)
            return;

        base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (Service.Config.Get<M12S2LindwurmConfig>().Rep2Strategy == Replication2Strategy.BananaCodex)
            return;

        var clone = _staging.WurmsBySlot[pcSlot];
        if (clone == null || _source == null)
            return;

        var role = clone.AssignedRole;
        if (!role.IsCone && !role.IsStack)
            return;

        // Calculate bait position behind boss tether player
        var config = Service.Config.Get<M12S2LindwurmConfig>();
        var eff = config.GetReplication2();

        // Boss player goes to relative north for DN or relative west for BC
        var bossCardinal = eff.RelativeNorth.Angle;
        var bossPos = Module.Center + 18f * bossCardinal.ToDirection();

        // Calculate perpendicular direction for spreading
        var perpDir = bossCardinal.ToDirection().OrthoR(); // Right is CW side

        WPos targetPos;
        // DN order (left to right): Stack1, Cone1, Cone2, Stack2
        // BC order (left to right): Cone2, Stack2, Stack1, Cone1
        var isDN = eff.RelativeNorth == Clockspot.N;

        if (isDN)
        {
            // DN positioning
            if (role == Replication2Role.Stack1)
                targetPos = bossPos + 6f * perpDir; // Leftmost
            else if (role == Replication2Role.Cone1)
                targetPos = bossPos + 2f * perpDir; // Left-center
            else if (role == Replication2Role.Cone2)
                targetPos = bossPos - 2f * perpDir; // Right-center
            else if (role == Replication2Role.Stack2)
                targetPos = bossPos - 6f * perpDir; // Rightmost
            else
                return; // Not a cone or stack role
        }
        else
        {
            // BC positioning
            if (role == Replication2Role.Cone2)
                targetPos = bossPos + 6f * perpDir; // Leftmost
            else if (role == Replication2Role.Stack2)
                targetPos = bossPos + 2f * perpDir; // Left-center
            else if (role == Replication2Role.Stack1)
                targetPos = bossPos - 2f * perpDir; // Right-center
            else if (role == Replication2Role.Cone1)
                targetPos = bossPos - 6f * perpDir; // Rightmost
            else
                return; // Not a cone or stack role
        }

        // Draw positioning hint
        var isInPosition = pc.Position.InCircle(targetPos, 2f);
        Arena.ZoneCircleOutline(targetPos, 1f, isInPosition ? Colors.Safe : Colors.Vulnerable);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        var aid = spell.Action.ID;

        if (aid == (uint)AID.FirefallSplash)
        {
            _sourcePos = spell.TargetXZ;
        }
        else if (aid == (uint)AID.ScaldingWaves)
        {
            _source = null;
            _sourcePos = null;
            ++NumCasts;

            // determine closest target to cone centerline
            var party = Raid.WithSlot(true, true, true);
            var len = party.Length;

            var bestSlot = -1;
            var bestDiff = float.MaxValue;

            for (var i = 0; i < len; ++i)
            {
                ref var entry = ref party[i];
                var slot = entry.Item1;
                var player = entry.Item2;

                if (Targets[slot])
                    continue;

                var angle = (player.Position - caster.Position).ToAngle();
                var diff = Math.Abs(angle.Rad - spell.Rotation.Rad);

                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    bestSlot = slot;
                }
            }

            if (bestSlot >= 0)
                Targets.Set(bestSlot);
        }
    }

    public override void Update()
    {
        CurrentBaits.Clear();

        var pos = _sourcePos ?? _source?.Position;
        if (pos == null)
            return;

        // select 4 nearest players excluding source
        CurrentBaits.Add(new Bait(
            pos.Value,
            Shape,
            _activation,
            numTargets: 4,
            nearest: true
        ));
    }
}

class Replication2HeavySlam : Components.UniformStackSpread
{
    public int NumCasts;
    private readonly Replication2Staging _staging;
    private Replication2TimelessSpite? _timelessSpite;

    public Replication2HeavySlam(BossModule module)
        : base(module, 5, 0, minStackSize: 3, includeDeadTargets: true)
    {
        _staging = module.FindComponent<Replication2Staging>()!;

        var party = Raid.WithSlot(true, true, true);
        var len = party.Length;

        for (var i = 0; i < len; ++i)
        {
            ref var entry = ref party[i];
            var slot = entry.Item1;
            var player = entry.Item2;

            var clone = _staging.WurmsBySlot[slot];
            if (clone != null && clone.AssignedRole.IsStack)
                AddStack(player, WorldState.FutureTime(7));
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        // Lazy-load the TimelessSpite component
        _timelessSpite ??= Module.FindComponent<Replication2TimelessSpite>();

        // Determine player's light party based on their role
        var playerClone = _staging.WurmsBySlot[pcSlot];
        if (playerClone == null)
        {
            base.DrawArenaForeground(pcSlot, pc);
            return;
        }

        var playerRole = playerClone.AssignedRole;
        var config = Service.Config.Get<M12S2LindwurmConfig>();
        var eff = config.GetReplication2();
        var isBCStrat = eff.RelativeNorth == Clockspot.W;

        // For BC strat: after Netherwrath resolves, Cone/Stack players bait cones, others take stacks
        if (isBCStrat && _timelessSpite != null && _timelessSpite.NumCasts > 0)
        {
            // Cone and Stack players should NOT see stack indicators after Netherwrath
            if (playerRole.IsCone || playerRole.IsStack)
                return;
        }

        // Determine which light party the player belongs to
        // CW light party: Boss, Cone1, Stack1, Defam1
        // CCW light party: None, Cone2, Stack2, Defam2
        var playerIsCW = playerRole is Replication2Role.Boss or Replication2Role.Cone1 or Replication2Role.Stack1 or Replication2Role.Defam1;

        // Show only the stack for the player's light party
        var stacks = CollectionsMarshal.AsSpan(Stacks);
        for (var i = 0; i < stacks.Length; ++i)
        {
            ref var stack = ref stacks[i];
            var stackTarget = stack.Target;

            // Find the role of the stack target
            var stackSlot = Raid.FindSlot(stackTarget.InstanceID);
            if (stackSlot < 0)
                continue;

            var stackClone = _staging.WurmsBySlot[stackSlot];
            if (stackClone == null)
                continue;

            var stackRole = stackClone.AssignedRole;

            // Determine which stack this is
            var stackIsCW = stackRole == Replication2Role.Stack1;

            // Only show stack if it matches the player's light party
            if (playerIsCW == stackIsCW)
            {
                // Draw the stack using same logic as base class
                bool dangerColor;
                if (stack.ForbiddenPlayers[pcSlot])
                {
                    dangerColor = true;
                }
                else if (stackTarget == pc)
                {
                    dangerColor = false;
                }
                else
                {
                    var numInside = stack.NumInside(Module);
                    var isInside = stack.IsInside(pc);
                    var max = stack.MaxSize;
                    dangerColor = !isInside && numInside >= max || isInside && numInside > max || IsStackTarget(pc) || IsSpreadTarget(pc);
                }

                Arena.ZoneCircleOutline(stackTarget.Position.Quantized(), stack.Radius, dangerColor ? default : Colors.Safe);
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID != (uint)AID.HeavySlam)
            return;

        var stacks = CollectionsMarshal.AsSpan(Stacks);
        var count = stacks.Length;

        var bestIndex = -1;
        var bestDist = float.MaxValue;
        var targetPos = spell.TargetXZ;

        for (var i = 0; i < count; ++i)
        {
            ref var stack = ref stacks[i];
            var dist = (stack.Target.Position - targetPos).LengthSq();
            if (dist < bestDist)
            {
                bestDist = dist;
                bestIndex = i;
            }
        }

        if (bestIndex >= 0)
            Stacks.RemoveAt(bestIndex);

        ++NumCasts;
    }
}

sealed class Replication2HemorrhagicProjection : Components.GenericBaitAway
{
    private readonly DateTime _activation;
    private BitMask _targets;

    public static readonly AOEShapeCone Shape = new(50f, 22.5f.Degrees());

    public Replication2HemorrhagicProjection(BossModule module)
        : base(module, centerAtTarget: true)
    {
        var staging = module.FindComponent<Replication2Staging>()!;
        _activation = WorldState.FutureTime(8.8d);

        var party = Raid.WithSlot(true, true, true);
        var len = party.Length;

        for (var i = 0; i < len; ++i)
        {
            ref var entry = ref party[i];
            var slot = entry.Item1;

            var clone = staging.WurmsBySlot[slot];
            if (clone != null && clone.AssignedRole.IsCone)
                _targets.Set(slot);
        }
    }

    public override void Update()
    {
        CurrentBaits.Clear();

        var party = Raid.WithSlot(true, true, true);
        var len = party.Length;

        for (var i = 0; i < len; ++i)
        {
            if (!_targets[i])
                continue;

            var target = Raid[i];
            if (target == null)
                continue;

            CurrentBaits.Add(new Bait(
                Module.PrimaryActor,
                target,
                Shape,
                _activation,
                forbidden: default,
                customRotation: target.Rotation,
                maxCasts: 1
            ));
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var baits = CollectionsMarshal.AsSpan(CurrentBaits);
        var count = baits.Length;

        var isTarget = false;
        for (var i = 0; i < count; ++i)
        {
            if (baits[i].Target == actor)
            {
                isTarget = true;
                break;
            }
        }

        if (!isTarget)
            return;

        var forbidden = new ArcList(actor.Position, 60);

        var raid = Raid.WithoutSlot(true, true, true);
        var rlen = raid.Length;

        for (var i = 0; i < rlen; ++i)
        {
            var ally = raid[i];
            if (ally == actor)
                continue;

            var angle = actor.AngleTo(ally);
            forbidden.ForbidInfiniteCone(actor.Position, angle, 28f.Degrees());
        }

        var segments = forbidden.Forbidden.Segments;
        var slen = segments.Count;

        for (var i = 0; i < slen; ++i)
        {
            var (from, to) = segments[i];
            var center = (to + from) * 0.5f;
            var width = (to - from) * 0.5f;

            hints.ForbiddenDirections.Add((center.Radians(), width.Radians(), _activation));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID != (uint)AID.HemorrhagicProjection)
            return;

        ++NumCasts;
        _targets.Reset();
    }
}

sealed class Replication2ReenactmentOrder(BossModule module) : BossComponent(module)
{
    public readonly List<(Actor Understudy, CloneShape Shape, int Order)> Replay = [];

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID != (uint)AID.Reenactment)
            return;

        Replay.Clear();

        var staging = Module.FindComponent<Replication2Staging>()!;
        var party = Raid.WithSlot(true);
        var len = party.Length;

        for (var i = 0; i < len; ++i)
        {
            ref var entry = ref party[i];
            var slot = entry.Item1;
            var player = entry.Item2;

            var assignment = staging.PlayersBySlot[slot];
            if (assignment == null)
            {
                ReportError($"No clone assigned for raid member {player}");
                continue;
            }

            var clone = staging.WurmsBySlot[slot];
            // The farthest bait can land on a different player after a death or a wrong bait.
            // Its clone then replays a defamation, even if that player held a cone tether.
            // A dead no-tether player who never recorded that bait has no fallback defamation.
            var shape = clone?.Shape;
            // Stack resolves after Mana Burst: a stack holder who also took the far bait
            // still records their later stack (seen in both Nov 18 recordings).
            if (staging.RecordedDefamations[slot] && shape is null or CloneShape.Cone or CloneShape.Spread)
                shape = CloneShape.Spread;
            if (shape == null && staging.DefamationsRecorded)
                continue;
            var order = assignment.SpawnOrder;

            Replay.Add((assignment.Actor, shape ?? CloneShape.Spread, order));
        }

        var span = CollectionsMarshal.AsSpan(Replay);
        var count = span.Length;

        for (var i = 1; i < count; ++i)
        {
            var key = span[i];
            var j = i - 1;

            while (j >= 0 && span[j].Order > key.Order)
            {
                span[j + 1] = span[j];
                --j;
            }

            span[j + 1] = key;
        }
    }
}

sealed class Replication2ReenactmentAOEs(BossModule module) : Components.GenericAOEs(module)
{
    private readonly List<(AID Action, AOEInstance AOE)> _predicted = [];

    public const float DefamDelay = 1.2f;
    public const float ConeDelay = 1.9f;
    public const float StackDelay = 1.6f;

    // Keep all pending hazards available to the route planner and personal visual filter.
    private readonly AOEInstance[] _active = new AOEInstance[8];

    public IEnumerable<AOEInstance> PendingAOEs => _predicted.Select(p => p.AOE);

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var count = _predicted.Count;
        if (count == 0)
            return [];

        var span = CollectionsMarshal.AsSpan(_predicted);

        var visible = 0;
        var limit = Math.Min(8, count);

        for (var i = 0; i < limit; ++i)
        {
            var inst = span[i].AOE;
            var risky = inst.Activation <= WorldState.FutureTime(5);
            inst.Risky = risky;
            inst.Color = risky ? Colors.Danger : Colors.AOE;

            _active[visible++] = inst;
        }

        return _active.AsSpan(0, visible);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID != (uint)AID.Reenactment)
            return;

        var mechStart = Module.CastFinishAt(spell, 8.2d);
        var order = Module.FindComponent<Replication2ReenactmentOrder>()!.Replay;

        var replaySpan = CollectionsMarshal.AsSpan(order);
        var len = replaySpan.Length;

        for (var i = 0; i < len; ++i)
        {
            var (actor, mechShape, spawnOrder) = replaySpan[i];
            var initialCast = mechStart.AddSeconds(4 * spawnOrder);

            AOEShape? shape = null;
            var delay = 0f;
            var action = AID.FirefallSplashReplay;

            switch (mechShape)
            {
                case CloneShape.Boss:
                    shape = new AOEShapeCircle(5f);
                    break;

                case CloneShape.Spread:
                    shape = new AOEShapeCircle(20f);
                    delay = DefamDelay;
                    action = AID.ManaBurstReplay;
                    break;

                case CloneShape.Cone:
                    shape = Replication2HemorrhagicProjection.Shape;
                    delay = ConeDelay;
                    action = AID.HemorrhagicProjectionReplay;
                    break;
            }

            if (shape != null)
            {
                var activation = initialCast.AddSeconds(delay);
                // Jump and defamation helpers resolve four yalms inward from the player clone.
                // Cone and stack replays resolve at the clone itself (verified against replay packets).
                var origin = actor.Position;
                if (mechShape is CloneShape.Boss or CloneShape.Spread)
                    origin += 4f * (Module.Center - origin).Normalized();
                _predicted.Add((action, new AOEInstance(
                    shape,
                    origin,
                    actor.Rotation,
                    activation
                )));
            }
        }

        _predicted.Sort(static (a, b) => a.AOE.Activation.CompareTo(b.AOE.Activation));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.FirefallSplashReplay:
            case (uint)AID.ManaBurstReplay:
            case (uint)AID.HemorrhagicProjectionReplay:
                // Same-wave mechanics can resolve in either packet order. Match the action and
                // closest recorded origin instead of consuming an unrelated prediction.
                var index = -1;
                var best = float.MaxValue;
                for (var i = 0; i < _predicted.Count; ++i)
                {
                    var p = _predicted[i];
                    if (p.Action != (AID)spell.Action.ID)
                        continue;
                    var distance = Math.Min((p.AOE.Origin - caster.Position).LengthSq(), (p.AOE.Origin - spell.TargetXZ).LengthSq());
                    if (distance < best) { best = distance; index = i; }
                }
                if (index >= 0 && best <= 4)
                {
                    _predicted.RemoveAt(index);
                    ++NumCasts;
                }
                break;
        }
    }
}
sealed class Replication2ReenactmentTowers(BossModule module) : Components.GenericTowers(module, (uint)AID.HeavySlamReplay)
{
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var guide = Module.FindComponent<BananaCodexGuidance>();
        if (guide?.PersonalFocus != true || guide.ReplayStacksActive)
            base.AddHints(slot, actor, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var guide = Module.FindComponent<BananaCodexGuidance>();
        if (guide?.PersonalFocus != true || !guide.HasAssignment(pcSlot))
            base.DrawArenaForeground(pcSlot, pc);
    }

    private readonly List<(WPos? Position, DateTime Activation)> _predicted = [];

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID != (uint)AID.Reenactment)
            return;

        var mechStart = Module.CastFinishAt(spell, 8.2f);
        var replay = Module.FindComponent<Replication2ReenactmentOrder>()!.Replay;

        var span = CollectionsMarshal.AsSpan(replay);
        var len = span.Length;

        for (var i = 0; i < len; ++i)
        {
            var (actor, shape, order) = span[i];
            var initialCast = mechStart.AddSeconds(4 * order);

            if (shape == CloneShape.Stack)
            {
                _predicted.Add((
                    actor.Position,
                    initialCast.AddSeconds(Replication2ReenactmentAOEs.StackDelay)
                ));
            }
        }

        // Sort by activation without LINQ
        _predicted.Sort(static (a, b) => a.Activation.CompareTo(b.Activation));
    }

    public override void Update()
    {
        Towers.Clear();

        var count = _predicted.Count;
        if (count == 0)
            return;

        var span = CollectionsMarshal.AsSpan(_predicted);
        var limit = count;

        for (var i = 0; i < limit; ++i)
        {
            var (pos, activation) = span[i];
            if (pos == null)
                continue;

            BitMask forbidden = default;
            var staging = Module.FindComponent<Replication2Staging>();
            var banana = Service.Config.Get<M12S2LindwurmConfig>().Rep2Strategy == Replication2Strategy.BananaCodex;
            for (var slot = 0; banana && slot < 8; ++slot)
                if (staging?.WurmsBySlot[slot]?.AssignedRole is { } role && (role.IsCone || role.IsStack))
                    forbidden.Set(slot);

            Towers.Add(new(
                pos.Value,
                5,          // radius
                banana ? 4 : 1, // Banana Codex: the four non-protean players soak together
                4,          // max players
                forbidden,
                activation
            ));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.HeavySlamReplay:
            case (uint)AID.UnmitigatedImpact:
                if (_predicted.Count > 0)
                {
                    var closest = 0;
                    for (var i = 1; i < _predicted.Count; ++i)
                        if ((_predicted[i].Position!.Value - caster.Position).LengthSq() < (_predicted[closest].Position!.Value - caster.Position).LengthSq())
                            closest = i;
                    // A failed tower emits both its stack and failure packets. The second packet
                    // must not consume the next tower at the opposite end of the arena.
                    if ((_predicted[closest].Position!.Value - caster.Position).LengthSq() <= 4)
                    {
                        _predicted.RemoveAt(closest);
                        ++NumCasts;
                    }
                }
                break;
        }
    }
}

sealed class Replication2ReenactmentScaldingWaves(BossModule module) : Components.GenericBaitAway(module)
{
    private readonly List<(Actor? Source, DateTime Activation)> _predicted = [];
    private BitMask _targets;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID != (uint)AID.Reenactment)
            return;

        _targets = Module.FindComponent<Replication2ScaldingWaves>()!.Targets;

        var mechStart = Module.CastFinishAt(spell, 8.2d);
        var replay = Module.FindComponent<Replication2ReenactmentOrder>()!.Replay;

        var span = CollectionsMarshal.AsSpan(replay);
        var len = span.Length;

        for (var i = 0; i < len; ++i)
        {
            var (actor, shape, order) = span[i];
            var initialCast = mechStart.AddSeconds(4d * order);

            if (shape == CloneShape.Boss)
            {
                _predicted.Add((
                    actor,
                    initialCast.AddSeconds(Replication2ReenactmentAOEs.ConeDelay)
                ));
            }
        }

        // Sort by activation
        _predicted.Sort(static (a, b) => a.Activation.CompareTo(b.Activation));
    }

    public override void Update()
    {
        CurrentBaits.Clear();

        var count = _predicted.Count;
        if (count == 0)
            return;

        var span = CollectionsMarshal.AsSpan(_predicted);
        var limit = Math.Min(2, count);

        for (var i = 0; i < limit; ++i)
        {
            var (source, activation) = span[i];
            if (source == null)
                continue;

            var raid = Raid.WithSlot(true, true, true);
            var raidLen = raid.Length;

            for (var j = 0; j < raidLen; ++j)
            {
                ref var entry = ref raid[j];
                var slot = entry.Item1;

                if (!_targets[slot])
                    continue;

                CurrentBaits.Add(new Bait(
                    source,
                    entry.Item2,
                    Replication2ScaldingWaves.Shape,
                    activation
                ));
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.ScaldingWavesReplay:
                _predicted.Clear();
                ++NumCasts;
                break;
        }
    }
}

sealed class Replication2TimelessSpite(BossModule module) : Components.UniformStackSpread(module, 6f, 0f, maxStackSize: 2)
{
    private DateTime _activation;
    private bool _far;
    public int NumCasts;

    public override void Update()
    {
        Stacks.Clear();

        if (_activation == default)
            return;

        var raid = Raid.WithoutSlot(true, true, true);
        var len = raid.Length;

        if (len == 0)
            return;

        var bossPos = Module.PrimaryActor.Position;

        // we need the 2 nearest or 2 farthest players
        // do a partial selection without full sort

        var first = -1;
        var second = -1;

        var best1 = _far ? float.MinValue : float.MaxValue;
        var best2 = _far ? float.MinValue : float.MaxValue;

        for (var i = 0; i < len; ++i)
        {
            var actor = raid[i];
            var dist = (actor.Position - bossPos).LengthSq();

            if (_far)
            {
                // looking for largest distances
                if (dist > best1)
                {
                    best2 = best1;
                    second = first;

                    best1 = dist;
                    first = i;
                }
                else if (dist > best2)
                {
                    best2 = dist;
                    second = i;
                }
            }
            else
            {
                // looking for smallest distances
                if (dist < best1)
                {
                    best2 = best1;
                    second = first;

                    best1 = dist;
                    first = i;
                }
                else if (dist < best2)
                {
                    best2 = dist;
                    second = i;
                }
            }
        }

        if (first >= 0)
            AddStack(raid[first], _activation);

        if (second >= 0)
            AddStack(raid[second], _activation);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.NetherwrathNear:
                _activation = Module.CastFinishAt(spell, 1.2d);
                _far = false;
                break;

            case (uint)AID.NetherwrathFar:
                _activation = Module.CastFinishAt(spell, 1.2d);
                _far = true;
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.TimelessSpite)
        {
            ++NumCasts;
            if (NumCasts >= 2)
            {
                _activation = default;
            }
        }
    }
}
