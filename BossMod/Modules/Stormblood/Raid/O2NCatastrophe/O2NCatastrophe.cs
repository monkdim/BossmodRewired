namespace BossMod.Stormblood.Raid.O2NCatastrophe;

public enum OID : uint
{
    Boss = 0x1E5D
}

public enum AID : uint
{
    Evilsphere = 9487,
    Erosion = 9616,
    GravitationalWave = 9488
}

sealed class Evilsphere(BossModule module) : Components.SingleTargetCast(module, (uint)AID.Evilsphere);
sealed class Erosion(BossModule module) : Components.SimpleAOEs(module, (uint)AID.Erosion, 4f);
sealed class GravitationalWave(BossModule module) : Components.RaidwideCast(module, (uint)AID.GravitationalWave);

sealed class O2NCatastropheStates : StateMachineBuilder
{
    public O2NCatastropheStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Evilsphere>()
            .ActivateOnEnter<Erosion>()
            .ActivateOnEnter<GravitationalWave>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 253, NameID = 5631)]
public sealed class O2NCatastrophe(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
