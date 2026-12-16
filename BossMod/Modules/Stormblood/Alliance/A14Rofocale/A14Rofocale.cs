// Adapted from awgil/ffxiv_bossmod, b11e23cf (BossMod.Modules/Stormblood/Alliance/A14Rofocale/A14Rofocale.cs).
namespace BossMod.Stormblood.Alliance.A14Rofocale;

public enum OID : uint
{
    Boss = 0x1FAF, // R5.850, x1
    Helper = 0x18D6, // R0.500, x24
    Rofocale = 0x2026, // R5.850, x4
    Archaeodemon = 0x1FC3, // R1.950, x0 (spawn during fight)
    Embrace = 0x20B7, // R1.000, x0 (spawn during fight)
}

public enum AID : uint
{
    AutoAttack = 871, // Boss->player, no cast, single-target
    CrushHelmCast = 9856, // Boss->self, 3.0s cast, single-target
    CrushHelmRepeat = 9857, // 18D6->player, no cast, single-target
    CrushHelmLast = 9858, // Boss->player, no cast, single-target
    Chariot = 9844, // Boss->players, 3.0s cast, width 10 rect charge
    CryOfVictory1 = 9845, // Boss->self, 3.0s cast, range 60 180-degree cone
    CryOfVictory2 = 10060, // Boss->self, 3.0s cast, range 60 180-degree cone
    CrushWeaponCast = 9859, // Boss->self, 3.5s cast, single-target
    CrushWeapon = 9860, // 18D6->location, 3.5s cast, range 6 circle
    TrampleCast = 9846, // Boss->self, 4.5s cast, range 1 circle
    Trample1 = 9847, // 18D6->self, no cast, range 10 width 10 rect
    Trample2 = 9848, // 18D6->self, no cast, range 5-15 donut
    Trample3 = 9849, // 18D6->self, no cast, range 5-15 donut
    Trample4 = 9850, // 18D6->self, no cast, range 5-15 donut
    Trample5 = 9851, // 18D6->self, no cast, range 20 width 10 rect
    Trample6 = 9852, // 18D6->self, no cast, range 5-15 donut
    Trample7 = 9853, // 18D6->self, no cast, range 5-15 donut
    Trample8 = 9854, // 18D6->self, no cast, range 5-15 donut
    Trample9 = 9855, // 18D6->self, no cast, range 10 width 10 rect
    Maverick1 = 9865, // 2026/Boss->location, 6.0s cast, range 60 width 16 rect
    Maverick2 = 10022, // 2026/Boss->location, 6.0s cast, range 60 width 16 rect
    DemonAutoAttack = 872, // 1FC3->player, no cast, single-target
    BossChariot = 9868, // 18D6->location, no cast, range 10 width 10 rect
    Karma = 9842, // 1FC3->self, 3.0s cast, range 30 90-degree cone
    UnholyDarkness = 9843, // 1FC3->location, 3.5s cast, range 8 circle, interruptible
    HeavenlySubjugationCast = 9866, // Boss->self, 3.5s cast, single-target
    HeavenlySubjugation = 9867, // 18D6->location, no cast, range 60 width 60 rect
    EmbraceCast = 9861, // Boss->self, 2.0s cast, single-target
    EmbraceSpawn = 9862, // 18D6->location, 3.0s cast, range 3 circle
    EmbraceTrigger = 9863, // 18D6->self, no cast, range 7 circle
    PompAndCircumstance = 9869, // Boss->self, 5.0s cast, range 60 circle
    DarkGeas = 9864, // Boss->self, 3.0s cast, single-target
}

public enum SID : uint
{
    PhysicalVulnerabilityUp = 200, // 18D6->player, extra=0x1/0x2/0x3/0x4
    Sprint = 481, // none->18D6/Boss, extra=0xB1
    Stun = 149, // 18D6->player, extra=0x0
    Bind = 564, // 18D6->player, extra=0x0
    Bleeding = 320, // none->player, extra=0x0
}

public enum IconID : uint
{
    Tankbuster = 381, // player->self
    Charge = 23, // player->self
}

