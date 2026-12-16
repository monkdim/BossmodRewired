namespace BossMod.Dawntrail.Ultimate.FRU;

[ConfigDisplay(Order = 0x200, Parent = typeof(DawntrailConfig))]
public sealed class FRUConfig() : ConfigNode()
{
    [PropertyDisplay("NAUR P1/P2 personal guidance", tooltip: "Confirm your party role before pulling. NAUR is the default; use the button below to reset an existing configuration.")]
    public bool NaurP1P2 = true;

    [PropertyDisplay("P1 Bound of Faith: fixed tethers (short south, long north)")]
    public bool P1FixedTethers = true;

    [PropertyDisplay("NAUR P3/P4/P5 personal guidance")]
    public bool NaurP3P5 = true;

    [PropertyDisplay("NAUR P3 Darkest Dance: OT baits (otherwise MT)")]
    public bool NaurDarkestDanceOT = true;

    [PropertyDisplay("NAUR P4 Somber Dance: OT takes far bait (otherwise MT)")]
    public bool NaurSomberDanceOT;

    [PropertyDisplay("NAUR P4 Akh Morn: use 7/1 with tank invulnerability (otherwise 4/4)")]
    public bool NaurAkhMornSolo;

    [PropertyDisplay("NAUR P4 Akh Morn: OT solos first, MT after CT (otherwise MT then OT)")]
    public bool NaurAkhMornFirstSoloOT;

    public override void Deserialize(System.Text.Json.JsonElement json, System.Text.Json.JsonSerializerOptions options)
    {
        base.Deserialize(json, options);
        // Existing saved assignments can describe a different strategy. Do not silently combine
        // them with the new route; the explicit preset applies the complete NAUR configuration.
        if (!json.TryGetProperty(nameof(NaurP1P2), out _))
            NaurP1P2 = false;
        if (!json.TryGetProperty(nameof(P1FixedTethers), out _))
            P1FixedTethers = false;
        if (!json.TryGetProperty(nameof(P4NaurDarklit), out _))
            P4NaurDarklit = false;
        if (!json.TryGetProperty(nameof(NaurP3P5), out _))
            NaurP3P5 = NaurP1P2 && P4NaurDarklit;
    }

    public override void DrawCustom(UITree tree, WorldState ws)
    {
        if (Dalamud.Bindings.ImGui.ImGui.Button("Apply NAUR mechanic defaults"))
        {
            ApplyNaurDefaults();
            Modified.Fire();
        }
        if (Dalamud.Bindings.ImGui.ImGui.Button("Use Reborn NAUR priorities for Diamond Dust and CT"))
        {
            ApplyRebornPriorities();
            Modified.Fire();
        }
        Dalamud.Bindings.ImGui.ImGui.TextWrapped("The Reborn option changes only P2 cardinal partners and P4 claw priority. Confirm both with your group. Apply NAUR mechanic defaults restores Rewired priorities.");
        Dalamud.Bindings.ImGui.ImGui.TextWrapped("NAUR: fixed tethers, RHMTTMHR west/east Fall of Faith, color-pair Diamond Dust, 4/4 + E/W Light Rampant. Confirm party role slots before pulling. Includes Y-relative Relativity, static-spread Apocalypse, role-quadrant Darklit and early-pop CT. Automatic movement is not enabled.");
    }

    // The two presets agree on Fall of Faith, Light Rampant and Ultimate Relativity.
    // Never overwrite the separate AI clock assignments when changing these priorities.
    public void ApplyRebornPriorities()
    {
        P2DiamondDustCardinals = new() { Assignments = [0, 1, 3, 2, 7, 6, 4, 5] };
        P4CrystallizeTimeAssignments = new() { Assignments = [2, 0, 3, 1, 4, 6, 5, 7] };
    }

