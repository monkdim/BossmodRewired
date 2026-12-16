namespace BossMod.Shadowbringers.Alliance.A12FlightUnit;

public enum OID : uint
{
    Boss = 0x2C80
}

public enum AID : uint
{
    BombingManeuver = 18753
}

sealed class BombingManeuver(BossModule module) : Components.RaidwideCast(module, (uint)AID.BombingManeuver);

sealed class A12FlightUnitStates : StateMachineBuilder
{
    public A12FlightUnitStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<BombingManeuver>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, Contributors = "The Combat Reborn Team, BossMod Rewired", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 700, NameID = 9140)]
public sealed class A12FlightUnit(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
