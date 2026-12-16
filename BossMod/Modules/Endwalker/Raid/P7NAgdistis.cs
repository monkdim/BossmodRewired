// Adapted from awgil/ffxiv_bossmod, b11e23cf (BossMod.Modules/Endwalker/Raid/P7NAgdistis.cs).
namespace BossMod.Endwalker.Raid.P7NAgdistis;

public enum OID : uint
{
    Boss = 0x3A28, // R32.025, x1
    Helper = 0x233C, // R0.500, x22, Helper type
    ForbiddenFruit = 0x3A29, // R2.340, x3
    ForbiddenFruit1 = 0x3A2A, // R2.340, x4
    ImmatureIo = 0x3A2B, // R4.020, x3
    ImmatureStymphalide = 0x3A2C, // R3.024, x4
    Exit = 0x1E850B, // R0.500, x1, EventObj type
    Actor1EA1A1 = 0x1EA1A1, // R0.500-2.000, x1, EventObj type
    Tower = 0x1EB793, // R0.500, x4, EventObj type
}

public enum AID : uint
{
    ImmortalsObol = 30709, // Boss->self, 5.5+2.0s cast, single-target
    ImmortalsObolAOE = 30710, // Helper->self, 7.5s cast, range 20 circle, raidwide, then the arena splits into three platforms
    HemitheossGlareIII = 30711, // Boss->self, 3.0s cast, single-target
    HemitheossGlareIIIAOE = 30712, // Helper->self, 7.0s cast, range 5-30 donut
    BoughOfAttisFront = 30713, // Boss->self, 6.8+1.2s cast, single-target
    BoughOfAttisFrontAOE = 30714, // Helper->self, 8.0s cast, range 19 circle
    BoughOfAttisLeft = 30715, // Boss->self, 4.0s cast, single-target
    BoughOfAttisRight = 30716, // Boss->self, 4.0s cast, single-target
    BoughOfAttisSideAOE = 30717, // Helper->self, 5.0s cast, range 50 width 25 rect
    BoughOfAttisBack = 30718, // Boss->self, 7.2+0.8s cast, single-target
    BoughOfAttisBackAOE = 30719, // Helper->self, 8.0s cast, range 25 circle
    ForbiddenFruit = 30720, // Boss->self, 4.0s cast, single-target
    ForbiddenFruit1 = 30721, // Boss->self, 3.0s cast, single-target
    StaticMoon = 30722, // ImmatureIo->self, 5.0s cast, range 10 circle
    StymphalianStrike = 30723, // ImmatureStymphalide->self, 5.0s cast, range 60 width 8 rect
    BladesOfAttis = 30724, // Boss->self, no cast, single-target
    BladesOfAttisFirst = 30725, // Helper->self, 5.0s cast, range 7 circle
    BladesOfAttisRest = 30726, // Helper->self, no cast, range 7 circle
    HemitheossHoly = 30727, // Boss->self, 3.0s cast, single-target
    HemitheossHolyAOE = 30728, // Helper->players, 6.0s cast, range 6 circle spread
    HemitheossAeroII = 30729, // Boss->self, 4.9s cast, single-target
    HemitheossAeroIIAOE = 30730, // Helper->players, 5.4s cast, range 8 circle, tankbuster on both tanks
    SparkOfLife = 30731, // Boss->self, 5.0s cast, range 60 circle
    ShadowOfAttis = 30780, // Boss->self, no cast, single-target
    Burst = 30781, // Helper->self, no cast, range 5 circle, tower
    BigBurst = 30782, // Helper->self, no cast, raidwide, a tower nobody soaked
    HemitheossAeroIV = 30784, // Boss->self, 7.0s cast, single-target
    HemitheossAeroIVAOE = 30785, // Helper->self, 7.0s cast, range 60 circle, knockback ~20y away from a platform centre
    AutoAttack = 30947, // Boss->self, no cast, single-target
    AutoAttack1 = 30948, // Helper->player, no cast, single-target
    HemitheossGlareIIIAOELong = 31226, // Helper->self, 10.0s cast, range 5-30 donut
}

public enum IconID : uint
{
    HemitheossHoly = 311, // player
    HemitheossAeroII = 364, // player
}

class ImmortalsObol(BossModule module) : Components.ProximityAOEs(module, (uint)AID.ImmortalsObolAOE, 15)
{

}

class HemitheossAeroIV(BossModule module) : Components.GenericKnockback(module, (uint)AID.HemitheossAeroIVAOE, maxCasts: 1)
{
    private static readonly float[] _distances = [24, 26];
    private readonly List<Actor> _casters = [];

