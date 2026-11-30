namespace BossMod.Dawntrail.Ultimate.FRU;

sealed class P4CrystallizeTime(BossModule module) : BossComponent(module)
{
    public enum Mechanic { None, FangEruption, FangWater, FangDarkness, FangBlizzard, ClawAir, ClawBlizzard }

    public readonly Mechanic[] PlayerMechanics = new Mechanic[PartyState.MaxPartySize];
    public readonly int[] ClawSides = new int[PartyState.MaxPartySize]; // 0 if not assigned (bad config or no claw), +/-1 otherwise for E/W
    public WDir NorthSlowHourglass;
    public BitMask Cleansed;
    private int _numClaws;
    private readonly HashSet<ulong> _clawPlayers = [];

    public Actor? FindPlayerByAssignment(Mechanic mechanic, int side)
    {
        var len = PlayerMechanics.Length;
        for (var i = 0; i < len; ++i)
            if (PlayerMechanics[i] == mechanic && ClawSides[i] == side)
                return Raid[i];
        return null;
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        switch (status.ID)
        {
            case (uint)SID.SpellInWaitingDarkEruption:
                AssignMechanic(actor, Mechanic.FangEruption); // always paired with fang
                break;
            case (uint)SID.SpellInWaitingDarkWater:
                AssignMechanic(actor, Mechanic.FangWater); // always paired with fang
                break;
            case (uint)SID.SpellInWaitingUnholyDarkness:
                AssignMechanic(actor, Mechanic.FangDarkness); // always paired with fang
                break;
            case (uint)SID.SpellInWaitingDarkBlizzard:
                AssignMechanic(actor, Mechanic.FangBlizzard, higherPrio: Mechanic.ClawBlizzard); // paired with either, we'll reassign to claw when reacting to claw buff
                break;
            case (uint)SID.SpellInWaitingDarkAero:
                AssignMechanic(actor, Mechanic.ClawAir); // always paired with claw
                break;
            case (uint)SID.Wyrmfang:
                break; // don't react
            case (uint)SID.Wyrmclaw:
                var duration = (status.ExpireAt - WorldState.CurrentTime).TotalSeconds; // 40s for aero, 17s for claw
                if (duration > 25d)
                    AssignMechanic(actor, Mechanic.ClawAir);
                else
                    AssignMechanic(actor, Mechanic.ClawBlizzard, Mechanic.FangBlizzard);
                if (_clawPlayers.Add(actor.InstanceID) && ++_numClaws == 4)
                    AssignClawSides();
                break;
        }
    }

    public override void OnStatusLose(Actor actor, ref ActorStatus status)
    {
        if (status.ID is (uint)SID.Wyrmclaw or (uint)SID.Wyrmfang)
            Cleansed.Set(Raid.FindSlot(actor.InstanceID));
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.UltimateRelativitySlow && source.PosRot.Z < Arena.Center.Z)
            NorthSlowHourglass = source.Position - Arena.Center;
    }

    private void AssignMechanic(Actor player, Mechanic mechanic, Mechanic lowerPrio = Mechanic.None, Mechanic higherPrio = Mechanic.None)
    {
        var slot = Raid.FindSlot(player.InstanceID);
        if (slot < 0)
            return;
        ref var mech = ref PlayerMechanics[slot];
        if (mech == Mechanic.None || mech == lowerPrio)
            mech = mechanic;
        else if (mech != higherPrio && mech != mechanic)
            ReportError($"Trying to assing {mechanic} to {player} who already has {mech}");
    }

    private void AssignClawSides()
    {
        void assign(int slot, int prio, ref (int slot, int prio) prev)
        {
            if (prev.prio < 0)
            {
                prev = (slot, prio);
            }
            else
            {
                var prevWest = prev.prio < prio;
                ClawSides[prev.slot] = prevWest ? -1 : 1;
                ClawSides[slot] = prevWest ? 1 : -1;
            }
        }
        Span<(int slot, int prio)> prios = [(-1, -1), (-1, -1), (-1, -1), (-1, -1), (-1, -1), (-1, -1), (-1, -1)];
        foreach (var (slot, group) in Service.Config.Get<FRUConfig>().P4CrystallizeTimeAssignments.Resolve(Raid))
            assign(slot, group, ref prios[(int)PlayerMechanics[slot]]);
    }
}
