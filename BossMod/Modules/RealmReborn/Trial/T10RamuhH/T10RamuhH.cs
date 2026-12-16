namespace BossMod.RealmReborn.Trial.T10RamuhH;

public enum OID : uint
{
    Boss = 0xBAB
}

public enum AID : uint
{
    Thunderspark = 2275,
    Thunderbolt = 2282,
    JudgmentBolt = 2279
}

// The cast reaches 3 yalms beyond Ramuh’s 4.2-yalm hitbox.
sealed class Thunderspark(BossModule module) : Components.SimpleAOEs(module, (uint)AID.Thunderspark, 7.2f);
sealed class Thunderbolt(BossModule module) : Components.SimpleAOEs(module, (uint)AID.Thunderbolt, new AOEShapeRect(48f, 2f));
sealed class JudgmentBolt(BossModule module) : Components.RaidwideCast(module, (uint)AID.JudgmentBolt);

sealed class T10RamuhHStates : StateMachineBuilder
{
    public T10RamuhHStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Thunderspark>()
            .ActivateOnEnter<Thunderbolt>()
            .ActivateOnEnter<JudgmentBolt>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 77, NameID = 2832)]
public sealed class T10RamuhH(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
