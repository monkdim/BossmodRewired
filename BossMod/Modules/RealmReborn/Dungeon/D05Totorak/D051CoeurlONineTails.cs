// Adapted from awgil/ffxiv_bossmod, b11e23cf (BossMod.Modules/RealmReborn/Dungeon/D05Totorak/D051CoeurlONineTails.cs).
namespace BossMod.RealmReborn.Dungeon.D05Totorak.D051CoeurlONineTails;

public enum OID : uint
{
    Boss = 0x10E, // R1.600, x2
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target
    AcidMist = 1014, // Boss->self, no cast, range 6+R circle
}

public enum SID : uint
{
    Poison = 2089, // Boss->player, extra=0x0, 15s, from Acid Mist
}

sealed class AcidMist(BossModule module) : BossComponent(module)
{
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.FindStatus((uint)SID.Poison) is { } poison && poison.SourceID == Module.PrimaryActor.InstanceID)
            hints.Add("Acid Mist poison active", false);
    }
}

class D051CoeurlONineTailsStates : StateMachineBuilder
{
    public D051CoeurlONineTailsStates(BossModule module) : base(module)
    {
        TrivialPhase().ActivateOnEnter<AcidMist>();
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 1, NameID = 442)]
public class D051CoeurlONineTails(WorldState ws, Actor primary) : BossModule(ws, primary, Room(primary).Center, Room(primary).Bounds)
{
    private static readonly WPos NorthCenter = new(-112.2f, 112.7f);
    private static readonly ArenaBoundsCustom NorthRoom = new([new PolygonCustom([NorthCenter + new WDir(2.84f, -13.97f), NorthCenter + new WDir(4.7f, -14.29f), NorthCenter + new WDir(4.7f, -12.68f), NorthCenter + new WDir(6.17f, -11.46f), NorthCenter + new WDir(6.43f, -9.13f), NorthCenter + new WDir(6.72f, -8.7f), NorthCenter + new WDir(8.07f, -8.7f), NorthCenter + new WDir(10.36f, -7.55f), NorthCenter + new WDir(10.61f, -6.76f), NorthCenter + new WDir(12.11f, -5.7f), NorthCenter + new WDir(13.51f, -5.7f), NorthCenter + new WDir(13.76f, -5.2f), NorthCenter + new WDir(14.5f, -5.2f), NorthCenter + new WDir(14.93f, 4.26f), NorthCenter + new WDir(13.9f, 5.29f), NorthCenter + new WDir(13.38f, 7.39f), NorthCenter + new WDir(9.51f, 9.45f), NorthCenter + new WDir(6.74f, 12.73f), NorthCenter + new WDir(5.61f, 13.11f), NorthCenter + new WDir(4.59f, 12.34f), NorthCenter + new WDir(4.01f, 12.49f), NorthCenter + new WDir(2.2f, 15.2f), NorthCenter + new WDir(2.2f, 11.75f), NorthCenter + new WDir(1.75f, 11.3f), NorthCenter + new WDir(1.23f, 11.3f), NorthCenter + new WDir(1.25f, 11.43f), NorthCenter + new WDir(-0.01f, 11.74f), NorthCenter + new WDir(-0.52f, 12.43f), NorthCenter + new WDir(-0.19f, 15.17f), NorthCenter + new WDir(-2.3f, 14.11f), NorthCenter + new WDir(-2.3f, 12.69f), NorthCenter + new WDir(-2.74f, 12.58f), NorthCenter + new WDir(-2.5f, 14.04f), NorthCenter + new WDir(-3.89f, 14.96f), NorthCenter + new WDir(-8.12f, 9.93f), NorthCenter + new WDir(-9.75f, 8.76f), NorthCenter + new WDir(-12.39f, 8.24f), NorthCenter + new WDir(-14.19f, 4.62f), NorthCenter + new WDir(-14.97f, 4.05f), NorthCenter + new WDir(-14.53f, -5.7f), NorthCenter + new WDir(-13.05f, -7.39f), NorthCenter + new WDir(-13.05f, -8.37f), NorthCenter + new WDir(-11.43f, -10.53f), NorthCenter + new WDir(-9.56f, -12.4f), NorthCenter + new WDir(-7.53f, -12.91f), NorthCenter + new WDir(-5.34f, -14.83f), NorthCenter + new WDir(-4.39f, -14.2f), NorthCenter + new WDir(-2.07f, -14.2f), NorthCenter + new WDir(-1.58f, -14.92f), NorthCenter + new WDir(1.36f, -15.22f)])]);
    private static readonly WPos SouthCenter = new(-80.9f, -48f);
    private static readonly ArenaBoundsCustom SouthRoom = new([new PolygonCustom([SouthCenter + new WDir(0.71f, -14.29f), SouthCenter + new WDir(2.31f, -14.53f), SouthCenter + new WDir(6.1f, -11.23f), SouthCenter + new WDir(8.71f, -11.01f), SouthCenter + new WDir(9.5f, -12.56f), SouthCenter + new WDir(12.61f, -9.75f), SouthCenter + new WDir(12.86f, -8.2f), SouthCenter + new WDir(13.79f, -6.98f), SouthCenter + new WDir(12.4f, -5.32f), SouthCenter + new WDir(12.4f, -4.19f), SouthCenter + new WDir(12.9f, 4.2f), SouthCenter + new WDir(12.9f, 5.31f), SouthCenter + new WDir(11.9f, 5.81f), SouthCenter + new WDir(11.9f, 7.06f), SouthCenter + new WDir(11.4f, 7.31f), SouthCenter + new WDir(11.4f, 8.04f), SouthCenter + new WDir(12.19f, 8.83f), SouthCenter + new WDir(11.86f, 10.75f), SouthCenter + new WDir(9.14f, 13.21f), SouthCenter + new WDir(6.95f, 13.69f), SouthCenter + new WDir(5.68f, 15.75f), SouthCenter + new WDir(-4.1f, 15.75f), SouthCenter + new WDir(-4.1f, 14.7f), SouthCenter + new WDir(-5.08f, 13.71f), SouthCenter + new WDir(-7.04f, 13.39f), SouthCenter + new WDir(-6.24f, 11.39f), SouthCenter + new WDir(-5.81f, 11.17f), SouthCenter + new WDir(-5.63f, 9.74f), SouthCenter + new WDir(-7.05f, 8.8f), SouthCenter + new WDir(-7.27f, 7.66f), SouthCenter + new WDir(-8.42f, 7.37f), SouthCenter + new WDir(-8.16f, 5.83f), SouthCenter + new WDir(-9.09f, 6.02f), SouthCenter + new WDir(-10.7f, 5.55f), SouthCenter + new WDir(-10.85f, 5.7f), SouthCenter + new WDir(-10.85f, 6.94f), SouthCenter + new WDir(-12.37f, 6.44f), SouthCenter + new WDir(-13.83f, 4.96f), SouthCenter + new WDir(-13.58f, -4.98f), SouthCenter + new WDir(-11.41f, -7.4f), SouthCenter + new WDir(-9.92f, -8.14f), SouthCenter + new WDir(-8.57f, -9.96f), SouthCenter + new WDir(-8.04f, -12.34f), SouthCenter + new WDir(-4.92f, -13.89f), SouthCenter + new WDir(-3.9f, -15.26f), SouthCenter + new WDir(-2.9f, -14.25f), SouthCenter + new WDir(-1.78f, -14.25f), SouthCenter + new WDir(0.11f, -15.82f)])]);

    private static (WPos Center, ArenaBoundsCustom Bounds) Room(Actor primary) => primary.Position.Z > 30 ? (NorthRoom.Center, NorthRoom) : (SouthRoom.Center, SouthRoom);
}
