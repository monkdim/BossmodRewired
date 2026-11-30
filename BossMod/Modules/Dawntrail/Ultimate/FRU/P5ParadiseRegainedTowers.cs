namespace BossMod.Dawntrail.Ultimate.FRU;

sealed class P5ParadiseRegainedTowers(BossModule module) : Components.GenericTowers(module, (uint)AID.WingsDarkAndLightExplosion)
{
    private WDir _south;
    private bool? _darkFirst;
    private readonly HashSet<byte> _seen = [];
    private readonly HashSet<int> _resolved = [];
    public bool FirstResolved => _resolved.Contains(0);

    public WPos? PersonalSpot(int slot)
    {
        if (!Service.Config.Get<FRUConfig>().NaurP3P5 || _south == default || NumCasts >= 3 || Raid[slot] is not { IsDead: false })
            return null;
        var role = FRUNaurLate.Role(Module, slot);
        var offset = FRUNaurLate.ParadiseSpot(role, FirstResolved, _resolved.Contains(FRUNaurLate.ParadiseTower(role)), _darkFirst);
        return offset is { } off ? Arena.Center + FRUNaurLate.Rotate(off, Angle.FromDirection(_south)) : null;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (PersonalSpot(slot) == null)
            return;
        var tower = FRUNaurLate.ParadiseTower(FRUNaurLate.Role(Module, slot));
        hints.Add(!FirstResolved ? tower == 0 ? "Healers: soak FIRST tower (relative south)" : $"DPS {(_darkFirst == true ? "OUT beside" : "IN, clear of")} first tower; then take {(tower == 1 ? "LEFT" : "RIGHT")} tower"
            : _resolved.Contains(tower) ? "Tower done: regroup relative NORTH" : $"Soak {(tower == 1 ? "LEFT" : "RIGHT")} tower, on its NORTH edge", false);
    }

    public override void DrawArenaForeground(int slot, Actor actor)
    {
        base.DrawArenaForeground(slot, actor);
        if (PersonalSpot(slot) is { } spot)
            Arena.ZoneCircleOutline(spot, 0.7f, Colors.Safe);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID is (uint)AID.WingsDarkAndLightDL or (uint)AID.WingsDarkAndLightLD)
            _darkFirst = spell.Action.ID == (uint)AID.WingsDarkAndLightDL;
    }

    private int TowerIndex(WPos position)
    {
        var relative = (Angle.FromDirection(position - Arena.Center) - Angle.FromDirection(_south)).Normalized().Deg;
        return MathF.Abs(relative) < 60 ? 0 : relative < 0 ? 1 : 2;
    }

    public override void OnMapEffect(byte index, uint state)
    {
        if (index is >= 51 and <= 53 && state == 0x00020001u && _seen.Add(index))
        {
            var dir = index switch
            {
                51 => -120f.Degrees(),
                52 => 120f.Degrees(),
                _ => default
            };
            var position = Arena.Center + 7f * dir.ToDirection();
            if (_south == default)
                _south = position - Arena.Center;
            var forbidden = Raid.WithSlot(true, true, true).WhereActor(p => p.Role == Role.Tank).Mask();
            if (Service.Config.Get<FRUConfig>().NaurP3P5 && GroupAssignmentUnique.DefaultRoles().Resolve(Raid).Count == 8)
                foreach (var (slot, role) in GroupAssignmentUnique.DefaultRoles().Resolve(Raid))
                    forbidden[slot] = FRUNaurLate.ParadiseTower(role) != TowerIndex(position);
            Towers.Add(new(position, 3f, 2, 2, forbidden, WorldState.FutureTime(9.5d)));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == WatchedAction)
        {
            var index = Towers.FindIndex(t => t.Position.AlmostEqual(caster.Position, 1));
            if (index >= 0)
            {
                _resolved.Add(TowerIndex(caster.Position));
                ++NumCasts;
                Towers.RemoveAt(index);
            }
        }
    }
}
