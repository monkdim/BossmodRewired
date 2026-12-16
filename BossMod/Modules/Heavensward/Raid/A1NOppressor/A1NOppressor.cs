namespace BossMod.Heavensward.Raid.A1NOppressor;

public enum OID : uint
{
    Boss = 0x1162
}

public enum AID : uint
{
    PhotonSpaser = 4376
}

sealed class PhotonSpaser(BossModule module) : Components.SimpleAOEs(module, (uint)AID.PhotonSpaser, new AOEShapeRect(60f, 5f));

sealed class A1NOppressorStates : StateMachineBuilder
{
    public A1NOppressorStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<PhotonSpaser>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 112, NameID = 3747)]
public sealed class A1NOppressor(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
