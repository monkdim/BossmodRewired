namespace BossMod.Dawntrail.Savage.M12S2Lindwurm;

class Replication2ManaBurst : Components.UniformStackSpread
{
    public int NumCasts;
    private readonly Replication2Staging _staging;
    private readonly DateTime _activation;

    public Replication2ManaBurst(BossModule module)
        : base(module, 0, 20, includeDeadTargets: true)
    {
        _staging = module.FindComponent<Replication2Staging>()!;
        _activation = WorldState.FutureTime(8);
        Update();
    }

    public override void Update()
    {
        if (NumCasts > 0)
            return;
        Spreads.Clear();
        Actor? farthest = null;
        var farthestDistance = -1f;
        foreach (var (slot, player) in Raid.WithSlot())
        {
            if (player.IsDead)
                continue;
            if (_staging.WurmsBySlot[slot]?.AssignedRole.IsDefam == true)
                AddSpread(player, _activation);
            var distance = (player.Position - Module.PrimaryActor.Position).LengthSq();
            if (distance > farthestDistance)
            {
                farthest = player;
                farthestDistance = distance;
            }
        }
        if (farthest != null && !Spreads.Any(s => s.Target == farthest))
            AddSpread(farthest, _activation);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (Service.Config.Get<M12S2LindwurmConfig>().Rep2Strategy == Replication2Strategy.BananaCodex)
            return;

        var clone = _staging.WurmsBySlot[pcSlot];
        if (clone == null)
            return;

        var role = clone.AssignedRole;

        // Only show hints for players with no tether (Boss role) and defamation players
        if (!role.IsDefam)
            return;

        // Calculate safe spread positions for no-tether and defamation players
        var config = Service.Config.Get<M12S2LindwurmConfig>();
        var eff = config.GetReplication2();

        // Boss tether players go to relative north (DN) or west (BC)
        var bossCardinal = eff.RelativeNorth.Angle;

        WPos targetPos;

        if (role == Replication2Role.Defam1)
        {
            // Defam1 at -100 degrees from boss position
            var defamAngle = (bossCardinal - 100.Degrees()).Normalized();
            targetPos = Module.Center + 19f * defamAngle.ToDirection();
        }
        else if (role == Replication2Role.Defam2)
        {
            // Defam2 at +100 degrees from boss position
            var defamAngle = (bossCardinal + 100.Degrees()).Normalized();
            targetPos = Module.Center + 19f * defamAngle.ToDirection();
        }
        else // None
        {
            // None at opposite side from boss position (180 degrees)
            var noneAngle = (bossCardinal + 180.Degrees()).Normalized();
            targetPos = Module.Center + 19f * noneAngle.ToDirection();
        }

        // Draw positioning hint
        var isInPosition = pc.Position.InCircle(targetPos, 2f);
        Arena.ZoneCircleOutline(targetPos, 1f, isInPosition ? Colors.Safe : Colors.Vulnerable);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID != (uint)AID.ManaBurstAOE)
            return;

        // find closest spread target to explosion location
        var spreads = CollectionsMarshal.AsSpan(Spreads);
        var count = spreads.Length;

        var bestIndex = -1;
        var bestDist = float.MaxValue;
        var targetPos = spell.TargetXZ;

        for (var i = 0; i < count; ++i)
        {
            ref var spread = ref spreads[i];
            var dist = (spread.Target.Position - targetPos).LengthSq();
            if (dist < bestDist)
            {
                bestDist = dist;
                bestIndex = i;
            }
        }

        if (bestIndex >= 0)
            Spreads.RemoveAt(bestIndex);

        ++NumCasts;
    }
}
