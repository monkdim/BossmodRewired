namespace BossMod.RealmReborn.Alliance.A24Xande;

class KnucklePress(BossModule module) : Components.SimpleAOEs(module, (uint)AID.KnucklePress, 10);
class BurningRave1(BossModule module) : Components.SimpleAOEs(module, (uint)AID.BurningRave1, 8);
class BurningRave2(BossModule module) : Components.SimpleAOEs(module, (uint)AID.BurningRave2, 8);
class AncientQuake(BossModule module) : Components.RaidwideCast(module, (uint)AID.AncientQuake);
class AncientQuaga(BossModule module) : Components.RaidwideCast(module, (uint)AID.AncientQuaga)
{
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Active)
            hints.Add(actor.FindStatus((uint)SID.Levitation) == null ? "Get onto a levitation field!" : "Stay on the levitation field!", actor.FindStatus((uint)SID.Levitation) == null);
    }
}
class AuraCannon(BossModule module) : Components.SimpleAOEs(module, (uint)AID.AuraCannon, new AOEShapeRect(60, 5));
class Imperium(BossModule module) : Components.StackWithIcon(module, (uint)IconID.Stackmarker, (uint)AID.Imperium, 6f, 7.1d, 4);

[ModuleInfo(BossModuleInfo.Maturity.Contributed, Contributors = "The Combat Reborn Team", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 102, NameID = 2824)]
public class A24Xande(WorldState ws, Actor primary) : BossModule(ws, primary, new(-400, -200), new ArenaBoundsCircle(35))
{
    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor);
        Arena.Actors(Enemies((uint)OID.StonefallCircle));
        Arena.Actors(Enemies((uint)OID.StarfallCircle));
    }
}
