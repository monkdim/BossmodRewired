namespace BossMod.RealmReborn.Dungeon.D27SastashaHard.D273Kraken;

public enum OID : uint
{
    Boss = 0xCC0
}

public enum AID : uint
{
    Blot = 3070,
    InkJet = 3069
}

sealed class Blot(BossModule module) : Components.SimpleAOEs(module, (uint)AID.Blot, 5f);
sealed class InkJet(BossModule module) : Components.CastHint(module, (uint)AID.InkJet, "Ink Jet - avoid the front of the Kraken", true);

sealed class D273KrakenStates : StateMachineBuilder
{
    public D273KrakenStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Blot>()
            .ActivateOnEnter<InkJet>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 28, NameID = 2904)]
public sealed class D273Kraken(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
