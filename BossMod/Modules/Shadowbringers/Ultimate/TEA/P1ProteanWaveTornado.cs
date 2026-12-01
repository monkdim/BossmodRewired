namespace BossMod.Shadowbringers.Ultimate.TEA;

abstract class P1ProteanWaveTornado : Components.GenericBaitAway
{
    private readonly List<Actor> _liquidRage;
    private readonly AOEShapeCone cone = new(40f, 15f.Degrees());

    public P1ProteanWaveTornado(BossModule module, bool enableHints) : base(module, (uint)AID.ProteanWaveTornadoInvis)
    {
        _liquidRage = module.Enemies((uint)OID.LiquidRage);
        EnableHints = enableHints;
    }

    public override void Update()
    {
        CurrentBaits.Clear();
        foreach (var tornado in _liquidRage)
        {
            var target = Raid.WithoutSlot(false, true, true).Closest(tornado.Position);
            if (target != null)
                CurrentBaits.Add(new(tornado, target, cone));
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (!EnableHints || actor.IsDead)
            return;
        var count = CurrentBaits.Count(b => b.Target == actor);
        if (count > 1)
            hints.Add("Baiting TWO tornadoes - let another baiter take one!");
        else if (count == 1)
            hints.Add("Tornado: hold your bait away from the party", false);
        if (CurrentBaits.Count(b => b.Shape.Check(actor.Position, b.Source.Position, b.Rotation)) > 1)
            hints.Add("Double Protean - move out of the other cone!");
    }
}

sealed class P1ProteanWaveTornadoVisCast(BossModule module) : Components.SimpleAOEs(module, (uint)AID.ProteanWaveTornadoVis, new AOEShapeCone(40f, 15f.Degrees()));
sealed class P1ProteanWaveTornadoVisBait(BossModule module) : P1ProteanWaveTornado(module, false);
sealed class P1ProteanWaveTornadoInvis(BossModule module) : P1ProteanWaveTornado(module, true);
