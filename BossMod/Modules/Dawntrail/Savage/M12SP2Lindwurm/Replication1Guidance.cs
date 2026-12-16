namespace BossMod.Dawntrail.Savage.M12S2Lindwurm;

sealed class Replication1Guidance : BossComponent, IM12PersonalGuide
{
    public WPos? PersonalDestination(int slot, Actor actor) => slot is >= 0 and < 8 && _assignments.Length == 8 && !actor.IsDead
        ? DebuffsAssigned() ? FinalPosition(slot, actor) : AdjustedInitialPosition(slot, actor) : null;
    private string _initialPattern = "";
    private WPos[]? _initialAdjusted;
    private WPos AdjustedInitialPosition(int slot, Actor actor)
    {
        var preferred = _assignments.Select(InitialPosition).ToArray();
        if (_rep1.IsStatic || _rep1.IsDN) return preferred[slot];
        var sources = Module.FindComponent<MightyMagicTopTierSlamFirstBait>()?.BaitSources ?? [];
        var cones = Module.FindComponent<WingedScourge>()?.ActiveAOEs(slot, actor).ToArray()
            .Select(a => new Replication1Positions.Cone(a.Origin, a.Rotation)).ToArray() ?? [];
        if (sources.Length != 2 || cones.Length != 4) return _initialAdjusted?[slot] ?? preferred[slot];
        var key = string.Join(";", sources.Select(s => $"{s.Position}:{s.Stack}")) + string.Join(";", cones.Select(c => $"{c.Origin}:{c.Rotation}"));
        if (key != _initialPattern)
        {
            _initialPattern = key;
            _initialAdjusted = Replication1InitialPositions.Solve(Center, preferred, sources, cones);
        }
        return _initialAdjusted?[slot] ?? preferred[slot];
    }
    const float InitialRadius = 7.5f;
    const float PairOffset = 2.25f;
    const float FireCenterOffset = 1.5f;
    const float NearDarkOffset = 1.0f;
    // Spread-marker radius (matches UniformStackSpread(module, 5, 5) used by the bait components).
    const float StaticSpreadRadius = 5f;

    const float StaticWaymarkRadius = 13.65f;

    readonly Replication1SecondBait _bait;
    readonly PartyRolesConfig _prc = Service.Config.Get<PartyRolesConfig>();
    PartyRolesConfig.Assignment[] _assignments;
    DateTime _estimatedReveal;

    public override void Update()
    {
        // Tonight's replays measured 14.98 to 15.24 seconds from the first resistance debuff
        // to the full second cone pattern. This estimate never releases a destination.
        if (_estimatedReveal == default && DebuffsAssigned())
            _estimatedReveal = WorldState.FutureTime(15.1f);
        if (M12Readability.Enabled && _assignments.Length != 8)
            _assignments = _prc.AssignmentsPerSlot(Raid);
    }

    static string Compass(WDir dir)
    {
        var octant = (int)MathF.Round(MathF.Atan2(dir.X, -dir.Z) * 4 / MathF.PI);
        return (octant & 7) switch { 0 => "N", 1 => "NE", 2 => "E", 3 => "SE", 4 => "S", 5 => "SW", 6 => "W", _ => "NW" };
    }

    // Only show an approximate bearing when all four elemental clone landings are known.
    // The exact point still needs all eight cones and a compatible six-position formation.
    WPos? Preview(int slot, Actor actor)
    {
        if (!_rep1.IsCloneRelative || _assignments.Length != 8 || actor.IsDead
            || !TryGetFormation(out var f0, out var f1, out var d0, out var d1)) return null;
        var candidates = Replication1Positions.Preferred(Center, [f0, f1, d0, d1]);
        return candidates.Length == 6 ? candidates[PositionIndex(slot, actor)] : null;
    }

    readonly M12S2LindwurmConfig.Replication1Effective _rep1;

    // Cached on first non-null hit so we don't pay FindComponent's type-lookup every frame. The two components are
    // activated AFTER this one, so the lookup has to be lazy rather than done in the constructor.
    WingedScourge? _wingedScourge;
    WingedScourgeSecond? _wingedScourgeSecond;

    WPos Center => Module.Center;

    // ------------------------------------------------------------
    // FIXED CARDINAL MARKERS
    // ------------------------------------------------------------