    public void ApplyNaurDefaults()
    {
        NaurP1P2 = P1FixedTethers = true;
        NaurP3P5 = NaurDarkestDanceOT = true;
        NaurSomberDanceOT = NaurAkhMornSolo = NaurAkhMornFirstSoloOT = false;
        P1BoundOfFaithAssignment = GroupAssignmentUnique.DefaultRoles();
        P1FallOfFaithAssignment = new() { Assignments = [3, 4, 1, 6, 2, 5, 0, 7] };
        P1FallOfFaithEW = true;
        P1ExplosionsAssignment = new() { Assignments = [0, 1, 2, 4, 5, 6, 7, 3] };
        P1ExplosionsPriorityFill = P1ExplosionsTankbusterCheese = false;
        P2DiamondDustCardinals = new() { Assignments = [0, 1, 3, 2, 6, 5, 7, 4] };
        P2DiamondDustSupportsCCW = true;
        P2DiamondDustDDCCW = false;
        P2DiamondDustKnockbacks = GroupAssignmentLightParties.DefaultLightParties();
        P2LightRampantAssignment = new() { Assignments = [2, 3, 0, 1, 6, 7, 4, 5] };
        P3UltimateRelativityAssignment = new() { Assignments = [2, 3, 1, 0, 2, 3, 1, 0] };
        P3ApocalypseAssignments = GroupAssignmentUnique.DefaultRoles();
        P3ApocalypseStaticSpreads = true;
        P3ApocalypseUptime = false;
        P4NaurDarklit = true;
        P4DarklitDragonsongAssignments = new() { Assignments = [2, 3, 0, 1, 4, 5, 6, 7] };
        P4CrystallizeTimeAssignments = new() { Assignments = [3, 2, 1, 0, 4, 5, 6, 7] };
    }

    [PropertyDisplay("P1 Bound of Faith (light party tethers): group assignments & flex priority (lower number flexes)")]
    [GroupDetails(["N prio 1", "N prio 2", "N prio 3", "N prio 4", "S prio 1", "S prio 2", "S prio 3", "S prio 4"])]
    [GroupPreset("Supports N, DD S", [0, 1, 2, 3, 4, 5, 6, 7])]
    [GroupPreset("G1 N, G2 S, TMRH", [0, 4, 3, 7, 1, 5, 2, 6])]
    public GroupAssignmentUnique P1BoundOfFaithAssignment = GroupAssignmentUnique.DefaultRoles();

    [PropertyDisplay("P1 Fall of Faith (cone tethers): conga priority (two people without tethers with lower priorities join odd group)")]
    [GroupDetails(["1", "2", "3", "4", "5", "6", "7", "8"])]
    [GroupPreset("NAUR RHMTTMHR", [3, 4, 1, 6, 2, 5, 0, 7])]
    [GroupPreset("HHTTMMRR", [2, 3, 0, 1, 4, 5, 6, 7])]
    [GroupPreset("HRMTTMRH", [3, 4, 0, 7, 2, 5, 1, 6])]
    public GroupAssignmentUnique P1FallOfFaithAssignment = new() { Assignments = [3, 4, 1, 6, 2, 5, 0, 7] };

    [PropertyDisplay("P1 Fall of Faith (cone tethers): odd groups go W (rather than N)")]
    public bool P1FallOfFaithEW = true;

    [PropertyDisplay("P1 Explosions: tower fill priority (lower number goes north)")]
    [GroupDetails(["Tank N", "Tank S", "Fixed N", "Fixed Center", "Fixed S", "Flex 1", "Flex 2", "Flex 3"])]
    [GroupPreset("H1-R2-H2 fixed, M1-M2-R1 flex", [0, 1, 2, 4, 5, 6, 7, 3])]
    public GroupAssignmentUnique P1ExplosionsAssignment = new() { Assignments = [0, 1, 2, 4, 5, 6, 7, 3] };

    [PropertyDisplay("P1 Explosions: flex roles only fill 3/4 if their natural tower is 1 (instead of doing conga)")]
    public bool P1ExplosionsPriorityFill;

