namespace BossMod.Heavensward.Raid.A8NBruteJustice;

public enum OID : uint
{
    Boss = 0x15DD
}

public enum AID : uint
{
    MegaBeam = 5967,
    LongNeedle = 5972
}

sealed class MegaBeam(BossModule module) : Components.SimpleAOEs(module, (uint)AID.MegaBeam, new AOEShapeRect(70f, 3f));
sealed class LongNeedle(BossModule module) : Components.SimpleAOEs(module, (uint)AID.LongNeedle, 6f);

sealed class A8NBruteJusticeStates : StateMachineBuilder
{
    public A8NBruteJusticeStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<MegaBeam>()
            .ActivateOnEnter<LongNeedle>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 139, NameID = 4708)]
public sealed class A8NBruteJustice(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
