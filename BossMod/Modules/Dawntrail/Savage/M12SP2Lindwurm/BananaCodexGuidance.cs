namespace BossMod.Dawntrail.Savage.M12S2Lindwurm;

// Replication 2 positions are relative to the arena center, with the boss jump west.
// The assignment comes from locked tethers; the unassigned eighth player has role None.
sealed partial class BananaCodexGuidance(BossModule module) : BossComponent(module), IM12PersonalGuide
{
    public WPos? PersonalDestination(int slot, Actor actor) => slot is >= 0 and < 8 ? Destination(slot, actor).Position : null;
    public bool PersonalDestinationBlocked(int slot, Actor actor) => slot is >= 0 and < 8 && Destination(slot, actor).Instruction?.StartsWith("BLOCKED:") == true;
    public override bool DrawArenaForegroundLast => true;
    private enum Step { Tethers, Baits, Stacks, Projection, Kick, Reenactment, Netherwrath, Replay }
    private Step _step;
    private bool _far;
    private WPos? _jumpPosition;
    private int _defamationCasts;
    private int _stackCasts;
    private int _projectionCasts;
    private DateTime _netherwrathDeadline;
    private readonly Replication2Staging _staging = module.FindComponent<Replication2Staging>()!;
    private bool Enabled => Service.Config.Get<M12S2LindwurmConfig>().Rep2Strategy == Replication2Strategy.BananaCodex;

    private Replication2Role? Role(int slot)
        => !_staging.PlayersAssigned || !_staging.WurmsAssigned || _staging.PlayersBySlot[slot] == null
            ? null : _staging.WurmsBySlot[slot]?.AssignedRole ?? Replication2Role.None;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        _routes.Clear();
        switch ((AID)spell.Action.ID)
        {
            case AID.FirefallSplashCast:
                _jumpPosition = null;
                _defamationCasts = _stackCasts = _projectionCasts = 0;
                _step = Step.Baits;
                break;
            case AID.SnakingKick:
                _step = Step.Kick;
                break;
            case AID.Reenactment:
                _step = Step.Reenactment;
                break;
            case AID.NetherwrathNear:
            case AID.NetherwrathFar:
                _far = spell.Action.ID == (uint)AID.NetherwrathFar;
                _netherwrathDeadline = Module.CastFinishAt(spell, 1.2);
                _step = Step.Netherwrath;
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        _routes.Clear();
        switch ((AID)spell.Action.ID)
        {
            case AID.FirefallSplash:
                _jumpPosition = spell.TargetXZ;
                break;
            case AID.ManaBurstAOE:
                if (++_defamationCasts >= 3)
                    _step = Step.Stacks;
                break;
            case AID.HeavySlam:
                if (++_stackCasts >= 2)
                    _step = Step.Projection;
                break;
            case AID.HemorrhagicProjection:
                if (++_projectionCasts >= 2)
                    _step = Step.Kick;
                break;
            case AID.SnakingKick:
                _step = Step.Reenactment;
                break;
            case AID.TimelessSpite:
                _step = Step.Replay;
                break;
        }
    }

    private (WPos? Position, string Instruction) Destination(int slot, Actor actor)
    {
        var plan = Plan(slot, actor);
        if (plan.Position is not { } position)
            return plan;
        if (!Module.Bounds.Contains(position - Module.Center))
            return (null, "Stay inside the arena; adjust for the boss position");
        if (Navigating)
        {
            var holdUntil = WorldState.FutureTime(Deadline(slot, actor, position) + 1.1f);
            var aoes = Module.FindComponent<Replication2ReenactmentAOEs>();
            foreach (var aoe in aoes?.PendingAOEs ?? [])
            {
                if (aoe.Activation > holdUntil)
                    continue;
                if (aoe.Shape.Distance(aoe.Origin, aoe.Rotation).Distance(position) < Replication2Route.Clearance)
                    return (position, "BLOCKED: your assigned destination is covered by a replay AOE");
            }
            foreach (var bait in Module.FindComponent<Replication2ReenactmentScaldingWaves>()?.CurrentBaits ?? [])
                if (bait.Target != actor && !bait.Target.IsDead && bait.Activation <= holdUntil
                    && bait.Shape.Distance(bait.Source.Position, bait.Rotation).Distance(position) < Replication2Route.Clearance)
                    return (position, "BLOCKED: another player's cone covers your assigned spot");
        }
        return plan;
    }