    [PropertyDisplay("P1 Explosions: have tanks stack on tankbuster (survivable with saves, simplifies uptime)")]
    public bool P1ExplosionsTankbusterCheese;

    [PropertyDisplay("P2 Diamond Dust: cardinal assignments")]
    [GroupDetails(["Support N", "Support E", "Support S", "Support W", "DD N", "DD E", "DD S", "DD W"])]
    [GroupPreset("NAUR color pairs", [0, 1, 3, 2, 6, 5, 7, 4])]
    [GroupPreset("Reborn NAUR", [0, 1, 3, 2, 7, 6, 4, 5])]
    public GroupAssignmentUnique P2DiamondDustCardinals = new() { Assignments = [0, 1, 3, 2, 6, 5, 7, 4] };

    [PropertyDisplay("P2 Diamond Dust: supports go to CCW intercardinal")]
    public bool P2DiamondDustSupportsCCW = true;

    [PropertyDisplay("P2 Diamond Dust: DD go to CCW intercardinal")]
    public bool P2DiamondDustDDCCW;

    [PropertyDisplay("P2 Diamond Dust: knockback groups")]
    [GroupDetails(["G1 (CCW from N)", "G2 (CW from NE)"])]
    public GroupAssignmentLightParties P2DiamondDustKnockbacks = GroupAssignmentLightParties.DefaultLightParties();

    [PropertyDisplay("P2 Light Rampant: conga spots (lower numbers to the west, assume CW rotation)")]
    [GroupDetails(["N1", "N2", "N3", "N4", "S1", "S2", "S3", "S4"])]
    [GroupPreset("HHTT/RRMM", [2, 3, 0, 1, 6, 7, 4, 5])]
    public GroupAssignmentUnique P2LightRampantAssignment = new() { Assignments = [2, 3, 0, 1, 6, 7, 4, 5] };

    [PropertyDisplay("P3 Ultimate Relativity: spot assignments (lower number goes NW/SW)")]
    [GroupDetails(["1", "2", "3", "4"])]
    [GroupPreset("NAUR role quadrants / G1 adjusts", [2, 3, 1, 0, 2, 3, 1, 0])]
    [GroupPreset("HTTH/RMMR", [1, 2, 0, 3, 1, 2, 0, 3])]
    public GroupAssignmentDDSupportPairs P3UltimateRelativityAssignment = new() { Assignments = [2, 3, 1, 0, 2, 3, 1, 0] };

    [PropertyDisplay("P3 Apocalypse: assignments (G1 CCW from N, G2 CW from NE, in case of conflict 'lower' number flexes)")]
    [GroupDetails(["G1 prio1", "G1 prio2", "G1 prio3", "G1 prio4", "G2 prio1", "G2 prio2", "G2 prio3", "G2 prio4"])]
    [GroupPreset("TTHH/MMRR", [0, 1, 2, 3, 4, 5, 6, 7])]
    [GroupPreset("TMRH/TMRH", [0, 4, 3, 7, 1, 5, 2, 6])]
    public GroupAssignmentUnique P3ApocalypseAssignments = GroupAssignmentUnique.DefaultRoles();

    [PropertyDisplay("P3 Apocalypse: uptime swaps (only consider swaps within prio 1/2 and 3/4, assuming these are melee and ranged)")]
    public bool P3ApocalypseUptime;

    [PropertyDisplay("P3 Apocalypse: ignore swaps and use initial static positions for spreads")]
    public bool P3ApocalypseStaticSpreads = true;

    [PropertyDisplay("P4 Darklit Dragonsong: custom assignments (only used when NAUR role quadrants is off)")]
    [GroupDetails(["Support prio1", "Support prio2", "Support prio3", "Support prio4", "DD prio1", "DD prio2", "DD prio3", "DD prio4"])]
    [GroupPreset("Default (healer N)", [2, 3, 0, 1, 4, 5, 6, 7])]
    public GroupAssignmentUnique P4DarklitDragonsongAssignments = new() { Assignments = [2, 3, 0, 1, 4, 5, 6, 7] };

