# Rewired insights

This is a private, offline report. Keep the output directory outside the plugin and repository. The HTML contains small-group aggregates. Statistics default on only with complete automatic recording sharing to the official Rewired endpoint. Either the replay switch or the separate usage switch disables them. Summary-only, disabled and custom-relay installations cannot report. The client waits for welcome and setup to close. Release the client only after the dedicated service is configured and tested.

## Refresh the snapshot

Use Python 3.11+ and Git. Run `python -B tools/insights/refresh.py PRIVATE_DIRECTORY` from the checkout. It fetches the three main branches into bare repositories, updates the traffic snapshot, retrieves aggregate counts from participating installations if configured and builds the HTML and feature CSV. Use `--offline` to rebuild without network access. Existing mirrors and aggregate data directories can be supplied with `--history` and `--data`.

Run daily to retain download history. GitHub exposes [clone counts for a rolling 14 days](https://docs.github.com/en/rest/metrics/traffic). Provide a repository-scoped read credential via GITHUB_TOKEN for clone access. Missing access preserves previous clone data. The release snapshot counts latest.zip assets only. Counts include reinstalls, CI and verification. Version and duty adoption come only from installations with usage reporting enabled. Duty display names are optional in private/duties.json, keyed by ContentFinderCondition number. Optional audit.json and audit-date.json are dated manual replay snapshots. Refreshing Git history never reclassifies a duty automatically.

## Review new changes

The queue lists first-parent commits after the reviewed points in build.py. Inspect diffs and earlier code before attributing a feature. For each entry in features.json, supply the title, Rewired commit, original comparison, Reborn comparison and findings. A comparison may use a commit prefix followed by a vertical bar and a scope label. Confirm the earliest applicable mainline commit with git log --first-parent --reverse -G and the first-parent diff. Include scope differences and inherited implementations. Dates use the committer's local calendar. They establish chronology only. Advance the reviewed points after reviewing the queue. The builder fails on ambiguous or missing mainline hashes.

## Cloudflare rollout

Use the separate Worker and database in relay/insights. The Worker initializes a dedicated SQLite Durable Object with its own schema. The observability setting disables Worker logs and the binding limits event ingestion to 120 requests per minute per Cloudflare location. Configure independent high-entropy secrets HASH_KEY and READ_KEY (at least 32 characters each). Keep the read secret off clients. Confirm the actual Worker endpoint matches the client and the report builder before releasing. Disable request-body logging. Rate-limit the public POST endpoint before deployment. A public client cannot prove that every report is genuine. Test two clients, a retry, a declined client and an unauthorized summary request. Run the private refresh with INSIGHTS_READ_KEY set to the Worker read secret. For a preflight deploy use a unique DATASET variable, then deploy without it for production. The scheduled task compacts the production counts daily.

The Worker accepts a UTC day, a random monthly key, the plugin version, one duty ID and a fixed list of enabled switches. The host sees network metadata including IP. The application stores separate keyed digests per period and metric, never replay IDs, names, tokens from static groups, IP addresses or account identifiers. The daily Worker cron replaces expired digests with totals after a grace day. Aggregates persist. Opt-out cancels pending reports and attempts to delete the local key. Opting back in or reinstalling can count twice. A feature being enabled does not establish that the player used it.

## Local checks

Run `dotnet run --project Tests/Insights -c Release` and `node --test relay/insights/worker.test.mjs` with Node 24. These use a mock HTTP handler and an in-memory SQLite database. No player traffic is sent.