    static readonly WPos[] Outer =
    [
        new(100, 86),  // 0 N
        new(114, 100), // 1 E
        new(100, 114), // 2 S
        new(86, 100)   // 3 W
    ];

    static readonly WPos[] Inner =
    [
        new(100, 92),
        new(108, 100),
        new(100, 108),
        new(92, 100)
    ];

    // DN selection orders (no stackalloc)
    static readonly int[] OrderNESW = [0, 1, 2, 3];
    static readonly int[] OrderWSEN = [3, 2, 1, 0];

    // Static strategy offsets in the new-north frame (X = rel-East, Z = rel-North).
    static readonly WDir StaticH2R2Fire = StaticWaymarkRadius * new WDir(1f, 1f).Normalized(); // rel-NE flank (right) = A@4
    static readonly WDir StaticH1R1Fire = StaticWaymarkRadius * new WDir(-1f, 1f).Normalized(); // rel-NW flank (left)  = D@4
    static readonly WDir StaticRangedDark = StaticWaymarkRadius * new WDir(-1f, -1f).Normalized(); // rel-SW behind-left  = C@4
    static readonly WDir StaticMeleeFire = new(0f, 1.5f); // baits fire: stack on the center box's north line

    public Replication1Guidance(BossModule module) : base(module)
    {
        _bait = module.FindComponent<Replication1SecondBait>()!;
        _assignments = _prc.AssignmentsPerSlot(Module.WorldState.Party);
        _rep1 = Service.Config.Get<M12S2LindwurmConfig>().GetReplication1();
    }

    // ------------------------------------------------------------
    // STATUS → BAIT TYPE
    // ------------------------------------------------------------

    Replication1SecondBait.Assignment BaitType(Actor actor)
    {
        if (_bait.FinalClones.Count > 0 && _bait.AssignmentForSlot(Raid.FindSlot(actor.InstanceID)) is var locked
            && locked != Replication1SecondBait.Assignment.None)
            return locked;
        if (actor.FindStatus(SID.DarkResistanceDownII, DateTime.MinValue) != null)
            return Replication1SecondBait.Assignment.Fire;

        if (actor.FindStatus(SID.FireResistanceDownII, DateTime.MinValue) != null)
            return Replication1SecondBait.Assignment.Dark;

        return Replication1SecondBait.Assignment.Dark;
    }

    // ------------------------------------------------------------
    // INITIAL POSITIONS
    // ------------------------------------------------------------

    WPos InitialPosition(PartyRolesConfig.Assignment a)
    {
        if (_rep1.IsStatic)
            return StaticInitialPosition(a);
        else
        {
            return CloneRelativeOrDNInitialPosition(a);
        }
    }

    WPos CloneRelativeOrDNInitialPosition(PartyRolesConfig.Assignment a)
    {
        var quadrant = a switch
        {
            PartyRolesConfig.Assignment.H1 or PartyRolesConfig.Assignment.R1 => 0,
            PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.MT => 1,
            PartyRolesConfig.Assignment.H2 or PartyRolesConfig.Assignment.R2 => 2,
            PartyRolesConfig.Assignment.OT or PartyRolesConfig.Assignment.M2 => 3,
            _ => 0
        };

        var angle = quadrant switch
        {
            0 => -135.Degrees(),
            1 => 135.Degrees(),
            2 => 45.Degrees(),
            3 => -45.Degrees(),
            _ => default
        };

        var center = Center;
        var anchor = center + InitialRadius * angle.ToDirection();

        var dir = (anchor - center).Normalized();
        var perp = new WDir(-dir.Z, dir.X);

        float sign = a switch
        {
            PartyRolesConfig.Assignment.H1 or
            PartyRolesConfig.Assignment.M1 or
            PartyRolesConfig.Assignment.OT or
            PartyRolesConfig.Assignment.H2 => +1,
            _ => -1
        };

        return anchor + sign * PairOffset * perp;
    }

