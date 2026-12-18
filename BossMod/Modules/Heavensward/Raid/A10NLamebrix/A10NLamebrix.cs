namespace BossMod.Heavensward.Raid.A10NLamebrix;

public enum OID : uint
{
    Boss = 0x1802
}

public enum AID : uint
{
    IlluminatiHandCannon = 6866
}

sealed class IlluminatiHandCannon(BossModule module) : Components.SimpleAOEs(module, (uint)AID.IlluminatiHandCannon, new AOEShapeRect(50f, 3f, 0f));

sealed class A10NLamebrixStates : StateMachineBuilder
{
    public A10NLamebrixStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<IlluminatiHandCannon>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 187, NameID = 5180)]
public sealed class A10NLamebrix(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
