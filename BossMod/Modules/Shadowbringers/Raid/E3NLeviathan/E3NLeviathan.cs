namespace BossMod.Shadowbringers.Raid.E3NLeviathan;

public enum OID : uint
{
    Boss = 0x296B
}

public enum AID : uint
{
    TidalRoar = 16324,
    TemporaryCurrentWest = 16333,
    TemporaryCurrentEast = 16334,
    UnderseaQuakeMiddle = 16335,
    UnderseaQuakeSides = 16337,
    SpinningDive = 16347
}

sealed class TidalRoar(BossModule module) : Components.RaidwideCast(module, (uint)AID.TidalRoar);
sealed class TemporaryCurrentWest(BossModule module) : Components.SimpleAOEs(module, (uint)AID.TemporaryCurrentWest, new AOEShapeRect(58f, 15f, 0f));
sealed class TemporaryCurrentEast(BossModule module) : Components.SimpleAOEs(module, (uint)AID.TemporaryCurrentEast, new AOEShapeRect(58f, 15f, 0f));
sealed class UnderseaQuakeMiddle(BossModule module) : Components.SimpleAOEs(module, (uint)AID.UnderseaQuakeMiddle, new AOEShapeRect(40f, 10f, 0f));
sealed class UnderseaQuakeSides(BossModule module) : Components.SimpleAOEs(module, (uint)AID.UnderseaQuakeSides, new AOEShapeRect(40f, 5f, 0f));
sealed class SpinningDive(BossModule module) : Components.SimpleAOEs(module, (uint)AID.SpinningDive, new AOEShapeRect(46f, 10f, 0f));

sealed class E3NLeviathanStates : StateMachineBuilder
{
    public E3NLeviathanStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<TidalRoar>()
            .ActivateOnEnter<TemporaryCurrentWest>()
            .ActivateOnEnter<TemporaryCurrentEast>()
            .ActivateOnEnter<UnderseaQuakeMiddle>()
            .ActivateOnEnter<UnderseaQuakeSides>()
            .ActivateOnEnter<SpinningDive>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 682, NameID = 8486)]
public sealed class E3NLeviathan(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