    // Static preposition, expressed with angles like CloneRelativeOrDNInitialPosition.
    // Fire stacks group up:  Melee M1/M2 share an SE point, Tanks MT/OT share an NW point (single shared point each).
    // Dark spreads fan out:  Ranged R1/R2 around NE, Healers H1/H2 around SW, pushed out to the edge of
    //                        their spread marker (InitialRadius + StaticSpreadRadius) and split by PairOffset.
    WPos StaticInitialPosition(PartyRolesConfig.Assignment assignment)
    {
        var edgeRadius = InitialRadius + StaticSpreadRadius; // 12.5

        var (angleDeg, radius, splitSign) = assignment switch
        {
            PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.M2 => (45f, InitialRadius, 0f),    // SE stack
            PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT => (-135f, InitialRadius, 0f),  // NW stack
            PartyRolesConfig.Assignment.R1 => (135f, edgeRadius, +1f),                                       // NE
            PartyRolesConfig.Assignment.R2 => (135f, edgeRadius, -1f),
            PartyRolesConfig.Assignment.H1 => (-45f, edgeRadius, -1f),                                       // SW
            PartyRolesConfig.Assignment.H2 => (-45f, edgeRadius, +1f),
            _ => (0f, InitialRadius, 0f)
        };

        var dir = angleDeg.Degrees().ToDirection();
        var anchor = Center + radius * dir;
        if (splitSign == 0f)
            return anchor;

        var perp = new WDir(-dir.Z, dir.X);
        return anchor + splitSign * PairOffset * perp;
    }

    // ------------------------------------------------------------
    // FORMATION FROM FINAL CLONES
    // ------------------------------------------------------------

    bool TryGetFormation(
        out WPos nearFire, out WPos farFire,
        out WPos nearDark, out WPos farDark)
    {
        nearFire = farFire = nearDark = farDark = default;

        var list = _bait.FinalClones;
        if (list.Count != 4)
            return false;

        var span = CollectionsMarshal.AsSpan(list);
        var center = Center;

        WPos f0 = default, f1 = default;
        WPos d0 = default, d1 = default;
        int nf = 0, nd = 0;

        for (var i = 0; i < span.Length; ++i)
        {
            ref readonly var c = ref span[i];

            if (c.Element == Replication1SecondBait.Assignment.Fire)
            {
                if (nf == 0)
                    f0 = c.Position;
                else
                    f1 = c.Position;
                ++nf;
            }
            else if (c.Element == Replication1SecondBait.Assignment.Dark)
            {
                if (nd == 0)
                    d0 = c.Position;
                else
                    d1 = c.Position;
                ++nd;
            }
        }

        if (nf != 2 || nd != 2)
            return false;

        nearFire = (f0 - center).LengthSq() < (f1 - center).LengthSq() ? f0 : f1;
        farFire = nearFire.Equals(f0) ? f1 : f0;

        nearDark = (d0 - center).LengthSq() < (d1 - center).LengthSq() ? d0 : d1;
        farDark = nearDark.Equals(d0) ? d1 : d0;

        return true;
    }

    // ------------------------------------------------------------
    // INNER DARK OFFSET
    // ------------------------------------------------------------

    WPos CornerOffset(int idx, WPos marker, WPos clone)
    {
        var x = marker.X;
        var z = marker.Z;
        var center = Center;

        switch (idx)
        {
            case 0:
            case 2:
                z += (center.Z - marker.Z > 0 ? NearDarkOffset : -NearDarkOffset);
                x += (marker.X - clone.X > 0 ? NearDarkOffset : -NearDarkOffset);
                break;

            case 1:
            case 3:
                x += center.X - marker.X > 0 ? NearDarkOffset : -NearDarkOffset;
                z += marker.Z - clone.Z > 0 ? NearDarkOffset : -NearDarkOffset;
                break;
        }

        return new WPos(x, z);
    }

    // ------------------------------------------------------------
    // QUADRANT → FLANK CARDINALS
    // ------------------------------------------------------------

    void FlankingCardinals(WPos pos, out int cw, out int ccw)
    {
        var v = pos - Center;

        if (v.X >= 0)
        {
            if (v.Z < 0)
            {
                cw = 1;
                ccw = 0;
            } // NE → E, N
            else
            {
                cw = 2;
                ccw = 1;
            } // SE → S, E
        }
        else
        {
            if (v.Z >= 0)
            {
                cw = 3;
                ccw = 2;
            } // SW → W, S
            else
            {
                cw = 0;
                ccw = 3;
            } // NW → N, W
        }
    }

    static int SelectByOrder(int a, int b, int[] order)
    {
        for (var i = 0; i < order.Length; ++i)
        {
            var v = order[i];
            if (v == a || v == b)
                return v;
        }
        return a;
    }

