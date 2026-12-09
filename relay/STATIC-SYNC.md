# Party markers and static sync beta

Two separate opt-in settings appear under **Party markers and static sync (beta)**:

- **Matching player labels and party destination markers** works without a server or another plugin user. Assign all eight party roles and select the encounter strategy. Currently supports verified M12S destinations; unknown or covered destinations are omitted. Your own spot stays green and marked YOU. Other roles use secondary-colored labels: A/MT, B/OT, C/H1, D/H2, 1/M1, 2/M2, 3/R1, 4/R2.
- **Static sync** creates or joins a private persistent room. The leader edits Party roles assignment and supported encounter settings normally. Changes propagate between pulls. Five connected users can share assignments for all eight party members; non-plugin members do not block synchronization.

The initial explicit settings allowlist covers M12S strategies/Idyllic assignments, FRU mechanic assignments/strategy choices, and TEA doll/Nisi/intermission assignments. Display, opacity, beta guidance, uploads and automation remain local. Adding supported settings requires an explicit allowlist entry and validation. Members retain their own configuration for saving and restore it when leaving.

All labels and destinations are plugin drawings. No real FFXIV player signs, chat messages or waymarks are changed. People without the plugin see no changes.

## Reliability and privacy

The separate `bossmod-rewired-static` Worker uses one SQLite-backed Durable Object per static. It does not share the uploader's queue, but both services share account allowances. Hibernating WebSockets keep idle connections open. Clients automatically reconnect, discard stale outbound messages and fetch the current revision.

Invitations and leadership use separate credentials. Only the leader can publish settings. Leadership handoff rotates the owner credential and demotes old owner connections. Recent combat presence freezes server-side updates; clients also defer applying changes during a pull. Personal configuration remains available during disconnection; shared group drawings hide when synchronization is stale. Local-only group markers remain independent of the relay.

Rooms store settings and role assignments using room-specific HMAC fingerprints. Names and raw content IDs are not sent. Party mapping is independent of the viewer's party order. A shared plan requires matching plugin builds and party rosters. Fight events and marker movement are calculated locally rather than relayed continuously.

Credentials stay in the user's local plugin configuration and are excluded from shared plans. Keep invitations private. Room creation, message sizes, message rates and concurrent connections are bounded.

## Development

Deploy separately with `wrangler deploy --config relay/wrangler-static.toml`; this does not publish the Dalamud plugin or alter recording uploads.

`relay/static.test.mjs` exercises five clients/eight roles, authentication, combat freeze, competing revisions, reconnects, handoff and persistent restart in Miniflare. Optional production C# client arguments exercise automatic recovery after a forced drop. The fault-injection command exists only in the simulator's test source.

`Tests/M12Readability` uses the actual production DLL for configuration restoration, per-viewer cone safety, local-only markers, route filtering and live beta opt-out, plus saved M12S replay checks. Replay roles are an explicit test fixture, not inferred uploader assignments.

The streamlined M12S beta and in-world opacity are separate settings. Opacity does not change radar opacity or the screen-risk pulse. Rebuild `world_overlay_ps.cso` whenever its HLSL changes.
