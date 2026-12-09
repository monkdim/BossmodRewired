# Beta validation — December 9, 2026

Production assembly SHA-256: `b110d4e48d3e5b2fb4c6c8c419bf55469c8742fe623731d5166989f0aff3443a`.

- Clean Release build passed. Six existing obsolete job-gauge warnings remain.
- 129 production checks passed: independent opt-ins, opacity and embedded shader, local-only markers, combined stack labels, per-viewer Curtain Call safety, role mapping, settings validation, original configuration preservation and restoration.
- Seven saved Savage recordings from the December 8 community inventory covered both M12S phases: 336,276 player-state samples, 66,472 direct-route checks accepted, 16,318 unsafe shortcuts withheld, zero new check failures. All five recorded state-machine diagnostics also occur in the prior baseline reports.
- Replay checks exercise live beta on/off switching and explicit test-fixture roles. They do not establish the uploaders' actual configured assignments. Covered destinations are withheld rather than presented as safe.
- Existing production Idyllic checks: 732 passed. Superchain/Idyllic fixtures: 1,282 passed. Eleven broader suites passed, including Banana Codex, encounter updates, FRU, TEA, timelines, learning and uploads.
- Relay integration: 30 checks passed, including five clients sharing eight roles, leader-only changes, combat freeze, revision conflicts, handoff, persisted restart and forced automatic reconnection of production C# clients.
- Live Cloudflare verification: five production clients applied eight synthetic identities and supported mechanic settings, then reconnected to the persisted plan. No actual player identities were used.

The separate static relay is deployed as `bossmod-rewired-static`, version `3f36e5c6-079f-4884-a81c-14881ee4f2ec`. The existing upload Worker was not modified. This plugin build has **not** been published to the Dalamud feed.

Current group destination coverage is verified M12S providers, not every encounter. The shared-settings allowlist covers M12S, FRU non-AI mechanic settings and TEA doll/Nisi/intermission assignments. Later Idyllic states absent from these recordings have fixture coverage rather than new live-pull validation. Actual in-game rendering and layout still require an in-game beta check; replay checks and shader compilation cannot establish visual comfort.