    private (WPos? Position, string Instruction) Plan(int slot, Actor actor)
    {
        if (!Enabled || actor.IsDead)
            return default;

        if (_step == Step.Tethers && _staging.WurmsAssigned)
            return (null, "Tethers locked; prepare for your jump, protean or defamation");

        if (_step == Step.Tethers)
        {
            var wanted = _staging.PlayersBySlot[slot]?.WantedRole;
            if (wanted == null)
                return (null, "Wait for your clone assignment");
            if (wanted == Replication2Role.None)
                return (null, "Take no tether; wait for tethers to lock");
            foreach (var clone in _staging.WurmClones)
                if (clone.AssignedRole == wanted && !clone.Locked && clone.Target != null)
                    return (clone.Target.Position, $"{(clone.Target == actor ? "Keep" : "Take")} the {TetherName(wanted.Value)} tether");
            return (null, "Wait for your tether to appear");
        }

        if (Role(slot) is not { } role)
            return (null, "Wait for tethers to lock");

        if (_step is Step.Reenactment or Step.Netherwrath or Step.Replay)
        {
            if (!_staging.DefamationsRecorded)
                return (null, "Replay assignments are incomplete; use the live mechanics");
            if (_staging.ReplayAssignmentsChanged)
                return (null, "A different player took the far defamation: replay assignments changed; use the live mechanics");
        }

        switch (_step)
        {
            case Step.Baits:
                if (_jumpPosition is { } jump && !jump.InCircle(Module.Center + BananaCodexPositions.Opening(Replication2Role.Boss), 3f)
                    && (role.IsCone || role.IsStack || role == Replication2Role.Boss
                        || jump.InCircle(Module.Center + BananaCodexPositions.Opening(role), 20)))
                    return (Module.Center + BananaCodexPositions.Opening(role), "BLOCKED: boss jump landed off position; your assigned lane is still marked");
                var opening = Module.Center + BananaCodexPositions.Opening(role);
                if (role == Replication2Role.None && _jumpPosition is { } source)
                    foreach (var other in Raid.WithoutSlot())
                        if (other != actor && !other.IsDead && Replication1Positions.Distance(other.Position, source) >= Replication1Positions.Distance(opening, source) - 0.5f)
                            return (opening, "BLOCKED: far defamation bait is contested; your east spot is still marked");
                if (_jumpPosition is { } landed && (role.IsCone || role.IsStack))
                {
                    // Follow a small landing displacement without changing the bait order.
                    var shifted = opening + (landed - (Module.Center + BananaCodexPositions.Opening(Replication2Role.Boss)));
                    if (Module.Bounds.Contains(shifted - Module.Center))
                        opening = shifted;
                }
                return (opening,
                    role switch
                    {
                        Replication2Role.Boss => _jumpPosition.HasValue
                            ? "Hold the west jump position; wait for the defamations"
                            : "Bait the boss jump west; stay clear of the four baiters",
                        Replication2Role.None => "No tether: spread east for your defamation",
                        Replication2Role.Defam1 => "Defamation: spread northeast",
                        Replication2Role.Defam2 => "Defamation: spread southeast",
                        _ => "Bait your protean west; keep your own lane"
                    });
            case Step.Stacks:
                var stackRole = role is Replication2Role.Boss or Replication2Role.Cone1 or Replication2Role.Stack1 or Replication2Role.Defam1
                    ? Replication2Role.Stack1 : Replication2Role.Stack2;
                foreach (var stack in Module.FindComponent<Replication2HeavySlam>()?.Stacks ?? [])
                {
                    var stackSlot = Raid.FindSlot(stack.Target.InstanceID);
                    if (stackSlot >= 0 && Role(stackSlot) == stackRole)
                        return (BananaCodexPositions.Stack(role, Module.PrimaryActor.Position),
                            role.IsCone ? "Stack at the inner green circle; prepare to face the boss"
                                : stackRole == Replication2Role.Stack1 ? "North group: stack at the green circle; keep clear of the south stack" : "South group: stack at the green circle; keep clear of the north stack");
                }
                return (null, "Join your light-party stack");
            case Step.Projection:
                return role.IsCone
                    ? (BananaCodexPositions.Stack(role, Module.PrimaryActor.Position), "Cone: stand inside the boss ring at the green circle; face the boss")
                    : (BananaCodexPositions.Stack(role, Module.PrimaryActor.Position), "HOLD: avoid the player cones; wait for both cones before moving");
            case Step.Kick:
                if (Module.PrimaryActor.CastInfo is { } kick && kick.Action.ID == (uint)AID.SnakingKick)
                    return (Module.PrimaryActor.Position - 8f * kick.Rotation.ToDirection(), "Get behind the boss for Snaking Kick");
                return (null, "Get behind the boss for Snaking Kick");
            case Step.Reenactment:
                return (BananaCodexPositions.Netherwrath(role, Module.PrimaryActor.Position), "Prepare at your close/far position; wait for the stack");
            case Step.Netherwrath:
                return (BananaCodexPositions.Netherwrath(role, Module.PrimaryActor.Position),
                    role.IsCone || role.IsStack
                        ? $"{(_far ? "Far" : "Near")} stack: {(role.IsCone == _far ? "bait" : "join")} your pair"
                        : "Wait inside the west side of the boss hitbox; then take the southwest tower");
            case Step.Replay:
                return ReplayDestination(slot, actor, role);
            default:
                return default;
        }
    }

