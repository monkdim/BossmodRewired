// Adapted from awgil/ffxiv_bossmod, b11e23cf (BossMod.Modules/Stormblood/Alliance/A13SeasonedSeeqBandit/A13SeasonedSeeqBandit.cs).
namespace BossMod.Stormblood.Alliance.A13SeasonedSeeqBandit;

public enum OID : uint
{
    Boss = 0x2052, // R1.800, x1
    StoutSeeqBandit = 0x2053, // R1.800, x1
    StaunchSeeqBandit = 0x2054, // R1.800, x1
    Archaeodemon = 0x1FCA, // R1.950, x0 (spawn during fight)
    Archaeolion = 0x1FCB, // R3.700, x0 (spawn during fight)
}

public enum AID : uint
{
    AutoAttack = 872, // 2053/2054/Boss/1FCB/1FCA->player, no cast, single-target
    Heave = 9839, // 2054->player, no cast, single-target
    FaceOff = 4488, // 1FCA->player, no cast, single-target
    TheDragonsVoice = 3344, // 1FCB->self, 4.5s cast, range 8-30 donut, same action as Garm
    TheDragonsBreath = 10044, // 1FCB->self, 3.0s cast, range 6+R 120-degree cone
    UnholyDarkness = 9843, // 1FCA->location, 3.5s cast, range 8 circle
    TheLionsBreath = 10042, // 1FCB->self, 3.0s cast, range 6+R ?-degree cone
    Karma = 9842, // 1FCA->self, 3.0s cast, range 30 90-degree cone
    TheRamsBreath = 10043, // 1FCB->self, 3.0s cast, range 6+R 120-degree cone
    Lunge = 9840, // Boss/2053/2054->self, 3.0s cast, range 4+R width 3 rect
    TheRamsVoice = 3343, // 1FCB->self, 3.0s cast, range 6+R circle
}

public enum SID : uint
{
    Paralysis = 17, // 1FCB->player, extra=0x0
    Heavy = 14, // 1FCB->player, extra=0x32
}

class TheDragonsVoice(BossModule module) : Components.SimpleAOEs(module, (uint)AID.TheDragonsVoice, new AOEShapeDonut(8, 30));
class TheDragonsBreath(BossModule module) : Components.SimpleAOEs(module, (uint)AID.TheDragonsBreath, new AOEShapeCone(9.7f, 60.Degrees()));
class UnholyDarkness(BossModule module) : Components.SimpleAOEs(module, (uint)AID.UnholyDarkness, 8);
class Karma(BossModule module) : Components.SimpleAOEs(module, (uint)AID.Karma, new AOEShapeCone(30, 45.Degrees()));
class TheLionsBreath(BossModule module) : Components.SimpleAOEs(module, (uint)AID.TheLionsBreath, new AOEShapeCone(9.7f, 60.Degrees()));
class TheRamsBreath(BossModule module) : Components.SimpleAOEs(module, (uint)AID.TheRamsBreath, new AOEShapeCone(9.7f, 60.Degrees()));
class Lunge(BossModule module) : Components.SimpleAOEs(module, (uint)AID.Lunge, new AOEShapeRect(5.8f, 1.5f));
class TheRamsVoice(BossModule module) : Components.SimpleAOEs(module, (uint)AID.TheRamsVoice, 9.7f);

class Paralysis(BossModule module) : Components.CleansableDebuff(module, (uint)SID.Paralysis, "Paralysis", "paralyzed");

class A13SeasonedSeeqBanditStates : StateMachineBuilder
{
    public A13SeasonedSeeqBanditStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<TheDragonsVoice>()
            .ActivateOnEnter<TheDragonsBreath>()
            .ActivateOnEnter<UnholyDarkness>()
            .ActivateOnEnter<Karma>()
            .ActivateOnEnter<TheLionsBreath>()
            .ActivateOnEnter<TheRamsBreath>()
            .ActivateOnEnter<Lunge>()
            .ActivateOnEnter<TheRamsVoice>()
            .ActivateOnEnter<Paralysis>()
            .Raw.Update = () => false;
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 281, NameID = 6954)]
public class A13SeasonedSeeqBandit(WorldState ws, Actor primary) : BossModule(ws, primary, new(-320, -175), new ArenaBoundsCircle(29.5f))
{
    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actors(Enemies((uint)OID.Boss), Colors.Enemy);
        Arena.Actors(Enemies((uint)OID.StoutSeeqBandit), Colors.Enemy);
        Arena.Actors(Enemies((uint)OID.StaunchSeeqBandit), Colors.Enemy);
        Arena.Actors(Enemies((uint)OID.Archaeodemon), Colors.Enemy);
        Arena.Actors(Enemies((uint)OID.Archaeolion), Colors.Enemy);
    }
}
