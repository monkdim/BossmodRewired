namespace BossMod.Heavensward.Raid.A9NRefurbisher;

public enum OID : uint
{
    Boss = 0x18CD
}

public enum AID : uint
{
    PanzerVor = 7173
}

sealed class PanzerVor(BossModule module) : Components.RaidwideCast(module, (uint)AID.PanzerVor);

sealed class A9NRefurbisherStates : StateMachineBuilder
{
    public A9NRefurbisherStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<PanzerVor>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 186, NameID = 5170)]
public sealed class A9NRefurbisher(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
