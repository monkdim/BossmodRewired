namespace BossMod.Shadowbringers.Raid.E2NVoidwalker;

public enum OID : uint
{
    Boss = 0x290C
}

public enum AID : uint
{
    Entropy = 15981,
    DoomvoidGuillotine = 15931,
    DoomvoidSlicer = 15932
}

sealed class Entropy(BossModule module) : Components.RaidwideCast(module, (uint)AID.Entropy);
sealed class DoomvoidGuillotine(BossModule module) : Components.SimpleAOEs(module, (uint)AID.DoomvoidGuillotine, new AOEShapeRect(50f, 5f, 0f));
sealed class DoomvoidSlicer(BossModule module) : Components.CastHint(module, (uint)AID.DoomvoidSlicer, "Doomvoid Slicer - get under the boss", true);

sealed class E2NVoidwalkerStates : StateMachineBuilder
{
    public E2NVoidwalkerStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Entropy>()
            .ActivateOnEnter<DoomvoidGuillotine>()
            .ActivateOnEnter<DoomvoidSlicer>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 684, NameID = 8382)]
public sealed class E2NVoidwalker(WorldState ws, Actor primary) : SimpleBossModule(ws, primary);
