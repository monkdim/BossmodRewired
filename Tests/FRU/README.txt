FRU NAUR validation — 1.23.0.0

Run: dotnet run --project Tests/FRU/FRU.csproj -c Release

This suite compiles the production assignment helper, configuration, Bound of Faith and
NAUR Light Rampant components against small framework stand-ins. It covers all 56 ordered
fixed-tether pairs, all 28 puddle pairings, star-chain lengths, legal Darklit tether patterns,
event order, missing evidence, duplicate events, stage transitions, marker suppression,
both orb patterns with all eight party destinations, and legacy/default configuration behavior.
These are synthetic component tests, NOT recorded FRU pulls or in-game visual tests.
Build and publish workflows run this suite alongside the existing regression suites.

New configurations use NAUR mechanic defaults. Existing configurations retain their strategy
until the user selects "Apply NAUR mechanic defaults" in FRU settings. The preset leaves
every AI-only field unchanged. Confirm party roles before pulling.

The P3–P5 update adds current/next Relativity instructions; personal Apocalypse water,
Spirit Taker and tank-bait guidance; Darklit towers, cone baits, water-swap partners and
spreads; CT prompts, location-based cleanses and final role spreads; Paradise healer/DPS
towers; Polarizing TMRH steps; and P5 Akh Morn/Fulgent instructions. P4 Akh Morn defaults
to 4/4. Optional 7/1 explicitly names the first solo tank and reverses it after CT.

LateTests exercises the production UR, Apocalypse water, Darklit, CT assignment, Akh Morn,
Paradise tower and Polarizing components (extracted into their own files where needed).
Coverage includes all 2,520 Apocalypse timer distributions with reversed party orders,
all UR fire/ice combinations and eight Y rotations, legal Darklit tether cycles/water pairs,
CT duplicate statuses, both Akh Morn variants and activation ordering, all three Paradise
orientations/both wing orders, and four Polarizing waves at eight boss rotations.
Geometry assertions cover tower/cleave/tether separation, crystal and player separation,
unknown evidence, event duplicates and resolved-marker cleanup. These tests use framework
stand-ins; they do not validate real network timing, rendering or full encounter replay.

First release P1/P2 guidance remains included. Existing users who applied the complete
NAUR preset automatically get P3–P5 guidance; custom legacy setups need the preset button.
AI-only fields remain unchanged. Manual Darkest Dance defaults OT; Somber far bait MT.

Sources inspected 2026-11-30:
https://naurffxiv.com/ultimate/fru
https://docs.google.com/presentation/d/1Pm3BkfrJqjcm7688RrNDdh4oYuYS_VmHr6ALqjbZInE/edit
https://docs.google.com/presentation/d/1VqIifgNf8RzXIWb8EGGVdKvOtKk0HmhPcHIMpizYuig/edit
https://docs.google.com/presentation/d/1ncHCSP8NUA_XlrdiRYVmHUgtuMiT_g0q_TpISp6KbyI/edit
https://docs.google.com/presentation/d/1kFM5ggrIj86Mc2EcYS5RfFgF_pawSRk7-vryQmQb2Is/edit
https://raidplan.io/plan/gU44027CtpmKs-sC
P1/P2 diagrams were rendered and inspected for clocks, fixed tethers and the LR route.
The bundled FRU timeline matches current OverlayPlugin/cactbot. This does not import its TS runtime.

Pending evidence: FRU replays covering both halo sides, FoF element patterns, marked supports/DPS,
axe/scythe Diamond Dust, LR same-role/cross-role puddles and both orb patterns. Compare actual
snapshots/damage with marker timing before claiming replay validation.

P3–P5 sources also include the CT presentation:
https://docs.google.com/presentation/d/1dz7IPrYxMPT1Qc81aLi-s8pVQQ3AzD_P6nheLcdhH0o/edit
https://slides.com/ultiproject/frup5/scroll
P4 diagram pages 15 (Darklit) and 20 (CT) inspected visually. CT southern-corner melee
spots are adjusted to avoid the fixed north crystal, rather than blindly rotating the picture.
No FRU-named file found among 511 files in the configured default replay directory on
2026-11-30. This is a filename inventory, not an exhaustive archive/zone-ID scan.