    public override ReadOnlySpan<Knockback> ActiveKnockbacks(int slot, Actor actor)
    {
        List<Knockback> result = [];
        foreach (var c in _casters)
            foreach (var d in _distances)
                result.Add(new(c.CastInfo!.LocXZ, d, Module.CastFinishAt(c.CastInfo)));
        return CollectionsMarshal.AsSpan(result);
    }

    public override bool DestinationUnsafe(int slot, Actor actor, WPos pos) => false;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.HemitheossAeroIVAOE)
            _casters.Add(caster);
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.HemitheossAeroIVAOE)
            _casters.Remove(caster);
    }
}

class HemitheossGlareIII(BossModule module) : Components.SimpleAOEs(module, (uint)AID.HemitheossGlareIIIAOE, new AOEShapeDonut(4, 30));
class HemitheossGlareIIILong(BossModule module) : Components.SimpleAOEs(module, (uint)AID.HemitheossGlareIIIAOELong, new AOEShapeDonut(4, 30));
class BoughOfAttisFront(BossModule module) : Components.SimpleAOEs(module, (uint)AID.BoughOfAttisFrontAOE, 19);
class BoughOfAttisSide(BossModule module) : Components.SimpleAOEs(module, (uint)AID.BoughOfAttisSideAOE, new AOEShapeRect(50, 12.5f))
{

}
class BoughOfAttisSideKnockback(BossModule module) : Components.SimpleKnockbacks(module, (uint)AID.BoughOfAttisSideAOE, 60, shape: new AOEShapeRect(50, 12.5f), kind: Components.GenericKnockback.Kind.DirForward);
class BoughOfAttisBack(BossModule module) : Components.SimpleAOEs(module, (uint)AID.BoughOfAttisBackAOE, 25);
class StaticMoon(BossModule module) : Components.SimpleAOEs(module, (uint)AID.StaticMoon, 10);

class ForbiddenFruitPreview(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeCircle _moon = new(10);
    private static readonly AOEShapeRect _line = new(60, 4);
    private const float LeadToHit = 10.5f;
    private readonly Dictionary<ulong, (WPos pos, DateTime moved, bool pending)> _state = [];
    private readonly Dictionary<uint, WPos> _parking = [];

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        List<AOEInstance> result = [];
        foreach (var a in Module.Enemies((uint)OID.ImmatureIo).Concat(Module.Enemies((uint)OID.ImmatureStymphalide)))
            if (_state.TryGetValue(a.InstanceID, out var st) && st.pending && a.CastInfo == null)
                result.Add(new((OID)a.OID == OID.ImmatureIo ? _moon : _line, a.Position, a.Rotation, st.moved.AddSeconds(LeadToHit), risky: false));
        return CollectionsMarshal.AsSpan(result);
    }

    public override void Update()
    {
        foreach (var a in Module.Enemies((uint)OID.ImmatureIo).Concat(Module.Enemies((uint)OID.ImmatureStymphalide)))
        {
            if (!_parking.ContainsKey(a.OID))
                _parking[a.OID] = a.Position;
            if (!_state.TryGetValue(a.InstanceID, out var st))
                _state[a.InstanceID] = (a.Position, default, false);
            else if (!a.Position.AlmostEqual(st.pos, 1))
                _state[a.InstanceID] = (a.Position, WorldState.CurrentTime, !a.Position.AlmostEqual(_parking[a.OID], 1));
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID is AID.StaticMoon or AID.StymphalianStrike && _state.TryGetValue(caster.InstanceID, out var st))
            _state[caster.InstanceID] = st with { pending = false };
    }
}
class StymphalianStrike(BossModule module) : Components.SimpleAOEs(module, (uint)AID.StymphalianStrike, new AOEShapeRect(60, 4));
class HemitheossHoly(BossModule module) : Components.SpreadFromCastTargets(module, (uint)AID.HemitheossHolyAOE, 6);
class HemitheossAeroII(BossModule module) : Components.BaitAwayCast(module, (uint)AID.HemitheossAeroIIAOE, new AOEShapeCircle(8), true);
class SparkOfLife(BossModule module) : Components.RaidwideCast(module, (uint)AID.SparkOfLife);

class BladesOfAttis(BossModule module) : Components.Exaflare(module, 7)
{
    private readonly List<Actor> _casters = [];

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.BladesOfAttisFirst)
        {
            Lines.Add(new(caster.Position, 7 * spell.Rotation.ToDirection(), Module.CastFinishAt(spell), 1.25, 8, 3));
            _casters.Add(caster);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.BladesOfAttisFirst or AID.BladesOfAttisRest)
        {
            var index = _casters.IndexOf(caster);
            if (index < 0)
                return;
            AdvanceLine(Lines[index], caster.Position);
            if (Lines[index].ExplosionsLeft == 0)
            {
                Lines.RemoveAt(index);
                _casters.RemoveAt(index);
            }
        }
    }
}

