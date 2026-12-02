namespace BossMod.RealmReborn.Alliance.A34CloudofDarkness;

class ZeroFormParticleBeam(BossModule module) : Components.SimpleAOEs(module, (uint)AID.ZeroFormParticleBeam, new AOEShapeRect(74, 12));
class ParticleBeam2(BossModule module) : Components.RaidwideCast(module, (uint)AID.ParticleBeam2);

class FeintParticleBeam(BossModule module) : Components.StandardChasingAOEs(module, 8f, (uint)AID.FeintParticleBeam1, (uint)AID.FeintParticleBeam2, 3f, 0.533d, 17, true, (uint)IconID.FeintParticleBeam)
{
    private static readonly AOEShapeCircle followup = new(3f);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action.ID == (uint)AID.FeintParticleBeam1)
        {
            // Captures show a pause after the large first blast, then sixteen smaller steps.
            foreach (var chaser in Chasers)
            {
                chaser.Shape = followup;
                chaser.NextActivation = WorldState.FutureTime(3.17d);
            }
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (Targets.Contains(actor) || IsChaserTarget(actor))
            hints.Add("Keep moving — lead the chasing blasts away from the raid!");
    }
}

[ModuleInfo(BossModuleInfo.Maturity.Contributed, Contributors = "The Combat Reborn Team", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 111, NameID = 3240)]
public class A34CloudofDarkness(WorldState ws, Actor primary) : BossModule(ws, primary, new(-300, -400), new ArenaBoundsCircle(30))
{
    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor);
        Arena.Actors(Enemies((uint)OID.DarkCloud));
        Arena.Actors(Enemies((uint)OID.DarkStorm));
        Arena.Actors(Enemies((uint)OID.HyperchargedCloud));
    }
}
