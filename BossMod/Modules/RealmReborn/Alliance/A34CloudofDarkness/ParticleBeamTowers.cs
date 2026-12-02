namespace BossMod.RealmReborn.Alliance.A34CloudofDarkness;

// The floor objects appear 9.63-10.06s before all 99 captured tower resolutions.
class ParticleBeamTowers(BossModule module) : Components.GenericTowers(module)
{
    private readonly List<Tower> _personal = [];

    public override ReadOnlySpan<Tower> ActiveTowers(int slot, Actor actor)
    {
        _personal.Clear();
        foreach (var tower in Towers)
        {
            // One person is sufficient. Keep the player's own stack visible, but do not send
            // everyone to an already covered tower while another tower is empty.
            if (tower.IsInside(actor) || tower.NumInside(Module) < tower.MinSoakers)
                _personal.Add(tower);
        }
        return CollectionsMarshal.AsSpan(_personal);
    }

    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID == (uint)OID.Actor1e974e && !Towers.Any(t => t.ActorID == actor.InstanceID))
            Towers.Add(new(actor.Position, 5f, 1, 24, activation: WorldState.FutureTime(9.85d), actorID: actor.InstanceID));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.ParticleBeam1 or (uint)AID.ParticleBeam3)
        {
            // Failed towers use a raidwide action, but the helper remains at the tower.
            Towers.RemoveAll(t => t.Position.AlmostEqual(caster.Position, 1f));
            ++NumCasts;
        }
    }

    public override void OnActorDestroyed(Actor actor) => Towers.RemoveAll(t => t.ActorID == actor.InstanceID);
}

class CloudAdds(BossModule module) : Components.AddsMulti(module, [(uint)OID.DarkCloud, (uint)OID.DarkStorm, (uint)OID.HyperchargedCloud], 1)
{
    public override void AddGlobalHints(Actor actor, GlobalHints hints)
    {
        var adds = ActiveActors;
        if (adds.Any(a => a.OID is (uint)OID.DarkCloud or (uint)OID.DarkStorm))
            hints.Add("Kill the approaching clouds before they reach the boss!");
        if (adds.Any(a => a.OID == (uint)OID.HyperchargedCloud))
            hints.Add("Destroy the Hypercharged Clouds before Particle Beam!");
    }
}
