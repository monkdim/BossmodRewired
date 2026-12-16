namespace BossMod.RealmReborn.Alliance.A31AngraMainyu;

sealed class Paralyze(BossModule module) : Components.CastInterruptHint(module, (uint)AID.Paralyze, showNameInHint: true);
sealed class Adds(BossModule module) : Components.AddsMulti(module, [(uint)OID.FinalHourglass, (uint)OID.GrimReaper, (uint)OID.AngraMainyusDaewa], 1);

sealed class Brands(BossModule module) : Components.GenericAOEs(module, (uint)AID.DoubleVision)
{
    private static readonly AOEShapeCone _half = new(40f, 90f.Degrees());
    private readonly List<AOEInstance> _aoes = [];
    private DateTime _activation;
    private Angle _rotation;
    private WPos _origin;

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_activation == default)
        {
            return [];
        }

        _aoes.Clear();
        if (actor.FindStatus((uint)SID.BrandOfTheSullen) != null)
        {
            _aoes.Add(new(_half, _origin, _rotation, _activation));
        }

        if (actor.FindStatus((uint)SID.BrandOfTheIreful) != null)
        {
            _aoes.Add(new(_half, _origin, _rotation + 180f.Degrees(), _activation));
        }

        return CollectionsMarshal.AsSpan(_aoes);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == WatchedAction)
        {
            _origin = caster.Position;
            _rotation = spell.Rotation;
            _activation = Module.CastFinishAt(spell);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.SullenGaze or (uint)AID.IrefulGaze)
        {
            _activation = default;
        }
    }

    public override void Update()
    {
        if (WorldState.CurrentTime > _activation.AddSeconds(1))
            _activation = default;
    }
}
