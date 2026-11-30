namespace BossMod.Dawntrail.Ultimate.FRU;

// tethers & general assignments
sealed class P4DarklitDragonsong(BossModule module) : BossComponent(module)
{
    public BitMask Stacks;
    public BitMask TowerSoakers;
    public BitMask AssignS;
    public BitMask AssignE;
    private readonly List<(Actor from, Actor to)> _tethers = [];
    public bool AssignmentsReady;
    public readonly int[] WaterSwapPartner = Enumerable.Repeat(-1, 8).ToArray();

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (!Service.Config.Get<FRUConfig>().NaurP3P5 || !AssignmentsReady)
            return;
        var partner = WaterSwapPartner[slot];
        if (partner >= 0)
            hints.Add($"Water swap with {Raid[partner]?.Name}: take {(AssignS[slot] ? "SOUTH" : "NORTH")}", false);
    }

    public override void AddGlobalHints(Actor actor, GlobalHints hints)
    {
        var southTower = TowerSoakers & AssignS;
        if (southTower.Any())
            hints.Add($"Water in {((southTower & Stacks).Any() ? "S" : "N")} tower");
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var t in _tethers)
            Arena.AddLine(t.from.Position, t.to.Position, Colors.Safe); // TODO: min/max break distance
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        if (status.ID == (uint)SID.SpellInWaitingDarkWater)
        {
            var slot = Raid.FindSlot(actor.InstanceID);
            if (slot is < 0 or >= 8)
                return;
            Stacks[slot] = true;
            if (_tethers.Count == 4 && Service.Config.Get<FRUConfig>().P4NaurDarklit)
                InitAssignments();
        }
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.LightRampantChains)
        {
            var slot = Raid.FindSlot(source.InstanceID);
            var target = WorldState.Actors.Find(tether.Target);
            if (slot is < 0 or >= 8 || target == null || Raid.FindSlot(target.InstanceID) is < 0 or >= 8 || _tethers.Any(t => t.from == source))
                return;
            TowerSoakers[slot] = true;
            _tethers.Add((source, target));
            if (_tethers.Count == 4)
                InitAssignments();
        }
    }

    private void InitAssignments()
    {
        AssignmentsReady = false;
        Array.Fill(WaterSwapPartner, -1);
        if (Service.Config.Get<FRUConfig>().P4NaurDarklit)
        {
            var roles = Enumerable.Repeat(-1, 8).ToArray();
            foreach (var (slot, role) in GroupAssignmentUnique.DefaultRoles().Resolve(Raid))
                if (slot is >= 0 and < 8)
                    roles[slot] = role;
            var positions = FRUNaur.Darklit(roles, Enumerable.Range(0, 8).Select(i => TowerSoakers[i]).ToArray(),
                _tethers.Select(t => (Raid.FindSlot(t.from.InstanceID), Raid.FindSlot(t.to.InstanceID))).ToArray());
            if (positions.Any(p => p < 0))
                return;
            for (var i = 0; i < 8; ++i)
            {
                AssignS[i] = positions[i] >= 2;
                AssignE[i] = (positions[i] & 1) != 0;
            }
            if (Stacks.NumSetBits() == 2 && (AssignS & Stacks).NumSetBits() != 1)
            {
                var flex = (Stacks & ~TowerSoakers).LowestSetBit();
                if (flex is >= 0 and < 8)
                {
                    var partner = Enumerable.Range(0, 8).FirstOrDefault(i => i != flex && !TowerSoakers[i] && AssignE[i] == AssignE[flex], -1);
                    if (partner < 0)
                        return;
                    AssignS.Toggle(flex);
                    AssignS.Toggle(partner);
                    WaterSwapPartner[flex] = partner;
                    WaterSwapPartner[partner] = flex;
                }
            }
            AssignmentsReady = Stacks.NumSetBits() == 2;
            return;
        }
        Span<int> ccwOrderSlots = [-1, -1, -1, -1, -1, -1, -1, -1];
        int[] playerPrios = [-1, -1, -1, -1, -1, -1, -1, -1];
        foreach (var (slot, group) in Service.Config.Get<FRUConfig>().P4DarklitDragonsongAssignments.Resolve(Raid))
        {
            ccwOrderSlots[group] = slot;
            playerPrios[slot] = group;
        }
        if (ccwOrderSlots.Contains(-1))
            return; // assignments are not valid, bail

        // find the anchor (tethered player with lowest prio), players tethered to him on both sides will take S tower
        var anchorSlot = TowerSoakers.SetBits().MinBy(i => playerPrios[i]);
        var anchorPlayer = Raid[anchorSlot];
        foreach (var t in _tethers)
        {
            if (t.from == anchorPlayer)
                AssignS[Raid.FindSlot(t.to.InstanceID)] = true;
            else if (t.to == anchorPlayer)
                AssignS[Raid.FindSlot(t.from.InstanceID)] = true;
        }

        // E/W assignments for tower soakers
        AssignE.Set(SelectEastTowerSoaker(TowerSoakers & AssignS, playerPrios));
        AssignE.Set(SelectEastTowerSoaker(TowerSoakers & ~AssignS, playerPrios));

        // assignments for baiters in prio order
        var numAssigned = 0;
        foreach (var slot in ccwOrderSlots)
        {
            if (!TowerSoakers[slot])
            {
                // first and last go N, last two go E
                AssignS[slot] = numAssigned is 1 or 2;
                AssignE[slot] = numAssigned >= 2;
                ++numAssigned;
            }
        }

        // finally, if both stacks are on the same N/S side, bait needs to swap with other bait on same E/W side
        if ((AssignS & Stacks).NumSetBits() != 1)
        {
            var flexStack = Stacks & ~TowerSoakers; // mask containing one set bit, corresponding to non-soaker stack - he will need to flex
            var flexE = AssignE[flexStack.LowestSetBit()];
            var flexMask = (AssignE ^ new BitMask(flexE ? 0u : 0xFF)) & ~TowerSoakers; // mask containing both flexers
            if (flexStack.NumSetBits() != 1 || flexMask.NumSetBits() != 2 || (flexStack & flexMask) != flexStack)
                ReportError("Some error with swap logic, investigate");
            AssignS ^= flexMask;
        }
    }

    private int SelectEastTowerSoaker(BitMask soakers, ReadOnlySpan<int> prios)
    {
        if (soakers.NumSetBits() != 2)
            return -1;
        var s1 = soakers.LowestSetBit();
        var s2 = soakers.HighestSetBit();
        var p1 = prios[s1];
        var p2 = prios[s2];
        return p1 < 4 && p2 < 4 ? (p1 < p2 ? s1 : s2) // both 'western' (one is anchor) - lower (more cw) is east
            : p1 >= 4 && p2 >= 4 ? (p1 > p2 ? s1 : s2) // both 'eastern' (neither is anchor) - higher (more cw) is east
            : p1 < 4 ? s2 : s1; // whoever is more eastern
    }
}
