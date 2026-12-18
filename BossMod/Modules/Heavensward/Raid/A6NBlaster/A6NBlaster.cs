namespace BossMod.Heavensward.Raid.A6NBlaster;

public enum OID : uint
{
    Boss = 0x15CB
}

public enum AID : uint
{
    Supercharge = 5907
}

sealed class Supercharge(BossModule module) : Components.SimpleAOEs(module, (uint)AID.Supercharge, new AOEShapeRect(70f, 2.5f, 0f));

sealed class A6NBlasterStates : StateMachineBuilder
{
    public A6NBlasterStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Supercharge>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 137, NameID = 4699)]
public sealed class A6NBlaster(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