    private static string TetherName(Replication2Role role) => role switch
    {
        Replication2Role.Boss => "boss jump",
        Replication2Role.Cone1 => "north cone",
        Replication2Role.Cone2 => "south cone",
        Replication2Role.Stack1 => "north stack",
        Replication2Role.Stack2 => "south stack",
        Replication2Role.Defam1 => "northeast defamation",
        Replication2Role.Defam2 => "southeast defamation",
        _ => "unassigned"
    };

    private (WPos? Position, string Instruction) ReplayDestination(int slot, Actor actor, Replication2Role role)
    {
        if (!role.IsCone && !role.IsStack)
        {
            var towers = Module.FindComponent<Replication2ReenactmentTowers>()?.Towers;
            if (towers is { Count: > 0 })
            {
                var first = towers[0];
                foreach (var tower in towers)
                    if (tower.Activation < first.Activation)
                        first = tower;
                // Only the current pair belongs to this step; future towers are previews.
                return (first.Position, "STACK HERE: stay with the four tower soakers until this stack resolves");
            }
        }

        var proteans = Module.FindComponent<Replication2ReenactmentScaldingWaves>();
        if (proteans != null)
            foreach (var bait in proteans.CurrentBaits)
                if (bait.Target == actor)
                    return (Module.Center + BananaCodexPositions.Opening(role), "Bait your replay protean west; keep your lane");

        return (null, role.IsCone || role.IsStack ? "Avoid clone towers; wait for your west protean" : "Wait for the next clone tower; avoid replay AOEs");
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var (position, instruction) = Destination(slot, actor);
        if (M12Readability.Enabled)
        {
            if (string.IsNullOrEmpty(instruction) || actor.IsDead) return;
            var arrived = position is { } spot && actor.Position.InCircle(spot, 1.5f);
            var next = _step switch { Step.Baits => "Wait for defamations, then join your stack", Step.Stacks => "Hold for the player cones", Step.Projection => "Wait for both cones, then get behind the boss", Step.Kick => "Move to your near/far assignment", _ => "Wait for this mechanic to resolve" };
            var action = instruction.Split(';')[0];
            if (position is { } target && Navigating)
                action = arrived ? "HOLD IN YOUR STACK" : Route(slot, actor, target).Points.Length > 0 ? "FOLLOW THE GREEN ROUTE TO YOUR STACK" : "WAIT / DODGE — NO CLEAR ROUTE YET";
            if ((_step is Step.Projection or Step.Stacks) && Role(slot) is { IsCone: true })
            {
                if (!arrived) next = "At your spot: face along the green line";
                else if (SafeFacing(actor) is { } direction)
                {
                    var current = actor.Rotation.ToDirection();
                    var aligned = current.X * direction.X + current.Z * direction.Z >= MathF.Cos(5f * MathF.PI / 180f);
                    var clear = Raid.WithoutSlot().All(p => p == actor || p.IsDead || !p.Position.InCircleCone(actor.Position, 50f, actor.Rotation, 30f.Degrees()));
                    action = aligned && clear ? "HOLD — CONE FACING CORRECT" : "FACE YOUR RED LINE ALONG THE GREEN LINE";
                }
                else action = "SEPARATE — NO CLEAR CONE DIRECTION";
            }
            if (position is { } assigned && (instruction.StartsWith("BLOCKED:") || !M12Readability.Clear(Module, slot, actor, assigned)))
            { action = "YOUR ASSIGNED SPOT IS BLOCKED - AVOID THE DANGER"; next = instruction; }
            // The navigation solver already checks timed hazards. Do not replace that route with a straight-line shortcut.
            hints.SetGuidance(action, next, position != null && !arrived || action.StartsWith("FACE") || action.StartsWith("SEPARATE"));
            return;
        }
        if (position is { } destination && Navigating && !instruction.StartsWith("BLOCKED:"))
        {
            var route = Route(slot, actor, destination);
            instruction = actor.Position.InCircle(destination, 1.5f)
                ? $"HOLD: {instruction}"
                : route.Points.Length == 0 ? "WAIT / ADJUST: no clear route to your next spot yet; avoid the highlighted hazards"
                : $"MOVE: follow the green route. {instruction}";
        }
        if (!string.IsNullOrEmpty(instruction))
            hints.Add(instruction, instruction.StartsWith("BLOCKED:") || position is { } p && !actor.Position.InCircle(p, 2f));
        if ((_step == Step.Projection || _step == Step.Stacks) && Enabled && !actor.IsDead && Role(slot) is { } role && role.IsCone)
            hints.Add(SafeFacing(actor) == null ? "No clear cone direction: separate from the party" : "Aim your red facing line along the green line", true);
    }

