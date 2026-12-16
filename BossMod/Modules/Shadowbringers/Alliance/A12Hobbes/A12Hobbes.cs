namespace BossMod.Shadowbringers.Alliance.A12Hobbes;

public enum OID : uint
{
    Boss = 0x2C2B
}

public enum AID : uint
{
    LaserResistanceTest = 18437
}

sealed class LaserResistanceTest(BossModule module) : Components.RaidwideCast(module, (uint)AID.LaserResistanceTest);

sealed class A12HobbesStates : StateMachineBuilder
{
    public A12HobbesStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<LaserResistanceTest>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, Contributors = "The Combat Reborn Team, BossMod Rewired", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 700, NameID = 9143)]
public sealed class A12Hobbes(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
