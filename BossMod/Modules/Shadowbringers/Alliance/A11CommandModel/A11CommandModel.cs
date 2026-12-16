namespace BossMod.Shadowbringers.Alliance.A11CommandModel;

public enum OID : uint
{
    Boss = 0x2C61
}

public enum AID : uint
{
    ClangingBlow = 18638,
    ForcefulImpact = 18639,
    Shockwave = 18627,
    BalancedEdge = 19049
}

sealed class ClangingBlow(BossModule module) : Components.SingleTargetCast(module, (uint)AID.ClangingBlow);
sealed class ForcefulImpact(BossModule module) : Components.RaidwideCast(module, (uint)AID.ForcefulImpact);
sealed class Shockwave(BossModule module) : Components.RaidwideCast(module, (uint)AID.Shockwave);
sealed class BalancedEdge(BossModule module) : Components.SimpleAOEs(module, (uint)AID.BalancedEdge, 5f);

sealed class A11CommandModelStates : StateMachineBuilder
{
    public A11CommandModelStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<ClangingBlow>()
            .ActivateOnEnter<ForcefulImpact>()
            .ActivateOnEnter<Shockwave>()
            .ActivateOnEnter<BalancedEdge>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, Contributors = "The Combat Reborn Team, BossMod Rewired", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 700, NameID = 9141)]
public sealed class A11CommandModel(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