    // ------------------------------------------------------------
    // FINAL POSITION
    // ------------------------------------------------------------

    WPos? FinalPosition(int slot, Actor actor)
    {
        if (!TryGetFormation(out var nearFire, out var farFire,
                             out var nearDark, out var farDark))
            return null;

        if (!_rep1.IsStatic && !_rep1.IsDN)
            return ValidatedCloneRelativePosition(slot, actor, [nearFire, farFire, nearDark, farDark]);

        return _rep1.IsStatic ? StaticFinalPosition(slot, actor, farDark, nearDark)
                              : CloneRelativeOrDNFinalPosition(slot, actor, nearFire, farFire, nearDark, farDark);
    }

    WPos[] _validatedClones = [];
    Replication1Positions.Cone[] _validatedCones = [];
    WPos[]? _validatedPositions;

    int PositionIndex(int slot, Actor actor)
    {
        var assignment = _assignments[slot];
        var inner = IsMeleeOrTank(assignment);
        if (BaitType(actor) == Replication1SecondBait.Assignment.Fire)
            return inner ? 0 : 1;
        var support = assignment is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT
            or PartyRolesConfig.Assignment.H1 or PartyRolesConfig.Assignment.H2;
        return (inner ? 2 : 4) + (support ? 0 : 1);
    }

    WPos? ValidatedCloneRelativePosition(int slot, Actor actor, WPos[] clones)
    {
        _wingedScourge ??= Module.FindComponent<WingedScourge>();
        _wingedScourgeSecond ??= Module.FindComponent<WingedScourgeSecond>();
        var active = _wingedScourge is { } primary ? primary.ActiveAOEs(slot, actor) : default;
        if (active.Length < 8)
            active = _wingedScourgeSecond is { } secondary ? secondary.ActiveAOEs(slot, actor) : default;
        var cones = new Replication1Positions.Cone[active.Length];
        for (var i = 0; i < active.Length; ++i)
            cones[i] = new(active[i].Origin, active[i].Rotation);
        // Keep the last full pattern after the cone events, until the final dark baits resolve.
        if (cones.Length < 8 && _validatedClones.SequenceEqual(clones))
            cones = _validatedCones;
        if (!_validatedClones.SequenceEqual(clones) || !_validatedCones.SequenceEqual(cones))
        {
            _validatedClones = clones;
            _validatedCones = cones;
            _validatedPositions = Replication1Positions.Solve(Center, clones, cones);
        }
        return _validatedPositions?[PositionIndex(slot, actor)];
    }

    WPos? CloneRelativeOrDNFinalPosition(int slot, Actor actor, WPos nearFire, WPos farFire, WPos nearDark, WPos farDark)
    {
        var assign = _assignments[slot];
        var mech = BaitType(actor);

        var inner =
            assign is PartyRolesConfig.Assignment.MT
                   or PartyRolesConfig.Assignment.OT
                   or PartyRolesConfig.Assignment.M1
                   or PartyRolesConfig.Assignment.M2;

        var support =
            assign is PartyRolesConfig.Assignment.MT
                   or PartyRolesConfig.Assignment.OT
                   or PartyRolesConfig.Assignment.H1
                   or PartyRolesConfig.Assignment.H2;

        var center = Center;

        // ================= FIRE =================

        if (mech == Replication1SecondBait.Assignment.Fire)
        {
            if (inner)
            {
                var dir = (nearFire - center).Normalized();
                return center + FireCenterOffset * dir;
            }

            // OUTER FIRE — candidates ALWAYS from farFire

            FlankingCardinals(farFire, out var cwFire, out var ccwFire);

            int target;

            if (_rep1.IsDN)
            {
                // DN: pick first valid in N→E→S→W
                target = SelectByOrder(cwFire, ccwFire, OrderNESW);
            }
            else
            {
                // Clone Relative: always CCW from clone
                target = ccwFire;
            }

            return Outer[target];
        }

        // ================= DARK =================

        var clonePos = inner ? nearDark : farDark;

        FlankingCardinals(clonePos, out var cwDark, out var ccwDark);

        int targetDark;

        if (_rep1.IsDN)
        {
            targetDark = support
                ? SelectByOrder(cwDark, ccwDark, OrderNESW)
                : SelectByOrder(cwDark, ccwDark, OrderWSEN);
        }
        else
        {
            // Clone Relative (Static handled earlier)
            targetDark = support ? ccwDark : cwDark;
        }

        if (inner)
        {
            var marker = Inner[targetDark];
            return CornerOffset(targetDark, marker, clonePos);
        }

        return Outer[targetDark];
    }

