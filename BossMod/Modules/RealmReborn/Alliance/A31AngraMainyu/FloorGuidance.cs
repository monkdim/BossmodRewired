namespace BossMod.RealmReborn.Alliance.A31AngraMainyu;

class Stare(BossModule module) : Components.Cleave(module, (uint)AID.Stare, new AOEShapeRect(63.2f, 4f));
class EyesOnMe(BossModule module) : Components.RaidwideCast(module, (uint)AID.EyesOnMe);

class DoomPads(BossModule module) : BossComponent(module)
{
    public Actor? ActivePad { get; private set; }
    private DateTime _expires;
    private static bool IsPad(Actor actor) => actor.OID is >= 0x1E9711 and <= 0x1E9714;

    public override void OnActorEState(Actor actor, ushort state)
    {
        if (!IsPad(actor))
            return;
        if (state == 4)
        {
            ActivePad = actor;
            _expires = WorldState.FutureTime(5.2d);
        }
        else if (ActivePad == actor)
            ActivePad = null;
    }

    public override void OnActorEAnim(Actor actor, uint state)
    {
        if (ActivePad == actor && state == 0x00010010)
            ActivePad = null;
    }

    public override void OnActorDestroyed(Actor actor)
    {
        if (ActivePad == actor)
            ActivePad = null;
    }

    public override void Update()
    {
        if (WorldState.CurrentTime >= _expires)
            ActivePad = null;
    }

    public WPos? SafeSpot(Actor pc) => pc.FindStatus((uint)SID.Doom) != null && ActivePad is { IsDeadOrDestroyed: false } pad ? pad.Position : null;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (SafeSpot(pc) is { } spot)
        {
            Arena.AddCircleUnfilled(spot, 1f, Colors.Safe);
            Arena.AddLine(pc.Position, spot, Colors.Safe);
        }
    }
}

// The captures identify when Roulette stops, but do not establish all quadrant mappings.
// Keep the warning textual until all four floor markers have independent geometry evidence.
class Roulette(BossModule module) : BossComponent(module)
{
    private ulong _selected;
    private DateTime _changed;
    public override void OnActorEState(Actor actor, ushort state)
    {
        if (actor.OID is not (0x1E970C or 0x1E9726 or 0x1E9727 or 0x1E9728))
            return;
        if (state == 8)
        {
            _selected = actor.InstanceID;
            _changed = WorldState.CurrentTime;
        }
        else if (_selected == actor.InstanceID)
            _selected = 0;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.Death)
            _selected = 0;
    }

    public override void AddGlobalHints(Actor actor, GlobalHints hints)
    {
        if (Module.Enemies((uint)OID.FinalHourglass).Any(a => a.IsTargetable && !a.IsDeadOrDestroyed))
            hints.Add("Kill the hourglasses!");
        var elapsed = (WorldState.CurrentTime - _changed).TotalSeconds;
        if (_selected != 0 && elapsed is > 1.5d and < 8d)
            hints.Add("Roulette stopped — leave the lit quadrant!");
    }
}
