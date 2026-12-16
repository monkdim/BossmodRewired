# M12S arena markers and debrief validation — December 10, 2026

Unpublished working changes based on release 1.34.0.0. Production assembly SHA-256: `1a7a19a021f4d738ddd022086ac93088e83a61f85127212d65ada6d516f98974`.

## Changes

- Rep1 initial Clone Relative formation accounts for the first volley's two bait sources and four cones. It preserves each role quadrant, the selected fire pair, both dark bait recipients, five-yalm hit separation and clone proximity. Search is bounded, cached per pattern, and independent of party-list order. Incomplete or unsolved geometry retains the assigned spot with hazard warnings rather than inventing a safe result.
- Known personal destinations remain visible in red when covered; unsafe movement lines and HOLD instructions are suppressed. Rep2 retains assignments despite displaced jumps or contested far baits. Unknown or changed assignments still withhold guessed positions.
- Superchain uses mutation and boss-target events for tank swap cues, observes successful Shirk, and retains a warning after the player's first candy hit.
- Party markers draw a floor ring, raised world symbol/light posts and matching overhead symbol through the world renderer. They never set actual game waymarks or signs. Existing opt-in, role requirements, world projection and billboard preferences apply.
- Live wipe debrief and replay exports include deaths, recent damage/healing, HP/shield snapshots, statuses and narrowly supported mechanic findings. Simultaneous damage is summarized. Unknown causes and unverified stack assignments are explicit. Local names are opt-in; shared debriefs use slots/jobs. Export format is 10.

## Validation

- Clean production Release build: success, six existing obsolete gauge warnings.
- Banana Codex/Rep1/route suite: 34,542 checks. Includes 12 captured first-volley patterns and reversed party/source/cone ordering.
- Production beta/static/debrief/tank cues: 143 checks. Covers persistent blocked markers, duplicate death/action events, missing stack eligibility, unknown attribution and name omission.
- Production Superchain/Idyllic fixtures: 1,282 checks; Idyllic guidance: 732 checks; replay evidence: 78 checks.
- Both complete December 9 community recordings replayed against the final DLL: 138,735 player-state samples, 22,128 accepted direct routes, 5,357 unsafe shortcuts suppressed, zero assertion failures. All 12 recorded first-volley patterns produced validated adjusted formations. Role assignments in this harness are explicit fixtures, not inferred uploader settings.
- Recordings are two viewpoints of the same session, not 42 independent pulls. Metadata contains 14 P1 and 7 P2 encounter segments; the debrief groups them into 20 continuous combat pulls. Local named and community anonymized recordings agree on 226 deaths and eight supported mechanic findings. Every local character name was checked absent from the community debrief.
- One existing state-machine overdue transition (30234) occurs in each viewpoint, also present before these edits. It remains unresolved and is not counted as a new guidance assertion failure.
- Tests use installed game data. NuGet vulnerability metadata could not be refreshed offline; this was a warning, not a test failure.

## Evidence and limits

Community evidence SHA-256 IDs:
- `7bcf3a4630b586b12b5a2262668e40000888f98ed02220b4309a51976c31f69e`
- `e935abe046033f97a3e36397ee799a69b13bd9668ccac20448e91f0791498d36`

Evidence snapshot: `bf5444daeb99dde21506ca349bbc3c0d1f5b7956`. A third upload remained incomplete at the last check and was not treated as validated evidence.

The first-volley targeting model was checked against recorded 46302/46304 resolution events, not assumed from the second volley. Cactbot and the locally saved WTFDIG Clone Relative setup were cross-references; recordings drove the geometry tests.

Actual in-game waymark visibility, size, depth occlusion and visual comfort still need an in-game check. Replay tests establish assignment behavior, not final screen appearance. The debrief is not a complete blame engine: it does not attribute every overlap to its originator or infer a missing healer action from a death. No deployment, release, installed-plugin replacement or relay modification was performed for this batch.
