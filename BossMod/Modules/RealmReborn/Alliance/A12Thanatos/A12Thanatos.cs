namespace BossMod.RealmReborn.Alliance.A12Thanatos;

class BlackCloud(BossModule module) : Components.SimpleAOEs(module, (uint)AID.BlackCloud, 6);
class Cloudscourge(BossModule module) : Components.SimpleAOEs(module, (uint)AID.Cloudscourge, 6);
class VoidFireII(BossModule module) : Components.SimpleAOEs(module, (uint)AID.VoidFireII, 5);
// Captured hits reach 59 degrees and 10.4y; game range is 8y plus the boss radius.
class CrepusculeBlade(BossModule module) : Components.SimpleAOEs(module, (uint)AID.CrepusculeBlade, new AOEShapeCone(11f, 60f.Degrees()));
class AstralRealignment(BossModule module) : BossComponent(module)
{
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (!actor.IsDead)
            hints.Add(actor.FindStatus((uint)SID.AstralRealignment) != null ? "Astral Realignment: attack Thanatos!" : "Protect the magic pots — defeat the adds!", false);
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, Contributors = "The Combat Reborn Team", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 92, NameID = 710)]
public class A12Thanatos(WorldState ws, Actor primary) : BossModule(ws, primary, new(440, 280), new ArenaBoundsCircle(30))
{
    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor);
        Arena.Actors(Enemies((uint)OID.MagicPot), Colors.Object);
        Arena.Actors(Enemies((uint)OID.Nemesis));
        Arena.Actors(Enemies((uint)OID.Sandman));
    }
}
