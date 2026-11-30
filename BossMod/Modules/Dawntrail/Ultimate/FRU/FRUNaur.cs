namespace BossMod.Dawntrail.Ultimate.FRU;

// Assignment rules from the P1/P2 presentations at https://naurffxiv.com/ultimate/fru.
public static class FRUNaur
{
    public static bool ValidOrder(int[] order) => order.Length == 8 && order.Order().SequenceEqual(Enumerable.Range(0, 8));

    public static int[] FixedTethers(int[] order, int north, int south)
    {
        var result = new int[8];
        if (!ValidOrder(order) || north is < 0 or >= 8 || south is < 0 or >= 8 || north == south)
            return result;
        for (var i = 0; i < 8; ++i)
            result[i] = order[i] < 4 ? -1 : 1;
        result[north] = -1;
        result[south] = 1;
        var northCount = result.Count(g => g < 0);
        if (northCount != 4)
        {
            var crowded = northCount > 4 ? -1 : 1;
            var flex = Enumerable.Range(0, 8).Where(i => i != north && i != south && result[i] == crowded).MinBy(i => order[i] & 3);
            result[flex] = -crowded;
        }
        return result;
    }

    // NW, N, NE, SE, S, SW; -1 = puddle, -2 = invalid/incomplete evidence.
    public static int[] LightRampantTowers(int[] order, int puddleA, int puddleB)
    {
        var result = Enumerable.Repeat(-2, 8).ToArray();
        if (!ValidOrder(order) || puddleA is < 0 or >= 8 || puddleB is < 0 or >= 8 || puddleA == puddleB)
            return result;
        var conga = Enumerable.Range(0, 8).Where(i => i != puddleA && i != puddleB).OrderBy(i => order[i]).ToArray();
        var south = Array.FindIndex(conga, i => order[i] >= 4);
        if (south == 2)
        {
            (conga[2], conga[1]) = (conga[1], conga[2]);
            (conga[1], conga[0]) = (conga[0], conga[1]);
        }
        else if (south == 4)
        {
            (conga[3], conga[4]) = (conga[4], conga[3]);
            (conga[4], conga[5]) = (conga[5], conga[4]);
        }
        (conga[3], conga[5]) = (conga[5], conga[3]);
        (conga[0], conga[2]) = (conga[2], conga[0]);
        (conga[1], conga[4]) = (conga[4], conga[1]);
        for (var i = 0; i < 6; ++i)
            result[conga[i]] = i;
        result[puddleA] = result[puddleB] = -1;
        return result;
    }

    public static int PuddleSide(int priority, int partnerPriority) => (priority & 3) == (partnerPriority & 3)
        ? priority < 4 ? 1 : -1 : (priority & 3) < (partnerPriority & 3) ? -1 : 1;

    public static (float x, float z) PuddleSpot(int side, int dropped) => dropped switch
    {
        0 => (side * 18f, 0),
        1 => (side * 11.5f, 0),
        2 => (side * 5f, 0),
        3 => (side * 5f, side * 6.5f),
        4 => (side * 5f, side * 13f),
        _ => (0, side * 18f)
    };

    public static string TowerName(int index) => index switch { 0 => "NW", 1 => "N", 2 => "NE", 3 => "SE", 4 => "S", 5 => "SW", _ => "?" };

    // Role-indexed result: NW=0, NE=1, SW=2, SE=3. Waters subsequently swap vertically.
    public static int[] Darklit(int[] roles, bool[] tethered, (int from, int to)[] links)
    {
        var result = Enumerable.Repeat(-1, 8).ToArray();
        if (!ValidOrder(roles) || tethered.Length != 8 || tethered.Count(v => v) != 4 || links.Length != 4)
            return result;
        var healer = Array.FindIndex(roles, r => r is 2 or 3 && tethered[Array.IndexOf(roles, r)]);
        var tank = Array.FindIndex(roles, r => r < 2 && tethered[Array.IndexOf(roles, r)]);
        var dps = Enumerable.Range(0, 8).Where(i => roles[i] >= 4 && tethered[i]).ToArray();
        if (healer < 0 || tank < 0 || dps.Length != 2 || links.Any(l => l.from is < 0 or >= 8 || l.to is < 0 or >= 8 || !tethered[l.from] || !tethered[l.to]))
            return result;
        var adjacent = links.Where(l => l.from == healer || l.to == healer).Select(l => l.from == healer ? l.to : l.from).Distinct().ToArray();
        if (adjacent.Length != 2)
            return result;
        result[healer] = 0;
        result[tank] = 1;
        AssignDPS(dps);
        var opposite = Enumerable.Range(0, 8).SingleOrDefault(i => tethered[i] && i != healer && !adjacent.Contains(i), -1);
        if (opposite < 0)
            return Enumerable.Repeat(-1, 8).ToArray();
        if (opposite != tank)
            (result[tank], result[opposite]) = (result[opposite], result[tank]);
        foreach (var i in Enumerable.Range(0, 8).Where(i => !tethered[i] && roles[i] < 4))
            result[i] = roles[i] < 2 ? 1 : 0;
        AssignDPS(Enumerable.Range(0, 8).Where(i => !tethered[i] && roles[i] >= 4).ToArray());
        return result;

        void AssignDPS(int[] slots)
        {
            foreach (var i in slots)
                result[i] = roles[i] < 6 ? 3 : 2;
            if (slots.Length == 2 && result[slots[0]] == result[slots[1]])
            {
                var adjust = slots.MinBy(i => roles[i]); // G1 adjusts when both are melee or both ranged.
                result[adjust] ^= 1;
            }
        }
    }
}
