namespace BossMod.Heavensward.Raid.A8NVortexer;

public enum OID : uint
{
    Boss = 0x15DA
}

public enum AID : uint
{
    EarthMissile = 5957,
    SuperCyclone = 5959
}

sealed class EarthMissile(BossModule module) : Components.SimpleAOEs(module, (uint)AID.EarthMissile, 5f);
sealed class SuperCyclone(BossModule module) : Components.RaidwideCast(module, (uint)AID.SuperCyclone);

sealed class A8NVortexerStates : StateMachineBuilder
{
    public A8NVortexerStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<EarthMissile>()
            .ActivateOnEnter<SuperCyclone>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 139, NameID = 4706)]
public sealed class A8NVortexer(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
