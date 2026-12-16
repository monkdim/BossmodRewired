namespace BossMod.Heavensward.Raid.A7NQuickthinx;

public enum OID : uint
{
    Boss = 0x1505
}

public enum AID : uint
{
    Zoomdoom = 5566,
    UplanderDoom = 3821,
    Sizzlespark = 5615
}

sealed class Zoomdoom(BossModule module) : Components.SimpleAOEs(module, (uint)AID.Zoomdoom, 6f);
sealed class UplanderDoom(BossModule module) : Components.SingleTargetCast(module, (uint)AID.UplanderDoom);
sealed class Sizzlespark(BossModule module) : Components.RaidwideCast(module, (uint)AID.Sizzlespark);

sealed class A7NQuickthinxStates : StateMachineBuilder
{
    public A7NQuickthinxStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Zoomdoom>()
            .ActivateOnEnter<UplanderDoom>()
            .ActivateOnEnter<Sizzlespark>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 138, NameID = 3376)]
public sealed class A7NQuickthinx(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
