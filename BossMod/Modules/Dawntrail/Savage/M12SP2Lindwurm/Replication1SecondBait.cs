namespace BossMod.Dawntrail.Savage.M12S2Lindwurm;

class Replication1SecondBait(BossModule module) : BossComponent(module)
{
    public enum Assignment
    {
        None,
        Fire,
        Dark
    }

    readonly Assignment[] _assignments = new Assignment[8];
    public Assignment AssignmentForSlot(int slot) => slot is >= 0 and < 8 ? _assignments[slot] : Assignment.None;

    public record struct Clone(Actor Actor, Assignment Element);
    public readonly List<Clone> Clones = [];
    public record struct FinalClone(Actor Actor, WPos Position, Assignment Element);
    public readonly List<FinalClone> FinalClones = [];

    int _numFire;
    int _numDark;

    bool _highlightClone;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var assignment = _assignments[slot];
        if (assignment != Assignment.None)
            hints.Add($"Assignment: {assignment}", false);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (_numFire >= 1 && _numDark >= 2)
            return;

        switch ((AID)spell.Action.ID)
        {
            case AID.TopTierSlamCast:
            case AID.MightyMagicCast:
                {
                    if (Clones.Count == 0)
                        FinalClones.Clear();

                    var element = spell.Action.ID == (uint)AID.TopTierSlamCast
                        ? Assignment.Fire
                        : Assignment.Dark;

                    Clones.Add(new(caster, element));
                    break;
                }

            case AID.WingedScourgeCastVertical:
            case AID.WingedScourgeCastHorizontal:
                Clones.Add(new(caster, Assignment.None));
                break;
        }
    }
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.TopTierSlamStack:
                ++_numFire;
                Assign();
                break;

            case AID.MightyMagicSpread:
                ++_numDark;
                Assign();
                break;

            case AID.Dash:
                {
                    _highlightClone = true;

                    var clones = CollectionsMarshal.AsSpan(Clones);

                    for (var i = 0; i < clones.Length; ++i)
                    {
                        ref var clone = ref clones[i];

                        if (clone.Actor == caster && clone.Element != Assignment.None)
                        {
                            // Refresh after first-volley status packets, then preserve the assignment through resolution.
                            if (FinalClones.Count == 0)
                                Assign();
                            // Record authoritative final position
                            FinalClones.Add(new(caster, spell.TargetXZ, clone.Element));
                            break;
                        }
                    }
                    break;
                }
        }
    }

    public override void OnActorPlayActionTimelineSync(Actor actor, List<(ulong InstanceID, ushort ID)> events)
    {
        var clones = CollectionsMarshal.AsSpan(Clones);

        for (var i = 0; i < clones.Length; ++i)
        {
            if (clones[i].Actor == actor)
            {
                var element = clones[i].Element;
                Clones.RemoveAt(i);

                var evs = CollectionsMarshal.AsSpan(events);
                for (var e = 0; e < evs.Length; ++e)
                {
                    ref var ev = ref evs[e];
                    if (ev.ID == 0x11D3)
                    {
                        var child = WorldState.Actors.Find(ev.InstanceID);
                        if (child != null)
                            Clones.Add(new(child, element));
                    }
                }
                return;
            }
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var clones = CollectionsMarshal.AsSpan(Clones);
        var playerAssignment = _assignments[pcSlot];

        for (var i = 0; i < clones.Length; ++i)
        {
            ref var clone = ref clones[i];
            var element = clone.Element;

            if (element == Assignment.None)
                continue;

            uint color = 0;

            if (playerAssignment != Assignment.None)
            {
                if (element == playerAssignment)
                    color = Colors.Object;
            }
            else
            {
                color = element == Assignment.Fire
                    ? Colors.Object
                    : Colors.Vulnerable;
            }

            if (color != 0)
            {
                Arena.ActorInsideBounds(clone.Actor.Position, clone.Actor.Rotation, color);

                if (_highlightClone)
                    Arena.ZoneCircleOutline(clone.Actor.Position, 1.25f, Colors.Danger);
            }
        }
    }

    void Assign()
    {
        if (_numFire != 1 || _numDark != 2)
            return;

        var party = Raid.WithSlot(true, true, true);
        var len = party.Length;

        for (var i = 0; i < len; ++i)
        {
            ref var entry = ref party[i];
            var slot = entry.Item1;
            var actor = entry.Item2;

            var hasDarkRes = actor.FindStatus((uint)SID.DarkResistanceDownII, DateTime.MinValue) != null;
            _assignments[slot] = hasDarkRes ? Assignment.Fire : Assignment.Dark;
        }
    }
}
