TEA P1 NAUR regression coverage
==============================
Run: dotnet run --project Tests/TEA/TEA.csproj -c Release

Production source is linked directly: P1JagdDolls, P1Naur, P1Drainage,
P1ProteanWaveLiquid, P1ProteanWaveTornado, TEAConfig, and TEAEnums.
Support.cs supplies minimal engine adapters. These checks do not run Dalamud,
the complete state machine, or the real renderer. The full plugin is built separately.

Strategy source: https://naurffxiv.com/ultimate/tea
P1 plan linked there: https://ff14.toolboxgaming.space/?id=725383877116761&preview=1
Reviewed 2026-11-30. Steps 4-6 specify melee feed after first Exhaust and ranged
after second. Steps 9-10 specify tanks/melee first, healers/ranged second.
H1 is regen, H2 shield, R1 physical ranged, R2 caster. Diagrams are schematic:
our numeric destinations preserve lanes, proximity order, and separation, rather
than treating image coordinates as measured safe spots. They rotate about the
boss using the middle tornado as relative south. First-set destinations are
explicitly enabled by the state machine; the later combined set does not reuse them.

nov30.jsonl is a compact, anonymized extract of the saved format-31 recording:
TheEpicOfAlexanderUltimate_PLD100_Ro_Be_2026_11_30_11_50_04.log
Its format-8 encounter export contains 37 pulls and 17,476 party snapshot rows.
1,762 unique exported action/time resolutions matched raw events within 15ms.
Party roles were matched by position; account IDs and names are not retained.
The binary parser used frame boundaries and validated each record's following tag.
Actor creation/destruction, HP updates, deaths/revives, tethers, movement, and
cast events are combined at each selected resolution. Drainage snapshots are
350ms before impact to preserve the tethers before the game removes them.
Other snapshots use the last state before impact. Helpers are retained as the
actual cone source, rather than substituting the boss for every cast.

Each row: pull, seconds into pull, action ID, local caster/target IDs, cast rotation,
actors, per-doll completed Exhaust counts, damaged target IDs, boss fixed-cone count.
Actor rows: [localID, OID, roleIndex(-1=enemy), x, z, rotation, currentHP, maxHP,
tetherID, localTetherTarget, dead]. Roles MT OT H1 H2 M1 M2 R1 R2.

487 resolutions: 206 Exhaust, 111 tornado cones, 73 doll feeds, 13 doll deaths,
64 baited boss cones, 17 fixed boss cones, and 3 Drainage. 62 feeds were below
25%; 11 were above it. This includes pulls 21/31 at 28.98%/29.45%.
These HP checks establish an unsafe feed, not sole responsibility for every wipe.

Independent impact reconstruction matches damaged target sets for all 111
tornado cones and 62 of 64 baited boss cones. Two boss-cone snapshots (pull 24
at 70.781s and pull 28 at 73.981s) disagree for M2 at the recorded impact;
these are explicitly retained as unresolved sampling/snapshot discrepancies.
No claim is made that every movement or server snapshot is reproduced exactly.
Nearest-player live targeting also need not match an earlier server snapshot.

Synthetic coverage checks all eight roles through both waves at 72 arena rotations,
cone separation, four-closest order, Sluice spacing, marker expiry, hazard veto,
opt out, preexisting and late-arriving dolls/tornadoes, shared-list ownership,
per-doll Exhaust progression, live tether ownership, pending HP, exact threshold,
zero HP, invalid assignments, moving Drainage circles, transfer, duplicate tether
notifications, and resolution. Recorded snapshots exercise personal doll hints,
Exhaust overlap, double tornado cones, dead-target exclusion, and Drainage overlap.

Limits: these Nov 30 pulls end before later combined Proteans resolve. No new
fixed spots are enabled for that sequence. Live in-game visual validation is pending.
Connecting green lines indicate destinations, not collision-free routes.

Raw recording SHA256: D9615C63D097442EB08E0544875EC70E8497928EC02330F5005BEC07C0490F40
