namespace BossMod.Heavensward.Raid.A5NHummelfaust;

public enum OID : uint
{
    Boss = 0x150F
}

public enum AID : uint
{
    PanzerVor = 5611
}

sealed class PanzerVor(BossModule module) : Components.RaidwideCast(module, (uint)AID.PanzerVor);

sealed class A5NHummelfaustStates : StateMachineBuilder
{
    public A5NHummelfaustStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<PanzerVor>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 136, NameID = 4709)]
public sealed class A5NHummelfaust(WorldState ws, Actor primary) : SimpleBossModule(ws, primary)
{
    // The opening raidwide begins before Hummelfaust becomes targetable.
    private bool OpeningCast => PrimaryActor.CastInfo?.Action.ID == (uint)AID.PanzerVor;
    protected override bool CheckPull() => OpeningCast || base.CheckPull();
    public override bool CheckReset() => !OpeningCast && base.CheckReset();
}