    // Banana Codex slide 21: cone players stand inside the boss ring and look at the boss.
    // Keep a 30-degree exclusion angle around living players and stay near that intended facing.
    // Never label a direction safe if a living party member occupies that cone or the same position.
    private WDir? SafeFacing(Actor actor)
    {
        var towardBoss = Module.PrimaryActor.Position - actor.Position;
        if (towardBoss.X * towardBoss.X + towardBoss.Z * towardBoss.Z < 1)
            return null;
        var preferred = MathF.Atan2(towardBoss.X, towardBoss.Z);
        WDir? best = null;
        var bestTurn = float.MaxValue;
        var party = Raid.WithoutSlot();
        for (var i = 0; i < 72; ++i)
        {
            var angle = i * (2 * MathF.PI / 72);
            var direction = new WDir(MathF.Sin(angle), MathF.Cos(angle));
            var clear = true;
            for (var j = 0; j < party.Length; ++j)
            {
                var other = party[j];
                if (other == actor || other.IsDead)
                    continue;
                var delta = other.Position - actor.Position;
                var length = MathF.Sqrt(delta.X * delta.X + delta.Z * delta.Z);
                if (length > 50)
                    continue;
                if (length < 1 || (direction.X * delta.X + direction.Z * delta.Z) / length >= MathF.Cos(MathF.PI / 6))
                {
                    clear = false;
                    break;
                }
            }
            var turn = MathF.Abs(MathF.Atan2(MathF.Sin(angle - preferred), MathF.Cos(angle - preferred)));
            if (clear && turn <= MathF.PI / 6 && turn < bestTurn)
            {
                bestTurn = turn;
                best = direction;
            }
        }
        return best;
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var (position, instruction) = Destination(pcSlot, pc);
        if (position is not { } target || !Module.Bounds.Contains(target - Module.Center))
            return;

        var clear = !instruction.StartsWith("BLOCKED:") && M12Readability.Clear(Module, pcSlot, pc, target);
        if (Navigating && clear)
        {
            var route = Route(pcSlot, pc, target);
            for (var i = 1; i < route.Points.Length; ++i)
            {
                var a = route.Points[i - 1]; var b = route.Points[i];
                Arena.AddLine(a, b, Colors.Safe, 2f);
                var delta = b - a;
                var length = MathF.Sqrt(delta.LengthSq());
                if (length < 1) continue;
                var dir = delta / length;
                var tip = a + 0.65f * delta;
                var side = new WDir(-dir.Z, dir.X);
                Arena.AddLine(tip, tip - 0.8f * dir + 0.4f * side, Colors.Safe, 2f);
                Arena.AddLine(tip, tip - 0.8f * dir - 0.4f * side, Colors.Safe, 2f);
            }
            var label = Role(pcSlot) is { } r && (_step == Step.Replay ? !r.IsCone && !r.IsStack : r.IsCone || r.IsStack) ? "STACK HERE" : "YOUR SPOT";
            if (pc.Position.InCircle(target, 1.5f)) label = "HOLD";
            Arena.TextWorld(target + new WDir(0, -1.5f), label, Colors.Safe);
        }
        else if (!M12Readability.Enabled && clear)
        {
            if (M12Readability.DirectRouteClear(Module, pcSlot, pc, target)) Arena.AddLine(pc.Position, target, Colors.Safe);
            if (_step == Step.Stacks)
                Arena.TextWorld(target + new WDir(0, -1.5f), pc.Position.InCircle(target, 1.5f) ? "HOLD" : "STACK HERE", Colors.Safe);
        }
        else if (clear)
            M12Readability.Draw(Module, pcSlot, pc, target, _step == Step.Tethers ? "YOUR TETHER" : "YOUR SPOT", _step != Step.Tethers);
        Arena.ZoneCircleOutline(target, 1f, clear ? Colors.Safe : Colors.Danger);
        if (!clear) Arena.TextWorld(target + new WDir(0, -1.5f), "YOUR SPOT - BLOCKED", Colors.Danger);
        if ((_step == Step.Projection || _step == Step.Stacks) && Role(pcSlot) is { } role && role.IsCone)
        {
            Arena.AddLine(pc.Position, pc.Position + 8f * pc.Rotation.ToDirection(), 0xff0000ff); // red current facing
            if (SafeFacing(pc) is { } facing)
                Arena.AddLine(pc.Position, pc.Position + 8f * facing, Colors.Safe);
        }
    }
}

