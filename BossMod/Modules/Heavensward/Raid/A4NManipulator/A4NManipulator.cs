namespace BossMod.Heavensward.Raid.A4NManipulator;

public enum OID : uint
{
    Boss = 0xF3E
}

public enum AID : uint
{
    MortalRevolution = 4013
}

sealed class MortalRevolution(BossModule module) : Components.RaidwideCast(module, (uint)AID.MortalRevolution);

sealed class A4NManipulatorStates : StateMachineBuilder
{
    public A4NManipulatorStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<MortalRevolution>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 115, NameID = 3772)]
public sealed class A4NManipulator(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
