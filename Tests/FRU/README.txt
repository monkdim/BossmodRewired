FRU NAUR validation — 1.22.0.0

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

First update covers fixed-tether and Fall of Faith guidance, Diamond Dust pre-knockback spots,
personal mirror baits, E/W Light Rampant puddles/towers/orbs and central tower/Banish guidance.
Later defaults include corrected Relativity priorities, static Apocalypse spreads and a new
NAUR Darklit role-quadrant solver. This is not completion of the entire FRU audit: later-phase
personal guidance, especially P5 non-tank tower and step markers, remains follow-up work.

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
