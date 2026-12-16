namespace BossMod.Heavensward.Raid.A8NOnslaughter;

public enum OID : uint
{
    Boss = 0x15D4
}

public enum AID : uint
{
    MegaBeam = 5938,
    PerpetualRay = 5936
}

sealed class MegaBeam(BossModule module) : Components.SimpleAOEs(module, (uint)AID.MegaBeam, new AOEShapeRect(70f, 3f));
sealed class PerpetualRay(BossModule module) : Components.SingleTargetCast(module, (uint)AID.PerpetualRay);

sealed class A8NOnslaughterStates : StateMachineBuilder
{
    public A8NOnslaughterStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<MegaBeam>()
            .ActivateOnEnter<PerpetualRay>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 139, NameID = 4707)]
public sealed class A8NOnslaughter(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
