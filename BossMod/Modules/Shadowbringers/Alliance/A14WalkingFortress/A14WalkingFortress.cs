namespace BossMod.Shadowbringers.Alliance.A14WalkingFortress;

public enum OID : uint
{
    Boss = 0x2C74
}

public enum AID : uint
{
    Neutralization = 18677,
    LaserSaturation = 18678,
    MarxImpact = 18644
}

sealed class Neutralization(BossModule module) : Components.SingleTargetCast(module, (uint)AID.Neutralization);
sealed class LaserSaturation(BossModule module) : Components.RaidwideCast(module, (uint)AID.LaserSaturation);
sealed class MarxImpact(BossModule module) : Components.SimpleAOEs(module, (uint)AID.MarxImpact, 22f);

sealed class A14WalkingFortressStates : StateMachineBuilder
{
    public A14WalkingFortressStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Neutralization>()
            .ActivateOnEnter<LaserSaturation>()
            .ActivateOnEnter<MarxImpact>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, Contributors = "The Combat Reborn Team, BossMod Rewired", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 700, NameID = 9153)]
public sealed class A14WalkingFortress(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