    // ------------------------------------------------------------
    // STATIC STRATEGY
    // ------------------------------------------------------------
    //
    // The dark clone closest to the wall (farDark) defines a "new North".
    // All 8 safe spots are expressed as offsets in that rotated local frame,
    // where +Z = relative-North (toward farDark) and +X = relative-East (90° clockwise).
    //
    // Ranged/healer:
    //   - Dark (H1/R1 & H2/R2)  → behind-left cardinal waymark (rel-SW). new north @4 → C, @1 → D, ...
    //   - Fire H1/R1            → left  flank cardinal waymark (rel-NW). new north @4 → D
    //   - Fire H2/R2            → right flank cardinal waymark (rel-NE). new north @4 → A
    //
    // Melee/tank:
    //   - Fire debuff (baits dark) → on the boss's edge in melee range, split MT/M1 left (rel-West),
    //                                OT/M2 right (rel-East), away from the stacked fire-baiters.
    //   - Dark debuff (baits fire) → stack both together on the center box's north line.

    bool BuildNewNorthBasis(WPos farDark, out WDir north, out WDir east)
    {
        var v = farDark - Center;
        var lenSq = v.LengthSq();
        if (lenSq < 0.0001f)
        {
            north = default;
            east = default;
            return false;
        }
        north = v / MathF.Sqrt(lenSq);
        east = new WDir(-north.Z, north.X); // 90° clockwise
        return true;
    }

    static bool IsMeleeOrTank(PartyRolesConfig.Assignment assignment)
        => assignment is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT
                      or PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.M2;

    WPos? StaticFinalPosition(int slot, Actor actor, WPos farDark, WPos nearDark)
    {
        if (!BuildNewNorthBasis(farDark, out var north, out var east))
            return null;

        var assignment = _assignments[slot];
        var baitsDark = BaitType(actor) == Replication1SecondBait.Assignment.Dark;

        // Bait-dark melee/tank hug the non-new-north dark clone, just off it on their side, in the cone's safe gap.
        if (baitsDark && IsMeleeOrTank(assignment))
        {
            var side = assignment is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.M1 ? -1f : 1f;
            return MeleeBaitDarkSpot(nearDark, farDark, side, slot, actor);
        }

        var localOffset = (assignment, baitsDark) switch
        {
            // Dark baits — ranged/healers share the behind-left cardinal waymark
            (PartyRolesConfig.Assignment.H1, false) or (PartyRolesConfig.Assignment.R1, false) or
            (PartyRolesConfig.Assignment.H2, false) or (PartyRolesConfig.Assignment.R2, false) => StaticRangedDark,

            // Fire ranged/healer flanks
            (PartyRolesConfig.Assignment.H1, true) or (PartyRolesConfig.Assignment.R1, true) => StaticH1R1Fire,
            (PartyRolesConfig.Assignment.H2, true) or (PartyRolesConfig.Assignment.R2, true) => StaticH2R2Fire,

            // Melee/tank baiting fire (dark debuff): stack both together on the center box's north line
            (PartyRolesConfig.Assignment.MT, false) or (PartyRolesConfig.Assignment.M1, false) or
            (PartyRolesConfig.Assignment.OT, false) or (PartyRolesConfig.Assignment.M2, false) => StaticMeleeFire,

            _ => default
        };

        // Ranged/healers stand EXACTLY on their cardinal waymark (A/C/D rotated to new north) — never nudged
        // off it for cones: the player body doesn't trigger the cone, only their AoE circle would.
        return Center + localOffset.X * east + localOffset.Z * north;
    }

