namespace BossMod.Heavensward.Raid.A6NVortexer;

public enum OID : uint
{
    Boss = 0x15D0
}

public enum AID : uint
{
    SuperCyclone = 5928
}

sealed class SuperCyclone(BossModule module) : Components.RaidwideCast(module, (uint)AID.SuperCyclone);

sealed class A6NVortexerStates : StateMachineBuilder
{
    public A6NVortexerStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<SuperCyclone>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 137, NameID = 4706)]
public sealed class A6NVortexer(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