static class BananaCodexPositions
{
    // The boss lands eight yalms east of the bait line. Its five-yalm splash
    // must not overlap the nearest four players when the proteans snapshot.
    public static WDir Opening(Replication2Role role) => role switch
    {
        Replication2Role.Boss => new(-10, 0),
        Replication2Role.Cone1 => new(-18, -6),
        Replication2Role.Stack1 => new(-18, -2),
        Replication2Role.Stack2 => new(-18, 2),
        Replication2Role.Cone2 => new(-18, 6),
        Replication2Role.Defam1 => new(3, -19),
        Replication2Role.Defam2 => new(3, 19),
        _ => new(19, 0)
    };

    // Raidplan slide 21, rotated from D-up to true north: stacks are east of the west boss;
    // cone holders take the inner edge of each stack and face back toward the boss.
    public static WPos Stack(Replication2Role role, WPos boss)
    {
        var north = role is Replication2Role.Boss or Replication2Role.Cone1 or Replication2Role.Stack1 or Replication2Role.Defam1;
        var offset = role.IsCone ? 3.5f : 5f;
        return boss + new WDir(offset, north ? -offset : offset);
    }

    public static WPos Netherwrath(Replication2Role role, WPos boss) => role switch
    {
        Replication2Role.Cone1 => boss + new WDir(0, -7),
        Replication2Role.Stack1 => boss + new WDir(2, -3.5f),
        Replication2Role.Stack2 => boss + new WDir(2, 3.5f),
        Replication2Role.Cone2 => boss + new WDir(0, 7),
        _ => boss + new WDir(-5, 0)
    };
}
