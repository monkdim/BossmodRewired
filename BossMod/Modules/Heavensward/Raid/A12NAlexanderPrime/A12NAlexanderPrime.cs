namespace BossMod.Heavensward.Raid.A12NAlexanderPrime;

public enum OID : uint
{
    Boss = 0x180E
}

public enum AID : uint
{
    MegaHoly = 6887,
    AlmostHoly = 6893,
    PunishingHeat = 6884
}

sealed class MegaHoly(BossModule module) : Components.RaidwideCast(module, (uint)AID.MegaHoly);
sealed class AlmostHoly(BossModule module) : Components.RaidwideCast(module, (uint)AID.AlmostHoly);
sealed class PunishingHeatSplash(BossModule module) : Components.BaitAwayCast(module, (uint)AID.PunishingHeat, 5f, tankbuster: true, damageType: AIHints.PredictedDamageType.Tankbuster);
sealed class PunishingHeat(BossModule module) : Components.SingleTargetCast(module, (uint)AID.PunishingHeat, "Tankbuster - keep clear of the target");

sealed class A12NAlexanderPrimeStates : StateMachineBuilder
{
    public A12NAlexanderPrimeStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<MegaHoly>()
            .ActivateOnEnter<AlmostHoly>()
            .ActivateOnEnter<PunishingHeat>()
            .ActivateOnEnter<PunishingHeatSplash>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 189, NameID = 5193)]
public sealed class A12NAlexanderPrime(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
