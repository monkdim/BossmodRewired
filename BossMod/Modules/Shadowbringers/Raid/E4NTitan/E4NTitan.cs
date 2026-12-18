namespace BossMod.Shadowbringers.Raid.E4NTitan;

public enum OID : uint
{
    Boss = 0x298C
}

public enum AID : uint
{
    VoiceOfTheLand = 16631,
    Geocrush = 16630,
    SeismicWave = 16627,
    Explosion = 16621,
    CobaltExplosion = 16629,
    Stonecrusher = 16633
}

sealed class VoiceOfTheLand(BossModule module) : Components.RaidwideCast(module, (uint)AID.VoiceOfTheLand);
sealed class Geocrush(BossModule module) : Components.CastHint(module, (uint)AID.Geocrush, "Geocrush - move away from the landing point", true);
sealed class SeismicWave(BossModule module) : Components.CastHint(module, (uint)AID.SeismicWave, "Seismic Wave - take cover behind a boulder", true);
sealed class Explosion(BossModule module) : Components.SimpleAOEs(module, (uint)AID.Explosion, 10f);
sealed class CobaltExplosion(BossModule module) : Components.SimpleAOEs(module, (uint)AID.CobaltExplosion, 22f);
sealed class StonecrusherSplash(BossModule module) : Components.BaitAwayCast(module, (uint)AID.Stonecrusher, 5f, tankbuster: true, damageType: AIHints.PredictedDamageType.Tankbuster);
sealed class Stonecrusher(BossModule module) : Components.SingleTargetCast(module, (uint)AID.Stonecrusher, "Tankbuster - keep clear of the target");

sealed class E4NTitanStates : StateMachineBuilder
{
    public E4NTitanStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<VoiceOfTheLand>()
            .ActivateOnEnter<Geocrush>()
            .ActivateOnEnter<SeismicWave>()
            .ActivateOnEnter<Explosion>()
            .ActivateOnEnter<CobaltExplosion>()
            .ActivateOnEnter<Stonecrusher>()
            .ActivateOnEnter<StonecrusherSplash>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 689, NameID = 8350)]
public sealed class E4NTitan(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
