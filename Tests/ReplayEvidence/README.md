# Complete replay evidence regression

Build `BossMod/BossModReborn.csproj` in Release, then run:

```
dotnet run --project Tests/ReplayEvidence -c Release
dotnet run --project Tests/ReplayEvidence -c Release -- <original.log> <output-directory>
```

This runs the real plugin parser and exporter. It checks event type/order/time, actor reference consistency,
names/account replacement, movement/facing, casts, status expiry/stacks/source, tethers, HP/MP/shields,
action effects and party slots. It verifies each upload piece, reconstructs the canonical local file byte
for byte, and verifies deterministic re-export. The default fixture excludes private user notes and tests
actor renames. Saved private recordings are not committed.

Local validation on 2026-12-01:

| Recording | Retained combat events | Excluded non-combat operations | Compressed bytes | Parts |
|---|---:|---:|---:|---:|
| M12S, November 24 | 1,446,076 | 15 | 19,761,734 | 10 |
| TEA, November 30 | 2,077,547 | 37 | 25,197,638 | 13 |
| Puppet's Bunker, August 30 | 3,311,553 | 33 | 39,161,172 | 19 |

The manifest enumerates excluded operation types. The files above passed 25,478,163 field and integrity
checks. This verifies export preservation, not correctness of mechanic guidance or live server deployment.


Live verification on 2026-12-01: the deployed relay rejected a corrupted part, then accepted all ten
M12S parts, the manifest and the full local summary. Downloading the committed files from the data
repository reproduced every submitted JSON byte and the 19,761,734-byte canonical replay exactly.
Reconstructed SHA-256: `0637f1b8813739278212e316d3d1f84b551fd39d3c9f67251d9231b293b8f927`.
This checks the deployed storage path independently of the upload receipts.
