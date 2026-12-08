# Idyllic Dream — DN uptime personal guidance

Local changes only; neither this update nor the accompanying Superchain fixes are approved for publication.

The guide is enabled by default. It gives the local player one green destination and an instruction for the current step: desired clone tether, first stored-attack pocket, true-light-party platform spread, alternating defamation/stack assignment, elemental tower, elemental effect/cone position, replayed clone stack, and stored portal attacks. A marker is withheld when the assignment is missing or the checked destination is covered. Actual party-role configuration is required for G1/G2; the production guide does not guess roles from jobs.

DN uptime uses north-edge NE/NW defamations with everyone else south, then east/west stacks near the hitbox. Stack joiners follow the actual marked player. The initial player-clone clock and the locked wurm determine the temporary group; platform assignments still use true G1 west/G2 east. Tower markers retain the existing light-vulnerability swaps. Wind tower markers aim the knockback onto the other platform, dark tower markers aim outward, and Pyretic asks the player to hold. The two later clone stacks move toward the gap between the clones, keeping tanks and the party in separate stacks.

Repeated/late packets remove only their matching clone mechanic. Dead-target visual events can advance the sequence even when no defamation damage event follows. First-wave circle resolution no longer removes the four cones early, and their timing includes the initial preview cast duration.

## Sources

- Selected [WTFDIG strategy](https://wtfdig.info/74/m12s#modified::clonerel:bc:dnuptime), source `mczub/wtfdig` snapshot `aa793755343179259e211eb60def2d85d59c33ac`, `src/routes/74/m12s/data.ts` DN uptime and shared DN sections.
- Cactbot snapshot `33896d3e20a0e0e69d5ab3d5b8bc0129a13615bd`, `ui/raidboss/data/07-dt/raid/r12s.ts`, clone visual/stack event counting and dead-target handling.
- Uploaded data snapshot `8af7ea0a1fb92999e552ac97d7f588fc29e13f3e`. Recordings `0852b2fa6e10676f39dccf1c7391d4128be5fefacc81696fa27fe6ee41a192ea` and `593a26cb9aace53094b0dffb1b807443bc2a1b63cb856354921d7e18f28a34da` are two viewpoints of the same session: 13 full phase-two pulls, eight Idyllic openers, six reaching the initial stored attacks/platforms. Do not count them as independent sessions.
- Older regression recording `d111ad5f80e97027afacb9c16648ec97a3bbd4aa45cdb7f6c6a830ba97111b8a` includes partial Idyllic and three additional Superchains.

## Validation

The test executable references the built production DLL, rather than copying the guide implementation.

```powershell
dotnet build BossMod/BossModReborn.csproj -c Release
dotnet run --project Tests/IdyllicGuidance -c Release -- --checks "<game/sqpack>"
dotnet run --project Tests/IdyllicGuidance -c Release -- "<combat.log>" "<guidance.json>" "<game/sqpack>"
python Tests/IdyllicGuidance/verify-recordings.py "<guidance.json>" "<idyllic-probe.json>"
```

732 deterministic checks cover all eight roles, both clone spawn orders, stack-first and defamation-first layouts, reverse/duplicate packets, dead targets, missing roles, opt-out, platform spread spacing, tower swaps, wind landing, outward dark lasers, Pyretic, and both cardinal/intercardinal replay stacks, and stored-pattern portal/final pockets. These are controlled geometry/behavior tests; they are not evidence of a full Idyllic clear.

Replay tests run the real encounter state machine and check personal markers against active danger shapes and arena bounds. Their role layout is an explicit test fixture, not a claim about the uploader's chosen G1/G2. The separate Python verifier checks markers against recorded attack positions/rotations and live stack targets. The first stored wave has 60 recorded attacks across both viewpoints; warning timing is within 0.183 seconds of impact and the four cones remain present after the earlier circle hit.

The new session reaches tower previews but does not resolve elemental towers or reach Temporal Curtain. Later knockback/element/replay-stack guidance is strategy/geometry-tested, not recording-verified; portal instructions use the existing stored-shape detector and still need a capture reaching that section. Markers do not certify the movement path to them. Full-recording review retains two pre-existing overdue state warnings (10114 and 20011) in the older log; none should be described as newly caused by Idyllic.

Raw player recordings and generated observation files stay outside the source repository.

Final local run: 16,234 Idyllic marker samples across three raw recordings, zero marker failures. Both new viewpoints have zero module errors; the older recording retains only its two known overdue warnings. Independent impact verification passed 480 pocket/impact comparisons, 56 other-defamation checks and 24 live-stack checks. The accompanying Superchain pass checked 366 recorded attacks and 29,858 marker samples across five recordings with zero failures. All 11 broader regression suites passed. Counts across viewpoints are observations, not unique mechanics.
