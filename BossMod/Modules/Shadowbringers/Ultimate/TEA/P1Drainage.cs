namespace BossMod.Shadowbringers.Ultimate.TEA;

sealed class P1Drainage(BossModule module) : Components.TankbusterTether(module, (uint)AID.DrainageP1, (uint)TetherID.Drainage, 6f)
{
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.IsDead || _tethers.Count == 0)
            return;
        var own = _tethers.Count(t => t.Player == actor);
        if (actor.Role == Role.Tank)
        {
            if (own > 1)
                hints.Add("Drainage: TWO tethers - pass one to the other tank!");
            else if (own == 1)
                hints.Add("Drainage: mitigate; keep your 6y circle away from the party", false);
            else if (_tethers.Any(t => t.Player.Role != Role.Tank || _tethers.Count(o => o.Player == t.Player) > 1))
                hints.Add("Drainage: take ONE tether!");
            if (own > 0 && Raid.WithoutSlot(false, true, true).Any(p => p != actor && p.Position.InCircle(actor.Position, 6f)))
                hints.Add("Drainage: your circle is clipping someone - separate!");
        }
        else if (own > 0)
            hints.Add("Drainage: let a tank intercept your tether!");
        if (_tethers.Any(t => t.Player != actor && actor.Position.InCircle(t.Player.Position, 6f)))
            hints.Add("Drainage: move out of the marked player's circle!");
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        // All circles follow the actual tether holder, including a non-tank or a transferred tether.
        foreach (var (player, enemy) in _tethers)
        {
            Arena.AddLine(enemy.Position, player.Position, player.Role == Role.Tank ? Colors.Safe : Colors.Danger);
            Arena.ZoneCircleOutline(player.Position, 6f, Colors.Danger);
        }
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID != TID)
            return;
        var target = WorldState.Actors.Find(tether.Target);
        if (target == null || (Raid.FindSlot(source.InstanceID) < 0 && Raid.FindSlot(target.InstanceID) < 0))
            return;
        var enemy = Raid.FindSlot(source.InstanceID) >= 0 ? target : source;
        _tethers.RemoveAll(t => t.Enemy == enemy);
        base.OnTethered(source, tether);
        RebuildMask();
    }

    public override void OnUntethered(Actor source, in ActorTetherInfo tether)
    {
        base.OnUntethered(source, tether);
        RebuildMask();
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action.ID == WatchedAction)
        {
            _tethers.RemoveAll(t => t.Enemy == caster);
            RebuildMask();
        }
    }

    private void RebuildMask()
    {
        _tetheredPlayers = default;
        foreach (var (player, _) in _tethers)
            if (Raid.FindSlot(player.InstanceID) is >= 0 and < 8 and var slot)
                _tetheredPlayers[slot] = true;
    }
}