    // Edge melee bait-dark spot: stand at nearDark, facing new north (farDark) as 0°, then head out 45° to the
    // side — left (CCW) for MT/M1 (side -1), right (CW) for OT/M2 (side +1). If that point is inside a cone,
    // move further out and rotate a bit further outward until it lands in the cone's safe gap.
    WPos MeleeBaitDarkSpot(WPos nearDark, WPos farDark, float side, int slot, Actor actor)
    {
        var forwardAngle = (farDark - nearDark).ToAngle(); // 0° = facing new north

        const float coneCushion = 0.5f; // only the player point must be outside the cone; the bait circle may clip it
        const float minRadius = 5f;     // hug the dark clone — only move out if the close spot is in a cone
        const float maxRadius = 12f;
        const float rStep = 0.5f;
        const float angStep = 5f;
        const int angleStepCount = 11;  // angles 0°, 5°, ..., 50° beyond the base 45°

        // Precompute one direction per outward-rotation step — these depend on 'extra' only, not on 'r',
        // so we hoist the sin/cos work out of the radius loop.
        Span<WDir> directions = stackalloc WDir[angleStepCount];
        for (var k = 0; k < angleStepCount; ++k)
            directions[k] = (forwardAngle + (-side * (45f + k * angStep)).Degrees()).ToDirection();

        var coneFields = ActiveConeFields(slot, actor);
        // No active cones - the base spot is always safe; skip the search entirely.
        if (coneFields.Length == 0)
            return nearDark + minRadius * directions[0];

        for (var r = minRadius; r <= maxRadius; r += rStep)
            for (var k = 0; k < angleStepCount; ++k)
            {
                var candidate = nearDark + r * directions[k];
                if (IsClearOf(coneFields, candidate, coneCushion))
                    return candidate;
            }

        return nearDark + minRadius * directions[0]; // fallback: base 45° ray at the closest radius
    }

    // Signed-distance field per active cone, gathered from both WingedScourge components. Negative = inside.
    // Both components are activated after this one, so the lookups are lazy — '??=' keeps probing until each
    // component exists, then sticks with the cached reference for the rest of the mechanic.
    ShapeDistance[] ActiveConeFields(int slot, Actor actor)
    {
        _wingedScourge ??= Module.FindComponent<WingedScourge>();
        _wingedScourgeSecond ??= Module.FindComponent<WingedScourgeSecond>();

        var primaryCones = _wingedScourge is { } primary ? primary.ActiveAOEs(slot, actor) : default;
        var secondaryCones = _wingedScourgeSecond is { } secondary ? secondary.ActiveAOEs(slot, actor) : default;
        var total = primaryCones.Length + secondaryCones.Length;
        if (total == 0)
            return [];

        var fields = new ShapeDistance[total];
        var next = 0;
        foreach (ref readonly var cone in primaryCones)
            fields[next++] = cone.Shape.Distance(cone.Origin, cone.Rotation);
        foreach (ref readonly var cone in secondaryCones)
            fields[next++] = cone.Shape.Distance(cone.Origin, cone.Rotation);
        return fields;
    }

    // True when 'point' stays at least 'cushion' units outside every shape in 'fields' (cones and/or circles),
    // i.e. it's clear of all those hazards with that safety margin. False if it's inside, or within the
    // cushion of, any of them.
    static bool IsClearOf(ShapeDistance[] fields, WPos point, float cushion)
    {
        for (var i = 0; i < fields.Length; ++i)
            if (fields[i].Distance(point) < cushion)
                return false;
        return true;
    }

    // ------------------------------------------------------------
    // DRAW
    // ------------------------------------------------------------

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (M12Readability.Enabled)
        {
            var destination = PersonalDestination(pcSlot, pc);
            if (destination == null && Preview(pcSlot, pc) is { } preview)
            {
                Arena.TextWorld(preview, "LOOK " + Compass(preview - Center), Colors.Other1);
                Arena.DestinationPointer(preview, "LOOK " + Compass(preview - Center), Colors.Other1);
            }
            M12Readability.Draw(Module, pcSlot, pc, destination, DebuffsAssigned() && BaitType(pc) == Replication1SecondBait.Assignment.Fire ? "YOUR PAIR" : "YOUR SPOT", prominent: true);
            return;
        }
        if (_assignments.Length != 8 || pc.IsDead)
            return;

        // Mark the wall-dark clone as "new North" for Static strategy.
        if (_rep1.IsStatic && TryGetFormation(out _, out _, out _, out var farDark))
            Arena.ZoneCircleOutline(farDark, 1.25f, Colors.Other1);

        var pos = PersonalDestination(pcSlot, pc);

        if (pos == null)
            return;

