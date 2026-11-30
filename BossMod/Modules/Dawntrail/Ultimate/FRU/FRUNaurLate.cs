namespace BossMod.Dawntrail.Ultimate.FRU;

// NAUR role indices: MT, OT, H1, H2, M1, M2, R1, R2. Geometry is arena/boss relative as documented below.
public static class FRUNaurLate
{
    public static int Role(BossModule module, int slot) => GroupAssignmentUnique.DefaultRoles().Resolve(module.Raid).FirstOrDefault(p => p.Item1 == slot, (-1, -1)).Item2;
    public static bool ValidRole(int role) => role is >= 0 and < 8;
    public static int LightParty(int role) => ValidRole(role) ? role & 1 : -1;
    public static int PolarizingOrder(int role) => role switch { 0 or 1 => 0, 4 or 5 => 1, 6 or 7 => 2, 2 or 3 => 3, _ => -1 };
    // Boss facing is +Z. From behind the boss, G1 starts on its left buttcheek (positive relative X).
    public static WDir? PolarizingOffset(int role, int wave, bool aftershock, int forbiddenSide = -1)
    {
        if (!ValidRole(role) || wave is < 0 or > 3)
            return null;
        if (aftershock)
            return new(0, -9);
        var order = PolarizingOrder(role);
        var left = LightParty(role) == 0;
        if (wave > order)
            left = !left;
        // A real resistance-down debuff takes precedence over the expected side.
        if (forbiddenSide >= 0)
            left = forbiddenSide == 1;
        return (wave == order ? 5f : 9f) * (left ? 135f : -135f).Degrees().ToDirection();
    }

    // First tower defines relative south (+Z); G1 DPS take relative NW, G2 relative NE.
    public static int ParadiseTower(int role) => role switch { 2 or 3 => 0, 4 or 6 => 1, 5 or 7 => 2, _ => -1 };
    public static WDir ParadiseTowerOffset(int tower) => 7f * (tower switch { 1 => -120f, 2 => 120f, _ => 0f }).Degrees().ToDirection();
    public static WDir? ParadiseSpot(int role, bool firstResolved, bool ownTowerResolved, bool? darkFirst = null)
    {
        var tower = ParadiseTower(role);
        if (tower < 0)
            return null;
        if (!firstResolved)
            return tower == 0 ? new(0, 7) : darkFirst == null ? null : darkFirst.Value ? new(tower == 1 ? -4.5f : 4.5f, 5.5f) : new(tower == 1 ? -2f : 2f, 3f);
        if (tower == 0 || ownTowerResolved)
            return new(LightParty(role) == 0 ? -3f : 3f, -6f);
        // North edge of the tower avoids the second 240-degree cleave; center is on its edge.
        return ParadiseTowerOffset(tower) + new WDir(0, -1.5f);
    }

    public static WDir Rotate(WDir offset, Angle facing) => offset.X * facing.ToDirection().OrthoL() + offset.Z * facing.ToDirection();

    // CT blue cleanses are W / E / SW / SE. Reject a misplaced puddle instead of guessing by spawn order.
    public static int CleanseLocation(WDir offset)
    {
        if (offset.LengthSq() is < 64 or > 400 || MathF.Abs(offset.X) < 4)
            return -1;
        var angle = MathF.Atan2(offset.Z, MathF.Abs(offset.X)) * 180 / MathF.PI;
        if (MathF.Abs(angle) <= 18)
            return offset.X < 0 ? 0 : 1; // eruption / darkness
        if (angle is >= 28 and <= 65)
            return offset.X < 0 ? 2 : 3; // blizzard / water
        return -1;
    }

    // Relative north points at the rewind corner. G1 left, G2 right; tanks/healers near, ranged/melee far.
    public static WDir? CTSpread(int role, WDir corner)
    {
        if (!ValidRole(role) || corner.LengthSq() < 1)
            return null;
        var north = corner.Normalized();
        var left = north.OrthoL();
        var side = LightParty(role) == 0 ? 1 : -1;
        var (x, z) = role switch { < 2 => (4.25f, 17f), < 4 => (3.5f, 3.5f), < 6 => (10f, -5f), _ => (17f, 0f) };
        var offset = side * x * left + z * north;
        // The crystal stays true north when the rewind corner rotates. Southern rewinds need
        // their far-melee spots pulled inward; rotating the northern diagram verbatim clips it.
        if ((offset - new WDir(0, -14)).LengthSq() < 9f * 9f)
            offset = new(MathF.CopySign(7f, offset.X), -7f);
        return offset;
    }

    public static WDir DarklitSpread(bool tethered, bool east, bool south, bool support)
        => tethered ? new(east ? 6.5f : -6.5f, south ? 7f : -7f) : new(east ? (support ? 14f : 0f) : (support ? -14f : -6.5f), 0);
}
