namespace BossMod.Dawntrail.Ultimate.FRU;

sealed class P4AkhMorn(BossModule module) : Components.UniformStackSpread(module, 4f, default, 4)
{
    public int NumCasts;
    private bool _afterCT;
    public bool AfterCT
    {
        get => _afterCT;
        set
        {
            _afterCT = value;
            // Activation can replay an already-running cast before the state-machine initializer.
            for (var i = 0; i < Stacks.Count; ++i)
            {
                var stack = Stacks[i];
                var role = FRUNaurLate.Role(Module, Raid.FindSlot(stack.Target.InstanceID));
                if (!_config.NaurP3P5 || !_config.NaurAkhMornSolo || role is < 0 or > 1)
                    continue;
                var solo = role == SoloRole;
                stack.MinSize = stack.MaxSize = solo ? 1 : 7;
                foreach (var (slot, assignedRole) in GroupAssignmentUnique.DefaultRoles().Resolve(Raid))
                    stack.ForbiddenPlayers[slot] = (assignedRole == SoloRole) != solo;
                Stacks[i] = stack;
            }
        }
    }
    private readonly FRUConfig _config = Service.Config.Get<FRUConfig>();
    private int SoloRole => (_config.NaurAkhMornFirstSoloOT ^ AfterCT) ? 1 : 0;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        var role = FRUNaurLate.Role(Module, slot);
        if (!_config.NaurP3P5 || !FRUNaurLate.ValidRole(role) || Stacks.Count == 0)
            return;
        hints.Add(_config.NaurAkhMornSolo
            ? role == SoloRole ? "7/1 Akh Morn: SOLO outside — use agreed invulnerability" : "7/1 Akh Morn: seven-player stack CENTER"
            : $"4/4 Akh Morn: G{(role & 1) + 1} {(role % 2 == 0 ? "NORTH" : "SOUTH")} stack", false);
        if (role < 2 && !Stacks.Any(s => s.Target == actor))
            hints.Add("You are not a stack target — check boss aggro!");
    }

    public override void DrawArenaForeground(int slot, Actor actor)
    {
        base.DrawArenaForeground(slot, actor);
        var role = FRUNaurLate.Role(Module, slot);
        if (!_config.NaurP3P5 || actor.IsDead || !FRUNaurLate.ValidRole(role) || Stacks.Count != 2)
            return;
        // A wrong aggro target makes the agreed split unsafe; don't advertise a destination then.
        var tankRoles = Stacks.Select(s => FRUNaurLate.Role(Module, Raid.FindSlot(s.Target.InstanceID))).Order().ToArray();
        if (!tankRoles.SequenceEqual(new[] { 0, 1 }))
            return;
        var offset = _config.NaurAkhMornSolo ? role == SoloRole ? new WDir(14, 0) : default
            : new WDir(0, (role & 1) == 0 ? -6 : 6);
        Arena.ZoneCircleOutline(Arena.Center + offset, 0.7f, Colors.Safe);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID is (uint)AID.AkhMornOracle or (uint)AID.AkhMornUsurper && WorldState.Actors.Find(caster.TargetID) is var target && target != null)
        {
            var role = FRUNaurLate.Role(Module, Raid.FindSlot(target.InstanceID));
            if (!_config.NaurP3P5 || role is < 0 or > 1)
            {
                AddStack(target, Module.CastFinishAt(spell, 0.9d));
                return;
            }
            var solo = _config.NaurAkhMornSolo && role == SoloRole;
            BitMask forbidden = default;
            foreach (var (slot, assignedRole) in GroupAssignmentUnique.DefaultRoles().Resolve(Raid))
                forbidden[slot] = _config.NaurAkhMornSolo ? (assignedRole == SoloRole) != solo : (assignedRole & 1) != role;
            var size = _config.NaurAkhMornSolo ? solo ? 1 : 7 : 4;
            Stacks.Add(new(target, 4f, size, size, Module.CastFinishAt(spell, 0.9d), forbidden));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.AkhMornAOEOracle)
            ++NumCasts;
    }
}