    [PropertyDisplay("P4 Crystallize Time: assignments for claws (lower prio goes west)")]
    [GroupDetails(["Prio 1", "Prio 2", "Prio 3", "Prio 4", "Prio 5", "Prio 6", "Prio 7", "Prio 8"])]
    [GroupPreset("Default HTMR", [3, 2, 1, 0, 4, 5, 6, 7])]
    [GroupPreset("Reborn NAUR", [2, 0, 3, 1, 4, 6, 5, 7])]
    public GroupAssignmentUnique P4CrystallizeTimeAssignments = new() { Assignments = [3, 2, 1, 0, 4, 5, 6, 7] };

    [PropertyDisplay("P4 Darklit Dragonsong: NAUR role quadrants, healer NW") ]
    public bool P4NaurDarklit = true;

    // ai-only settings
    [SectionStart("AI-only settings")]
    [PropertyDisplay("P1 Cyclonic Break (proteans): bait clock spots (supports should be near dd to resolve pairs)", tooltip: "Only used by AI")]
    [GroupDetails(["N", "NE", "E", "SE", "S", "SW", "W", "NW"])]
    [GroupPreset("Default", [0, 4, 6, 2, 5, 3, 7, 1])]
    public GroupAssignmentUnique P1CyclonicBreakSpots = new() { Assignments = [0, 4, 6, 2, 5, 3, 7, 1] };

    [PropertyDisplay("P1 Cyclonic Break (proteans): pairs dodge direction", tooltip: "Only used by AI")]
    [PropertyCombo("Supports CW, DD CCW", "Supports CCW, DD CW")]
    public bool P1CyclonicBreakStackSupportsCCW = true;

    [PropertyDisplay("P1 Cyclonic Break (proteans): spread dodge direction for supports", tooltip: "Only used by AI")]
    [PropertyCombo("CW", "CCW")]
    public bool P1CyclonicBreakSpreadSupportsCCW;

    [PropertyDisplay("P1 Cyclonic Break (proteans): spread dodge direction for DD", tooltip: "Only used by AI")]
    [PropertyCombo("CW", "CCW")]
    public bool P1CyclonicBreakSpreadDDCCW;

    [PropertyDisplay("P1 Utopian Sky: initial clock spots (MT should be near OT to resolve tankbuster)", tooltip: "Only used by AI")]
    [GroupDetails(["N", "NE", "E", "SE", "S", "SW", "W", "NW"])]
    [GroupPreset("Default", [0, 1, 6, 2, 5, 3, 7, 4])]
    public GroupAssignmentUnique P1UtopianSkyInitialSpots = new() { Assignments = [0, 1, 6, 2, 5, 3, 7, 4] };

    [PropertyDisplay("P1 Utopian Sky: spread spots (G1 CCW from N, G2 CW from NE)", tooltip: "Only used by AI")]
    [GroupDetails(["G1 Close", "G1 Far Center", "G1 Far Left", "G1 Far Right", "G2 Close", "G2 Far Center", "G2 Far Left", "G2 Far Right"])]
    [GroupPreset("Default", [1, 5, 0, 4, 2, 6, 3, 7])]
    public GroupAssignmentUnique P1UtopianSkySpreadSpots = new() { Assignments = [1, 5, 0, 4, 2, 6, 3, 7] };

    [PropertyDisplay("P2 Mirror Mirror: spread spots for first proteans (looking from boss toward blue mirror)", tooltip: "Only used by AI")]
    [GroupDetails(["Boss opposite right", "Boss opposite left", "Boss side right", "Boss side left", "Mirror diagonal right", "Mirror diagonal left", "Mirror wall right", "Mirror wall left"])]
    [GroupPreset("Default", [0, 1, 4, 5, 2, 3, 6, 7])]
    public GroupAssignmentUnique P2MirrorMirror1SpreadSpots = new() { Assignments = [0, 1, 4, 5, 2, 3, 6, 7] };

