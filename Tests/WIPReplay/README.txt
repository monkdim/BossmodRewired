WIP encounter replay validation

This harness loads the actual plugin assembly. It requires the local FFXIV game
data and Dalamud runtime libraries; CI's portable tests cannot supply game data.
Build the plugin in Release, then build WIPReplay.csproj in Release.

Focused production checks:
  dotnet run --project Tests/WIPReplay -c Release -- --checks <game-sqpack-path> Tests/WIPReplay/Fixtures/recorded-chases.json Tests/WIPReplay/Fixtures/modules.json

Full recording validation:
  dotnet run --project Tests/WIPReplay -c Release -- <recording.log> <report.json> Tests/WIPReplay/Fixtures/modules.json <game-sqpack-path>

The module list is explicit so WIP modules can be evaluated without changing the
user's global maturity setting. Every selected boss instance is run through the
production state machine and components. Hints and AOEs are sampled for all raid
members. Recorded cast/event operations drive the module without synthesized
mechanic decisions. Reports include errors, component coverage, prediction
diagnostics, and damage-position checks.

Recorded-chases.json contains only timestamp/action/position extracts and source
hashes, with no character names or account IDs. Eleven Cloud of Darkness sequences
include nine complete 17-hit sequences and two interrupted/incomplete sequences.
Checks also cover repeated stack cleanup with canonical-upload target IDs, face
debuff changes, independent arithmetic answers for Construct 7, small-character
wall knockbacks, movement requirements, and the 39-ready/10-WIP activation gate.

Limits: frame positions can differ from the server's damage snapshot. AOE origin
offsets and visual-cast IDs are not independently valid accuracy assertions.
Proximity AOEs intentionally allow reduced damage outside the near-danger circle.
Thin Ice requires live movement input, so that hint branch is explicitly excluded.
Rendering is not exercised. A successful replay does not prove every rare mechanic
branch is covered. See docs/encounter-review-2026-12-02.html for all 49 decisions.
