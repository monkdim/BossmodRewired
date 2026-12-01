namespace BossMod.Shadowbringers.Ultimate.TEA;

// NAUR Living Liquid APT, first boss Protean pair (steps 9-10):
// https://ff14.toolboxgaming.space/?id=725383877116761&preview=1
// Diagram positions are schematic. These destinations preserve its lanes and proximity ordering.
static class P1Naur
{
    public static PartyRolesConfig.Assignment Role(BossModule module, int slot)
    {
        var roles = Service.Config.Get<PartyRolesConfig>().AssignmentsPerSlot(module.WorldState.Party);
        return slot >= 0 && slot < roles.Length && roles[slot] != PartyRolesConfig.Assignment.Unassigned
            && roles.Count(r => r == roles[slot]) == 1 ? roles[slot] : PartyRolesConfig.Assignment.Unassigned;
    }

    public static Angle? RelativeSouth(BossModule module)
    {
        var tornadoes = module.Enemies((uint)OID.LiquidRage).Where(a => !a.IsDeadOrDestroyed).ToArray();
        if (tornadoes.Length != 3)
            return null;
        var average = new WPos(tornadoes.Average(a => a.Position.X), tornadoes.Average(a => a.Position.Z));
        var middle = tornadoes.MinBy(a => a.DistanceToPoint(average))!;
        return middle.Position.InCircle(module.Arena.Center, 1f) ? null : (middle.Position - module.Arena.Center).ToAngle();
    }

    public static string DollInstruction(float hp, float pendingHP, int exhausts, int feedAfter)
        => hp >= 0.25f && pendingHP >= 0.25f ? "Lower HP below 25%; no DoTs"
        : hp >= 0.25f ? "STOP attacking; wait for pending damage before feeding"
        : exhausts < feedAfter ? $"STOP attacking; wait for Exhaust {feedAfter} before feeding"
        : "STOP attacking; feed to Living Liquid, avoid orbs and cleaves";

    public static bool BaitsFirst(PartyRolesConfig.Assignment role)
        => role is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT or PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.M2;

    public static WPos? ProteanSpot(WPos boss, Angle south, PartyRolesConfig.Assignment role, bool second)
    {
        // H1=regen (NW), H2=shield (NE), R1=physical ranged (E), R2=caster (W).
        var degrees = role switch
        {
            PartyRolesConfig.Assignment.MT => 45f,
            PartyRolesConfig.Assignment.OT => -45f,
            PartyRolesConfig.Assignment.M1 => second ? -45f : -100f,
            PartyRolesConfig.Assignment.M2 => second ? 45f : 100f,
            PartyRolesConfig.Assignment.H1 => second ? -140f : -160f,
            PartyRolesConfig.Assignment.H2 => second ? 140f : 160f,
            PartyRolesConfig.Assignment.R1 => second ? 100f : 130f,
            PartyRolesConfig.Assignment.R2 => second ? -100f : -130f,
            _ => float.NaN
        };
        if (float.IsNaN(degrees))
            return null;
        var baiting = BaitsFirst(role) != second;
        // Living Liquid's recorded hitbox radius is 3.5y; 6.25y retains melee range with a small margin.
        var radius = baiting ? 3.5f : second ? 6.25f : 11.5f;
        return boss + (south + degrees.Degrees()).ToDirection() * radius;
    }

    public static bool ClearDestination(BossModule module, int slot, Actor actor, WPos position)
    {
        // Check the destination and a small buffer. The connecting line is not a pathfinding route.
        if (!module.Arena.InBounds(position) || !module.Arena.InBounds(position + (position - module.Arena.Center).Normalized() * 1f))
            return false;
        foreach (var component in module.Components)
        {
            if (component is Components.GenericAOEs aoes)
            {
                foreach (var aoe in aoes.ActiveAOEs(slot, actor))
                    if (aoe.Risky && (aoe.Check(position) || aoe.Check(position + new WDir(1, 0)) || aoe.Check(position - new WDir(1, 0)) || aoe.Check(position + new WDir(0, 1)) || aoe.Check(position - new WDir(0, 1))))
                        return false;
            }
            if (component is Components.GenericBaitAway baits)
                foreach (var bait in baits.CurrentBaits)
                    if (bait.Target != actor && bait.Shape.Check(position, bait.Source.Position, bait.Rotation))
                        return false;
        }
        return true;
    }
}
