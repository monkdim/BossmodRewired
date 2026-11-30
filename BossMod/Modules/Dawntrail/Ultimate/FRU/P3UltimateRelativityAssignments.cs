namespace BossMod.Dawntrail.Ultimate.FRU;

sealed class P3UltimateRelativity(BossModule module) : Components.CastCounter(module, default)
{
    public struct PlayerState
    {
        public int FireOrder;
        public int RewindOrder;
        public int LaserOrder;
        public bool HaveDarkEruption; // all dark eruptions have rewind order 1
        public bool HaveDarkBlizzard;
        public WDir AssignedDir;
        public WPos ReturnPos;
    }

    public readonly PlayerState[] States = new PlayerState[PartyState.MaxPartySize];
    public readonly List<(Actor origin, Angle rotation, DateTime activation)> LaserRotations = [];
    public int NumReturnStuns;
    private readonly FRUConfig _config = Service.Config.Get<FRUConfig>();
    private WDir _relNorth;
    private int _numYellowTethers;
    private readonly HashSet<ulong> _yellowSources = [];
    private DateTime _nextImminent = module.WorldState.FutureTime(21.9f - 2.5f); // approx 2.5s before next step resolves

    public const float RangeHintOut = 12f; // explosion radius is 8
    public const float RangeHintStack = 1f;
    public const float RangeHintLaser = 9.5f; // hourglass location
    public const float RangeHintDarkEruption = 9f; // radius is 6, especially for fire-order 2 has to be < 9.5, otherwise will be clipped by own laser
    public const float RangeHintDarkWater = 1f;
    public const float RangeHintEye = 2f;
    public const float RangeHintChill = -1f; // simplifies looking outside and hitting boss

    public Angle LaserRotationAt(WPos pos) => LaserRotations.FirstOrDefault(r => r.origin.Position.AlmostEqual(pos, 1f)).rotation;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (States[slot].RewindOrder == 0)
            return;

        if (_config.NaurP3P5)
        {
            ref var state = ref States[slot];
            if (state.AssignedDir == default)
            {
                hints.Add("Waiting for debuffs and yellow Y orientation", false);
                return;
            }
            hints.Add($"{(state.HaveDarkBlizzard ? "ICE" : $"{state.FireOrder * 10}s FIRE")}: {Hint(state, actor.Class.IsSupport(), NumCasts)}", false);
            if (NumCasts < 5)
                hints.Add($"Next: {Hint(state, actor.Class.IsSupport(), NumCasts + 1)}", false);
            if (NumCasts >= 5)
                hints.Add("Face OUT toward your assigned hourglass for rewind/gazes", false);
            return;
        }
        var isSupport = actor.Class.IsSupport();
        var hintBuilder = new StringBuilder();

        for (var i = NumCasts; i < 7; ++i)
        {
            if (i > NumCasts)
            {
                hintBuilder.Append(" > ");
            }
            hintBuilder.Append(Hint(States[slot], isSupport, i));
        }

