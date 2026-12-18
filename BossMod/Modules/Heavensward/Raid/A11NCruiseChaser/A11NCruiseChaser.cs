namespace BossMod.Heavensward.Raid.A11NCruiseChaser;

public enum OID : uint
{
    Boss = 0x17A5
}

public enum AID : uint
{
    Darkness = 6681,
    SelfDetonate = 6829,
    Plummet = 6727,
    AssaultCannon = 6748,
    BlasstyCharge = 6751,
    GA100 = 6745
}

sealed class Darkness(BossModule module) : Components.RaidwideCast(module, (uint)AID.Darkness);
sealed class SelfDetonate(BossModule module) : Components.RaidwideCast(module, (uint)AID.SelfDetonate);
sealed class Plummet(BossModule module) : Components.SimpleAOEs(module, (uint)AID.Plummet, 5f);
sealed class AssaultCannon(BossModule module) : Components.SimpleAOEs(module, (uint)AID.AssaultCannon, new AOEShapeRect(45f, 1f, 0f));
sealed class BlasstyCharge(BossModule module) : Components.SimpleAOEs(module, (uint)AID.BlasstyCharge, new AOEShapeRect(50f, 5f, 0f));
sealed class GA100(BossModule module) : Components.CastHint(module, (uint)AID.GA100, "GA-100 - marked player out, everyone else move away from them", true);

sealed class A11NCruiseChaserStates : StateMachineBuilder
{
    public A11NCruiseChaserStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Darkness>()
            .ActivateOnEnter<SelfDetonate>()
            .ActivateOnEnter<Plummet>()
            .ActivateOnEnter<AssaultCannon>()
            .ActivateOnEnter<BlasstyCharge>()
            .ActivateOnEnter<GA100>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 188, NameID = 5186)]
public sealed class A11NCruiseChaser(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