class CrushHelm(BossModule module) : Components.SingleTargetCastDelay(module, (uint)AID.CrushHelmCast, (uint)AID.CrushHelmLast, 3.3f);
class CrushHelmVuln(BossModule module) : Components.CleansableDebuff(module, (uint)SID.PhysicalVulnerabilityUp, "Physical Vulnerability", "vulnerable");

class Trample(BossModule module) : Components.GenericAOEs(module)
{
    readonly List<AOEInstance> _predicted = [];

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor) => _predicted.ToArray();

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.TrampleCast)
        {
            var rotStart = spell.Rotation;
            var posStart = spell.LocXZ;
            _predicted.Add(new(new AOEShapeRect(10, 5), posStart, rotStart - 45.Degrees(), Module.CastFinishAt(spell)));
            var off = rotStart.ToDirection() * MathF.Sqrt(200);
            var centerFront = posStart + off;
            var centerBack = posStart - off;
            _predicted.Add(new(new AOEShapeDonutSector(5, 15, 45.Degrees()), centerFront, rotStart - 90.Degrees(), _predicted[^1].Activation.AddSeconds(0.4f)));
            _predicted.Add(new(new AOEShapeDonutSector(5, 15, 45.Degrees()), centerFront, rotStart, _predicted[^1].Activation.AddSeconds(0.4f)));
            _predicted.Add(new(new AOEShapeDonutSector(5, 15, 45.Degrees()), centerFront, rotStart + 90.Degrees(), _predicted[^1].Activation.AddSeconds(0.4f)));
            _predicted.Add(new(new AOEShapeRect(10, 5, 10), posStart, rotStart + 45.Degrees(), _predicted[^1].Activation.AddSeconds(0.4f)));
            _predicted.Add(new(new AOEShapeDonutSector(5, 15, 45.Degrees()), centerBack, rotStart - 90.Degrees(), _predicted[^1].Activation.AddSeconds(0.4f)));
            _predicted.Add(new(new AOEShapeDonutSector(5, 15, 45.Degrees()), centerBack, rotStart + 180.Degrees(), _predicted[^1].Activation.AddSeconds(0.4f)));
            _predicted.Add(new(new AOEShapeDonutSector(5, 15, 45.Degrees()), centerBack, rotStart + 90.Degrees(), _predicted[^1].Activation.AddSeconds(0.4f)));
            _predicted.Add(new(new AOEShapeRect(10, 5), posStart, rotStart + 135.Degrees(), _predicted[^1].Activation.AddSeconds(0.4f)));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.Trample1:
            case AID.Trample2:
            case AID.Trample3:
            case AID.Trample4:
            case AID.Trample5:
            case AID.Trample6:
            case AID.Trample7:
            case AID.Trample8:
                if (_predicted.Count > 0)
                    _predicted.RemoveAt(0);
                break;
            case AID.Trample9:
                NumCasts++;
                if (_predicted.Count > 0)
                    _predicted.RemoveAt(0);
                break;
        }
    }
}

class Chariot(BossModule module) : Components.BaitAwayChargeCast(module, (uint)AID.Chariot, 5)
{
}

class CryOfVictory(BossModule module) : Components.SimpleAOEGroups(module, [(uint)AID.CryOfVictory1, (uint)AID.CryOfVictory2], new AOEShapeCone(60, 90.Degrees()));
class CrushWeapon(BossModule module) : Components.SimpleAOEs(module, (uint)AID.CrushWeapon, 6);
class Maverick(BossModule module) : Components.SimpleAOEGroups(module, [(uint)AID.Maverick1, (uint)AID.Maverick2], new AOEShapeRect(60, 8));

class Spinny(BossModule module) : Components.GenericAOEs(module)
{
    DateTime Activation;

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        List<AOEInstance> result = [];
        if (Activation != default)
            result.Add(new(new AOEShapeDonut(15, 28), Arena.Center, default, Activation));
        return CollectionsMarshal.AsSpan(result);
    }

    public override void OnEventDirectorUpdate(uint updateID, uint param1, uint param2, uint param3, uint param4)
    {
        if (updateID == 0x8000000C && param1 == 0xD && param2 != uint.MaxValue && Activation == default)
            Activation = WorldState.FutureTime(3.6f);
    }

    public override void OnStatusLose(Actor actor, ref ActorStatus status)
    {
        if ((SID)status.ID == SID.Sprint && (OID)actor.OID == OID.Boss)
            Activation = default;
    }
}

