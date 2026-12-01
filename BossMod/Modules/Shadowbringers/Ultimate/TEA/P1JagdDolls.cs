namespace BossMod.Shadowbringers.Ultimate.TEA;

sealed class P1JagdDolls(BossModule module) : BossComponent(module)
{
    public int NumExhausts;
    private readonly List<Actor> _dolls = module.Enemies((uint)OID.JagdDoll);
    private readonly Dictionary<ulong, int> _exhaustsDone = [];

    private readonly Actor?[] _dollsByAssignment = new Actor?[8];
    private bool _haveDollAssignments;

    private readonly GroupAssignmentFourUnique _assignment = Service.Config.Get<TEAConfig>().P1DollAssignments;
    private readonly bool _forbidDolls = Service.Config.Get<TEAConfig>().P1DollPullSafety;

    private const float _exhaustRadius = 8.8f;

    private IEnumerable<Actor> ActiveDolls => _dolls.Where(d => d.IsTargetable && !d.IsDead);
    public bool Active => ActiveDolls.Any();

    public override void Update()
    {
        if (!_haveDollAssignments)
            AssignDolls();
    }

    private Actor? PersonalDoll(int slot, Actor actor) => ActiveDolls.FirstOrDefault(d => d.Tether.Target == actor.InstanceID)
        ?? (_haveDollAssignments && slot is >= 0 and < 8 && _dollsByAssignment[slot] is { } assigned && assigned.IsTargetable && !assigned.IsDead && assigned.Tether.Target == 0 ? assigned : null);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (ActiveDolls.Count(d => _exhaustsDone.GetValueOrDefault(d.InstanceID) < 2 && actor.Position.InCircle(d.Position, _exhaustRadius)) > 1)
        {
            hints.Add("Exhaust overlap - move out of the second doll's circle!");
        }
        if (!Service.Config.Get<TEAConfig>().P1NaurGuidance || actor.IsDead || PersonalDoll(slot, actor) is not { } doll || doll.HPMP.MaxHP == 0 || doll.HPMP.CurHP == 0)
            return;
        var role = P1Naur.Role(Module, slot);
        if (role is not (PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.M2 or PartyRolesConfig.Assignment.R1 or PartyRolesConfig.Assignment.R2))
        {
            hints.Add("Doll tether: verify your NAUR DPS assignment before feeding");
            return;
        }
        var feedAfter = role is PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.M2 ? 1 : 2;
        var seen = _exhaustsDone.GetValueOrDefault(doll.InstanceID);
        var hp = doll.HPRatio;
        var instruction = P1Naur.DollInstruction(hp, doll.PendingHPRatio, seen, feedAfter);
        hints.Add($"Doll {hp:P0}: {instruction}", hp < 0.25f || doll.PendingHPRatio < 0.25f);
        if (doll.Tether.Target == 0)
            hints.Add("Pick up your assigned doll; avoid DoTs", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var t in _dolls)
        {
            if (hints.FindEnemy(t) is AIHints.Enemy enemy)
            {
                enemy.ForbidDOTs = true;
                if (enemy.Actor.PendingHPRatio < 0.25f)
                {
                    enemy.Priority = AIHints.Enemy.PriorityForbidden;
                    continue;
                }

                if (_haveDollAssignments)
                {
                    if (_dollsByAssignment[slot] == t)
                        enemy.Priority = 1;
                    else if (_forbidDolls)
                        enemy.Priority = AIHints.Enemy.PriorityForbidden;
                }
            }
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var doll in ActiveDolls)
        {
            var isMine = PersonalDoll(pcSlot, pc) == doll;

            Arena.Actor(doll, isMine ? Colors.Enemy : Colors.Object);

            if (_exhaustsDone.GetValueOrDefault(doll.InstanceID) < 2)
                Arena.ZoneCircleOutline(doll.Position, _exhaustRadius);

            var tether = WorldState.Actors.Find(doll.Tether.Target);
            if (tether != null)
                Arena.AddLine(doll.Position, tether.Position);
            else if (isMine)
                Arena.ZoneCircleOutline(doll.Position, 1.5f, Colors.Safe);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.Exhaust)
        {
            var count = ++CollectionsMarshal.GetValueRefOrAddDefault(_exhaustsDone, caster.InstanceID, out _);
            NumExhausts = Math.Max(NumExhausts, count);
        }
    }

    public override void OnActorTargetable(Actor actor)
    {
        // Enemies() is owned and populated by BossModule, including actors already present at activation.
        if (!_haveDollAssignments && actor.OID == (uint)OID.JagdDoll)
            AssignDolls();
    }

    private void AssignDolls()
    {
        if (!_assignment.Validate() || _dolls.Count != 4)
            return;

        var pairs = _assignment.Resolve(Raid).ToList();
        if (pairs.Count == 0)
            return;

        if (P1Naur.RelativeSouth(Module) is not { } relSouth)
            return;

        var dolls = new Actor[4];
        foreach (var doll in _dolls)
        {
            var dollRel = (doll.Position - Arena.Center).ToAngle();
            var dollOrder = (dollRel - relSouth).Normalized().Deg switch
            {
                > 0 and < 90 => 2,
                > 90 and < 180 => 1,
                < 0 and > -90 => 3,
                _ => 0
            };
            if (dolls[dollOrder] != null)
                return;
            dolls[dollOrder] = doll;
        }

        foreach (var (slot, ass) in pairs)
        {
            if (ass is >= 0 and < 4)
                _dollsByAssignment[slot] = dolls[ass];
        }
        _haveDollAssignments = true;
    }
}