    [PropertyDisplay("P2 Mirror Mirror: spread spots for second proteans (looking toward red mirror, if both red mirrors are symmetrical assume CW rotation)", tooltip: "Only used by AI")]
    [GroupDetails(["Boss wall opposite other", "Boss wall facing other", "Boss center", "Boss diagonal", "Mirror wall right", "Mirror wall left", "Mirror center right", "Mirror center left"])]
    [GroupPreset("Default", [1, 0, 6, 7, 2, 3, 4, 5])]
    public GroupAssignmentUnique P2MirrorMirror2SpreadSpots = new() { Assignments = [1, 0, 6, 7, 2, 3, 4, 5] };

    [PropertyDisplay("P2 Banish after Light Rampant: spread clock spots (supports should be near dd to resolve pairs)", tooltip: "Only used by AI")]
    [GroupDetails(["N", "NE", "E", "SE", "S", "SW", "W", "NW"])]
    [GroupPreset("Default", [0, 4, 6, 2, 5, 3, 7, 1])]
    public GroupAssignmentUnique P2Banish2SpreadSpots = new() { Assignments = [0, 4, 6, 2, 5, 3, 7, 1] };

    [PropertyDisplay("P2 Banish after Light Rampant: role that moves from their default spread spot to resolve pairs", tooltip: "Only used by AI")]
    [PropertyCombo("DD", "Supports")]
    public bool P2Banish2SupportsMoveToStack = true;

    [PropertyDisplay("P2 Banish after Light Rampant: direction to move to resolve pairs", tooltip: "Only used by AI")]
    [PropertyCombo("CW", "CCW")]
    public bool P2Banish2MoveCCWToStack = true;

    [PropertyDisplay("P2 Intermission: clock spots (cardinals prioritize their crystals, intercardinals bait)", tooltip: "Only used by AI")]
    [GroupDetails(["N", "NE", "E", "SE", "S", "SW", "W", "NW"])]
    [GroupPreset("Default", [0, 2, 5, 3, 4, 6, 7, 1])]
    public GroupAssignmentUnique P2IntermissionClockSpots = new() { Assignments = [0, 2, 5, 3, 4, 6, 7, 1] };

    [PropertyDisplay("P3 Apocalypse: dark water 1 direction for group 1 (group 2 is opposite)", tooltip: "Only used by AI")]
    [PropertySlider(-180, 180)]
    public float P3ApocalypseDarkWater1ReferenceDirection = -90;

    [PropertyDisplay("P3 Darkest Dance: baiter", tooltip: "Only used by AI")]
    [PropertyCombo("MT", "OT")]
    public bool P3DarkestDanceOTBait;

    [PropertyDisplay("P4 Somber Dance: baiter", tooltip: "Only used by AI")]
    [PropertyCombo("MT", "OT")]
    public bool P4SomberDanceOTBait = true;

    [PropertyDisplay("P5 Akh Morn: side assignments", tooltip: "Only used by AI")]
    [GroupDetails(["Left (looking at boss)", "Right (looking at boss)"])]
    public GroupAssignmentLightParties P5AkhMornAssignments = GroupAssignmentLightParties.DefaultLightParties();

    [PropertyDisplay("P5 Polarizing Strikes: bait order", tooltip: "Only used by AI")]
    [GroupDetails(["Left 1", "Left 2", "Left 3", "Left 4", "Right 1", "Right 2", "Right 3", "Right 4"])]
    [GroupPreset("TMRH", [0, 4, 3, 7, 1, 5, 2, 6])]
    public GroupAssignmentUnique P5PolarizingStrikesAssignments = new() { Assignments = [0, 4, 3, 7, 1, 5, 2, 6] };
}
