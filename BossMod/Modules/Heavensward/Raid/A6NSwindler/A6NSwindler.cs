namespace BossMod.Heavensward.Raid.A6NSwindler;

public enum OID : uint
{
    Boss = 0x15CF
}

public enum AID : uint
{
    BioArithmeticks = 5919
}

sealed class BioArithmeticks(BossModule module) : Components.RaidwideCast(module, (uint)AID.BioArithmeticks);

sealed class A6NSwindlerStates : StateMachineBuilder
{
    public A6NSwindlerStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<BioArithmeticks>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 137, NameID = 4705)]
public sealed class A6NSwindler(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