class Towers(BossModule module) : Components.GenericTowers(module, (uint)AID.Burst)
{
    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.Tower)
            Towers.Add(new(actor.Position, 5, 1, 2, default, WorldState.FutureTime(9.7f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.Burst or AID.BigBurst)
        {
            ++NumCasts;
            Towers.RemoveAll(t => t.Position.AlmostEqual(caster.Position, 1));
        }
    }

    public override void OnActorDestroyed(Actor actor)
    {
        if ((OID)actor.OID == OID.Tower)
            Towers.RemoveAll(t => t.Position.AlmostEqual(actor.Position, 1));
    }
}

class Platforms(BossModule module) : Components.GenericAOEs(module)
{
    public const float SmallRadius = 10;
    public const float SmallOffset = 16.5f;
    public const float BridgeHalfWidth = 4;

    private static readonly ArenaBoundsCircle _big = new(20);
    private static readonly WDir[] _centers = [SmallOffset * new WDir(0, 1), SmallOffset * 120.Degrees().ToDirection(), SmallOffset * (-120).Degrees().ToDirection()];
    private static readonly ArenaBoundsCustom _small = Build(false);
    private static readonly ArenaBoundsCustom _bridged = Build(true);
    private static readonly AOEShapeCustom _falling = new(new(100, 100), [new Circle(new(100, 100), 20)], Islands());
    private AOEInstance? _fallingAOE;

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor) => _fallingAOE is { } aoe ? new[] { aoe } : [];

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.ImmortalsObolAOE)
            _fallingAOE = new(_falling, Module.Center, default, Module.CastFinishAt(spell));
    }

    private static Shape[] Islands() => _centers.Select(c => (Shape)new Circle(new WPos(100, 100) + c, SmallRadius)).ToArray();

     private static ArenaBoundsCustom Build(bool bridges)
     {
         var center = new WPos(100, 100);
         var pieces = Islands().ToList();
         if (bridges)
             for (var i = 0; i < 3; ++i)
                 pieces.Add(new RectangleSE(center + _centers[i], center + _centers[(i + 1) % 3], BridgeHalfWidth));
         return new([.. pieces]);
     }

    public override void OnMapEffect(byte index, uint state)
    {
        switch (index, state)
        {
            case (0, 0x00200010):
                Arena.Center = _small.Center;
                Arena.Bounds = _small;
                _fallingAOE = null;
                break;
            case (0, 0x08000004):
                Arena.Center = new(100, 100);
                Arena.Bounds = _big;
                break;
            case (1 or 2 or 3, 0x00020001):
                if (Arena.Bounds == _small)
                {
                    Arena.Center = _bridged.Center;
                    Arena.Bounds = _bridged;
                }
                break;
        }
    }
}

class BoughOfAttisRightHint(BossModule module) : Components.CastHint(module, (uint)AID.BoughOfAttisRight, "Go left facing the boss", true);
class BoughOfAttisLeftHint(BossModule module) : Components.CastHint(module, (uint)AID.BoughOfAttisLeft, "Go right facing the boss", true);

class P7NAgdistisStates : StateMachineBuilder
{
    public P7NAgdistisStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<BoughOfAttisRightHint>()
            .ActivateOnEnter<BoughOfAttisLeftHint>()
            .ActivateOnEnter<ImmortalsObol>()
            .ActivateOnEnter<HemitheossGlareIII>()
            .ActivateOnEnter<HemitheossGlareIIILong>()
            .ActivateOnEnter<BoughOfAttisFront>()
            .ActivateOnEnter<BoughOfAttisSide>()
            .ActivateOnEnter<BoughOfAttisSideKnockback>()
            .ActivateOnEnter<BoughOfAttisBack>()
            .ActivateOnEnter<HemitheossAeroIV>()
            .ActivateOnEnter<StaticMoon>()
            .ActivateOnEnter<ForbiddenFruitPreview>()
            .ActivateOnEnter<StymphalianStrike>()
            .ActivateOnEnter<HemitheossHoly>()
            .ActivateOnEnter<HemitheossAeroII>()
            .ActivateOnEnter<SparkOfLife>()
            .ActivateOnEnter<BladesOfAttis>()
            .ActivateOnEnter<Towers>()
            .ActivateOnEnter<Platforms>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 876, NameID = 11374)]
public class P7NAgdistis(WorldState ws, Actor primary) : BossModule(ws, primary, new(100, 100), new ArenaBoundsCircle(20));