class Jail(BossModule module) : BossComponent(module)
{
    readonly List<Actor> FutureJails = [];
    readonly List<Actor> Jails = [];
    static readonly List<WDir> InnerHex = [.. Enumerable.Range(0, 6).Select(i => new WDir(10, 0).Rotate((i * 60).Degrees()))];

    public override void OnActorEState(Actor actor, ushort state)
    {
        if (actor.OID == 0x1EA1A1)
        {
            if (state == 4)
                FutureJails.Add(actor);
            if (state == 0x0010)
            {
                FutureJails.Clear();
                Jails.Add(actor);
            }
            if (state == 1)
                Jails.Remove(actor);
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var j in Jails)
            Arena.AddPolygon([.. InnerHex.Select(h => h + j.Position)], Colors.Border);
    }

}

class Archaeodemon(BossModule module) : Components.Adds(module, (uint)OID.Archaeodemon);
class Karma(BossModule module) : Components.SimpleAOEs(module, (uint)AID.Karma, new AOEShapeCone(30, 45.Degrees()));
class HeavenlySubjugation(BossModule module) : Components.RaidwideCastDelay(module, (uint)AID.HeavenlySubjugationCast, (uint)AID.HeavenlySubjugation, 0.1f);

class EmbraceSpawn(BossModule module) : Components.SimpleAOEs(module, (uint)AID.EmbraceSpawn, 3);
class EmbraceTrigger(BossModule module) : Components.GenericAOEs(module)
{
    private readonly Dictionary<ulong, Actor> _active = [];
     private static readonly AOEShapeCircle Shape = new(7);
     public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor) =>
         _active.Values.Where(a => !a.IsDestroyed && a.EventState != 7).Select(a => new AOEInstance(Shape, a.Position)).ToArray();
     public override void OnActorDestroyed(Actor actor) => _active.Remove(actor.InstanceID);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.EmbraceSpawn && Module.Enemies((uint)OID.Embrace).FirstOrDefault(e => e.Position.InCircle(spell.TargetXZ, 3)) is { } puddle)
            _active[puddle.InstanceID] = puddle;

        if ((AID)spell.Action.ID == AID.EmbraceTrigger)
            _active.Remove(caster.InstanceID);
    }
}

class Bind(BossModule module) : Components.CleansableDebuff(module, (uint)SID.Bind, "Bind", "bound");
class PompAndCircumstance(BossModule module) : Components.ProximityAOEs(module, (uint)AID.PompAndCircumstance, 15);

class DarkCircle(BossModule module) : BossComponent(module)
{
    static readonly uint[] CircleIDs = [0x1EA87D, 0x1EA87C, 0x1EA87B, 0x1EA87A, 0x1EA879, 0x1EA878, 0x1EA877, 0x1EA876, 0x1EA875, 0x1EA874, 0x1EA873, 0x1EA7F4];

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var w in WorldState.Actors.Where(a => a.IsTargetable && CircleIDs.Contains(a.OID)))
            Arena.Actor(w, Colors.Object);
    }
}

class A14RofocaleStates : StateMachineBuilder
{
    public A14RofocaleStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<CrushHelm>()
            .ActivateOnEnter<CrushHelmVuln>()
            .ActivateOnEnter<Chariot>()
            .ActivateOnEnter<Trample>()
            .ActivateOnEnter<CryOfVictory>()
            .ActivateOnEnter<CrushWeapon>()
            .ActivateOnEnter<Maverick>()
            .ActivateOnEnter<Spinny>()
            .ActivateOnEnter<Jail>()
            .ActivateOnEnter<Archaeodemon>()
            .ActivateOnEnter<Karma>()
            .ActivateOnEnter<HeavenlySubjugation>()
            .ActivateOnEnter<EmbraceSpawn>()
            .ActivateOnEnter<EmbraceTrigger>()
            .ActivateOnEnter<Bind>()
            .ActivateOnEnter<PompAndCircumstance>()
            .ActivateOnEnter<DarkCircle>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 281, NameID = 6941)]
public class A14Rofocale(WorldState ws, Actor primary) : BossModule(ws, primary, new(106, -191), new ArenaBoundsCircle(29.5f));
