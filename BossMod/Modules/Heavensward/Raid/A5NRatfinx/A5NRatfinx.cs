namespace BossMod.Heavensward.Raid.A5NRatfinx;

public enum OID : uint
{
    Boss = 0x14E9
}

public enum AID : uint
{
    Glupgloop = 5534
}

sealed class Glupgloop(BossModule module) : Components.SimpleAOEs(module, (uint)AID.Glupgloop, 8f);

sealed class A5NRatfinxStates : StateMachineBuilder
{
    public A5NRatfinxStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Glupgloop>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 136, NameID = 4687)]
public sealed class A5NRatfinx(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
