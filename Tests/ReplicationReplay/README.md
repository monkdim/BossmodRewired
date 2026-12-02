# Replication 2 full-module replay validation

Build the plugin first, then run this Windows/.NET 10 executable with a complete
anonymized `combat.log`, an output JSON path, and an installed FFXIV `game/sqpack`
directory. An optional fourth argument includes sampled routes in the output.

```
dotnet build BossMod/BossModReborn.csproj -c Release
dotnet run --project Tests/ReplicationReplay -c Release -- recording.log report.json "C:/path/to/FFXIV/game/sqpack" samples
```

For a full corpus, build this runner, then use Python 3:

```
python Tests/ReplicationReplay/run-corpus.py manifest.json output --game-data "C:/path/to/FFXIV/game/sqpack" --snapshot DATA_COMMIT
```

The local manifest is an array of objects with `id` (recording SHA256), `zone`, and
`replay` (absolute log path). The wrapper selects Savage zone 1327, runs two
recordings at a time, checks predictions and coverage, and writes `summary.json`.

The runner uses the production replay parser, world state, encounter state machine,
staging assignments, replay predictions, personal guide, and visual relevance
filter from the built DLL. Game data is read locally; Dalamud and the game are not
controlled. Raw recordings are not checked into this repository.

For every recording it checks sampled routes for correct endpoints, arena containment,
and independently sampled clearance from pending replay hazards and other players'
live proteans at the predicted
travel time. It checks that visual filtering preserves hazards covering the player
or destination, the path does not cut through the boss, and the arrival meets the
mechanic deadline. It compares replay jump, cone, defamation and stack predictions with
actual resolution packets and measures position/timing errors. Hypothetical
stack-to-stack probes start at the first stack's center with the recorded live
hazards and deadline; they do not modify subsequent replay state.

The executable fails on a route/filter invariant violation. The corpus wrapper also
checks missing or mismatched replay predictions. Failed-tower packets can follow the
stack packet at the same location and must not consume the next prediction. Module
timeout diagnostics during wiped pulls are retained in reports for inspection.

`validation.json` records the release corpus snapshot, recording hashes and aggregate
results. Independent player recordings of the same pull are retained here to test
both event streams; these counts are not counts of unique pulls or successful clears.

This is a headless full-module test, not a rendered radar or in-game usability test.
Moving players can change live protean directions; paths are recalculated and are
guidance, not automatic movement. A missing/contradictory assignment or unreachable
deadline must withhold a personal route and preserve the hazard overview.