        hints.Add(hintBuilder.ToString(), false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (States[slot].AssignedDir != default)
        {
            var range = RangeHint(States[slot], actor.Class.IsSupport(), NumCasts);
            switch (range)
            {
                case RangeHintOut:
                    if (WorldState.CurrentTime < _nextImminent)
                    {
                        // there's still time, around maxmelee at assigned direction
                        hints.AddForbiddenZone(new SDInvertedCircle(SafeSpot(slot, 9f), 1f), _nextImminent);
                    }
                    else
                    {
                        // ok, out is imminent, gtfo - we need to avoid clipping people, avoid dark blizzard (if it's being resolved now), and avoid lasers (if any)
                        var avoidBlizzard = NumCasts == 2;
                        foreach (var (i, p) in Raid.WithSlot(false, true, true).Exclude(slot))
                        {
                            var avoidRadius = avoidBlizzard && States[i].HaveDarkBlizzard ? 12f : 8f;
                            hints.AddForbiddenZone(new SDCircle(p.Position, avoidRadius));
                        }
                        var lasers = Module.FindComponent<P3UltimateRelativitySinboundMeltdownAOE>();
                        if (lasers != null)
                            foreach (var laser in lasers.ActiveAOEs(slot, actor))
                                hints.AddForbiddenZone(laser.Shape.Distance(laser.Origin, laser.Rotation), laser.Activation);
                    }
                    break;
                case RangeHintLaser:
                case RangeHintDarkEruption:
                case RangeHintEye:
                    // go to exact safespot
                    hints.AddForbiddenZone(new SDPrecisePosition(SafeSpot(slot, range), new(default, 1f), Arena.Bounds.MapResolution, actor.Position, 0.1f), _nextImminent);
                    break;
                default:
                    // go to mid, staying as tightly as possible to allow for better uptime; after all mechanics, go opposite to dodge eyes more naturally
                    var dest = NumCasts >= 6 ? SafeSpot(slot, range) : Arena.Center;
                    hints.AddForbiddenZone(new SDPrecisePosition(dest, new(default, 1f), Arena.Bounds.MapResolution, actor.Position, 0.1f), _nextImminent);
                    break;
            }
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (pc.IsDead)
            return;
        var assignedDir = States[pcSlot].AssignedDir;
        if (assignedDir != default && NumCasts < 6)
        {
            Arena.AddLine(Arena.Center, Arena.Center + 20f * assignedDir, Colors.Safe);
            var range = RangeHint(States[pcSlot], pc.Class.IsSupport(), NumCasts);
            // Late fires must not be sent across an active rotating beam prematurely.
            if (_config.NaurP3P5 && range == RangeHintOut && NumCasts > 0 && WorldState.CurrentTime < _nextImminent.AddSeconds(-1.5))
                return;
            Arena.ZoneCircleOutline(SafeSpot(pcSlot, range), 1f, Colors.Safe);
        }
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        switch (status.ID)
        {
            case (uint)SID.SpellInWaitingDarkFire:
                var slot = Raid.FindSlot(actor.InstanceID);
                if (slot >= 0)
                {
                    ref var state = ref States[slot];
                    state.FireOrder = (status.ExpireAt - WorldState.CurrentTime).TotalSeconds switch
                    {
                        < 15d => 1,
                        < 25d => 2,
                        _ => 3
                    };
                    state.LaserOrder = state.FireOrder switch
                    {
                        3 => 1,
                        1 => 2,
                        _ => 3,
                    };
                }
                break;
            case (uint)SID.SpellInWaitingDarkBlizzard:
                slot = Raid.FindSlot(actor.InstanceID);
                if (slot >= 0)
                {
                    States[slot].LaserOrder = actor.Class.IsSupport() ? 2 : 1;
                    States[slot].HaveDarkBlizzard = true;
                }
                break;
            case (uint)SID.SpellInWaitingDarkEruption:
                slot = Raid.FindSlot(actor.InstanceID);
                if (slot >= 0)
                    States[slot].HaveDarkEruption = true;
                break;
            case (uint)SID.SpellInWaitingReturn:
                slot = Raid.FindSlot(actor.InstanceID);
                if (slot >= 0)
                    States[slot].RewindOrder = (status.ExpireAt - WorldState.CurrentTime).TotalSeconds < 20 ? 1 : 2;
                break;
            case (uint)SID.DelightsHourglassRotation:
                var rot = status.Extra switch
                {
                    0x10D => 15f.Degrees(),
                    0x15C => -15f.Degrees(),
                    _ => default
                };
                if (rot != default)
                    LaserRotations.Add((actor, rot, status.ExpireAt));
                break;
            case (uint)SID.Return:
                slot = Raid.FindSlot(actor.InstanceID);
                if (slot >= 0)
                {
                    States[slot].ReturnPos = actor.Position.Quantized();
                }
                break;
            case (uint)SID.Stun:
                ++NumReturnStuns;
                break;
        }
        if (_numYellowTethers == 3)
            InitAssignments();
    }

    public override void OnStatusLose(Actor actor, ref ActorStatus status)
    {
        switch (status.ID)
        {
            case (uint)SID.Stun:
                --NumReturnStuns;
                break;
        }
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (source.OID == (uint)OID.DelightsHourglass && tether.ID == (uint)TetherID.UltimateRelativityQuicken && _yellowSources.Add(source.InstanceID))
        {
            _relNorth += source.Position - Arena.Center;
            if (++_numYellowTethers == 3)
                InitAssignments();
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.UltimateRelativityUnholyDarkness or (uint)AID.UltimateRelativitySinboundMeltdownAOEFirst && WorldState.CurrentTime > _nextImminent)
        {
            ++NumCasts;
            _nextImminent = WorldState.FutureTime(2.5d);
        }
    }

    private void InitAssignments()
    {
        if (_numYellowTethers != 3 || _relNorth.LengthSq() < 1 || States.Take(8).Any(s => s.LaserOrder == 0) || _config.P3UltimateRelativityAssignment.Resolve(Raid).Count != 8)
            return;
        // determine who flexes
        Span<(int slot, int prio)> eastFlex = [(-1, -1), (-1, -1)]; // [support, dd]
        foreach (var (slot, group) in _config.P3UltimateRelativityAssignment.Resolve(Raid))
        {
            var player = Raid[slot];
            if (player == null)
                continue;

            var isSupport = player.Class.IsSupport();
            if (States[slot].FireOrder != (isSupport ? 3 : 1))
                continue; // fixed assignment

            ref var flex = ref eastFlex[isSupport ? 0 : 1];
            if (group > flex.prio)
                flex = (slot, group);
        }

        // calculate positions
        var northDir = Angle.FromDirection(_relNorth);
        for (var i = 0; i < States.Length; ++i)
        {
            var player = Raid[i];
            if (player == null)
                continue;

            ref var state = ref States[i];
            var isSupport = player.Class.IsSupport();
            var eastSlot = eastFlex[isSupport ? 0 : 1].slot;
            bool? preferEast = eastSlot >= 0 ? eastSlot == i : null;
            var dir = player.Class.IsSupport() ? SupportDir(state.FireOrder, preferEast) : DDDir(state.FireOrder, preferEast);
            state.AssignedDir = dir != null ? (northDir + dir.Value).ToDirection() : default;
        }
    }

    private static Angle? SupportDir(int fireOrder, bool? preferEast) => fireOrder switch
    {
        2 => 90f.Degrees(),
        3 => preferEast == null ? null : preferEast.Value ? -45f.Degrees() : 45f.Degrees(),
        _ => 0f.Degrees()
    };

    private static Angle? DDDir(int fireOrder, bool? preferEast) => fireOrder switch
    {
        1 => preferEast == null ? null : preferEast.Value ? -135f.Degrees() : 135f.Degrees(),
        2 => -90f.Degrees(),
        _ => 180f.Degrees()
    };

    private static bool IsBaitingLaser(in PlayerState state, int order) => order switch
    {
        1 => state.LaserOrder == 1,
        3 => state.LaserOrder == 2,
        5 => state.LaserOrder == 3,
        _ => false
    };

    private static float RangeHint(in PlayerState state, bool isSupport, int order) => order switch
    {
        0 => state.FireOrder == 1 ? RangeHintOut : RangeHintStack,
        1 => state.LaserOrder == 1 ? RangeHintLaser : state.HaveDarkEruption ? RangeHintDarkEruption : RangeHintDarkWater,
        2 => state.FireOrder == 2 ? RangeHintOut : RangeHintStack,
        3 => state.LaserOrder == 2 ? RangeHintLaser : state.RewindOrder == 2 ? RangeHintEye : RangeHintChill,
        4 => state.FireOrder == 3 ? RangeHintOut : RangeHintStack,
        5 => state.LaserOrder == 3 ? RangeHintLaser : RangeHintChill,
        _ => RangeHintChill
    };

    private static string Hint(in PlayerState state, bool isSupport, int order) => order switch
    {
        0 => state.FireOrder == 1 ? "Spread FIRE beyond your hourglass" : "Stack CENTER",
        1 => state.LaserOrder == 1 ? "Bait laser at your hourglass" : state.HaveDarkEruption ? "Place ERUPTION rewind just inside your hourglass" : "Place WATER rewind tight near CENTER",
        2 => state.FireOrder == 2 ? "Spread FIRE when timer reaches 4s" : "Stack CENTER for ice/unholy",
        3 => state.LaserOrder == 2 ? "Bait laser at your hourglass" : state.RewindOrder == 2 ? "Place EYE rewind near CENTER" : "Stay near CENTER",
        4 => state.FireOrder == 3 ? "Spread FIRE when timer reaches 4s" : "Stack CENTER",
        5 => state.LaserOrder == 3 ? "Bait laser; then face OUT" : "Stay near CENTER; face OUT",
        _ => "Face OUT for rewind/gazes"
    };

    private WPos SafeSpot(int slot, float range)
    {
        var assignedDir = States[slot].AssignedDir;
        var safespot = Arena.Center + range * assignedDir;
        if (IsBaitingLaser(States[slot], NumCasts) && LaserRotationAt(safespot) is var rot && rot != default)
            safespot += 1.5f * (Angle.FromDirection(assignedDir) - 4.5f * rot).ToDirection();
        return safespot;
    }
}