        M12Readability.Draw(Module, pcSlot, pc, pos);
    }

    // ------------------------------------------------------------
    // HINTS
    // ------------------------------------------------------------

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (M12Readability.Enabled)
        {
            if (actor.IsDead) return;
            if (_assignments.Length != 8) { hints.SetGuidance("NO SPOT — CHECK ALL 8 PARTY ROLES", "Party roles assignment: fill every slot once, including R1 and R2", true, 90); return; }
            var assigned = DebuffsAssigned();
            var destinationBeta = PersonalDestination(slot, actor);
            var fire = assigned && BaitType(actor) == Replication1SecondBait.Assignment.Fire;
            if (destinationBeta == null)
            {
                var remaining = (_estimatedReveal - WorldState.CurrentTime).TotalSeconds;
                var estimate = remaining > 0 ? $" · spot in ~{remaining:f1}s" : "";
                var preview = Preview(slot, actor);
                var focus = preview is { } p ? $"LOOK {Compass(p - Center)} — WAIT FOR CONES" : "WATCH CLONES — DODGE THE CLEAVE";
                hints.SetGuidance(focus + estimate, preview != null ? "Direction only. Wait for your circle" : "Avoid the cleave and watch the clone landings", false, 20);
                return;
            }
            var direction = Compass(destinationBeta.Value - Center);
            var instruction = !assigned ? "TAKE YOUR INITIAL BAIT SPOT" : fire ? "JOIN YOUR FIRE PAIR" : "TAKE YOUR DARK SPREAD";
            M12Readability.Show(Module, slot, actor, hints, $"{instruction} · {direction}",
                !assigned ? "Wait for your element assignment" : "Hold until your bait resolves", destinationBeta);
            if (assigned && !_rep1.IsStatic && !_rep1.IsDN && _validatedClones.Length == 4)
            {
                var ownGroup = Replication1Positions.Group(PositionIndex(slot, actor));
                for (var c = 0; c < 4; ++c)
                {
                    var nearest = Raid.WithSlot().ToArray().Where(p => !p.Item2.IsDead)
                        .OrderBy(p => Replication1Positions.Distance(p.Item2.Position, _validatedClones[c])).Take(c < 2 ? 1 : 2).ToArray();
                    if (c != ownGroup && nearest.Any(p => p.Item2 == actor)) hints.Add("You are baiting another clone — move to your assigned circle");
                    else if (c == ownGroup && nearest.Any(p => Replication1Positions.Group(PositionIndex(p.Item1, p.Item2)) != c))
                        hints.Add("Your clone bait is contested — check proximity before it resolves");
                }
            }
            return;
        }
        if (!DebuffsAssigned())
            return;

        if (_assignments.Length != 8 || actor.IsDead)
            return;
        var mech = BaitType(actor);
        if (FinalPosition(slot, actor) is not { } destination)
        {
            hints.Add("No validated spot yet; keep your assigned element and avoid clone cones", false);
            return;
        }
        hints.Add(mech == Replication1SecondBait.Assignment.Fire
            ? "Fire: join your assigned pair at the green circle; avoid the clone cones"
            : "Dark: spread at your green circle; stay clear of fire stacks and other spreads", !actor.Position.InCircle(destination, 0.5f));
        if (!_rep1.IsStatic && !_rep1.IsDN && _validatedClones.Length == 4)
        {
            var party = Raid.WithSlot();
            for (var c = 0; c < 4; ++c)
            {
                var origin = _validatedClones[c];
                var nearest = party.ToArray().Where(p => !p.Item2.IsDead)
                    .OrderBy(p => Replication1Positions.Distance(p.Item2.Position, origin)).Take(c < 2 ? 1 : 2);
                if (nearest.Any(p => Replication1Positions.Group(PositionIndex(p.Item1, p.Item2)) != c))
                {
                    hints.Add("Bait order is wrong: fire pairs stay clear; dark players move closer to their clone");
                    break;
                }
            }
        }
    }

    bool DebuffsAssigned()
    {
        if (_bait.FinalClones.Count > 0)
            return true;
        var raid = Raid.WithoutSlot();
        for (var i = 0; i < raid.Length; ++i)
        {
            var p = raid[i];
            if (p.FindStatus(SID.FireResistanceDownII, DateTime.MinValue) != null)
                return true;
            if (p.FindStatus(SID.DarkResistanceDownII, DateTime.MinValue) != null)
                return true;
        }
        return false;
    }
}
