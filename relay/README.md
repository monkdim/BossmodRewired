# Export relay

A small Cloudflare Worker that receives fight exports from the plugin and files them where they can be read
again. It exists for one reason: the plugin cannot hold the credential that reaching the destination needs.

A write token is the whole password. Put it in this repository and it is public; put it in the compiled plugin
instead and it is still public, because a .NET assembly decompiles in seconds and the string sits there in
plain text. Either way you cannot rotate it without shipping a release, and everyone who has not updated goes
quiet.

Moving it here fixes that, and buys more besides. Because the relay sits in the middle it can change without
the plugin changing: rotate a leaked token, throttle somebody flooding it, or move to entirely different
storage, and every install that already exists follows along without noticing.

## Where the exports go

A private GitHub repository, for a reason specific to how this data gets used. It is the only destination that
removes the handoff. Chat attachments cannot be read without an authenticated session, so every file becomes a
manual download and re-upload before anything can be done with it. A repository can be cloned whole, in one go,
and it arrives versioned and diffable for free.

## Setting it up

1. Create a private repository for the data. It only ever holds exports, so it can be small and boring.
2. Create a fine-grained personal access token scoped to that one repository, with **contents: read and
   write** and nothing else. It should be able to do exactly one thing. That one permission covers the blobs,
   trees, commits and references the relay writes through, so nothing further is needed.
3. Install [wrangler](https://developers.cloudflare.com/workers/wrangler/), then from this directory:

   ```
   wrangler deploy
   wrangler secret put GITHUB_TOKEN  # the token from step 2
   wrangler secret put GITHUB_REPO   # owner/name of the repository from step 1
   ```

   `GITHUB_BRANCH` may be set as a plain variable if the branch is not `main`.

   To accept feedback as well, add the plugin's own repository to the token with **issues: read and write**,
   and set where the issues go:

   ```
   wrangler secret put GITHUB_ISSUE_REPO  # owner/name of the plugin repository
   ```

   Leave it unset and the feedback endpoint says so and files nothing. Exports are unaffected either way.

4. Wrangler prints the deployed URL. That is what goes into the plugin, and it is safe to hand out: it accepts
   writes and nothing else, and neither secret above is reachable through it.

## What it will accept

`POST /submit` takes an export: valid JSON, shaped like one (a numeric `schema` and an array of `samples`),
up to 32 MB.

That ceiling used to be 8 MB, and a twenty-four player alliance raid carrying everybody's weaponskills is
fifteen. The old limit was not arbitrary: the contents API wants the file base64 encoded, which is a third
larger again and has to exist beside the original and once more inside the request body, so the file was
costing roughly four times its own size in a worker that has a hundred and twenty-eight megabytes. Commits are
now built from their parts through the git API, which takes a blob as plain UTF-8 and never doubles anything.

`POST /feedback` takes what somebody typed into the plugin's feedback box, up to 8 KB, and opens an issue
with it. The message is fenced in the issue body so that nothing in it can pose as a heading or an
instruction once rendered, and the issue is labelled `from-plugin` and nothing else.

Anything else is refused before it reaches storage.

Those shape checks are filters, not authentication, and are not mistaken for it here. Whatever the plugin
knows in order to post is knowable by anybody holding the plugin, so both endpoints are writable by anybody
who cares to. The defence is that the relay can only ever append files to one repository and open issues on
another, the credential for both is not in it, and you can turn it off or replace it at any moment without
touching a single install.

That is also why the relay does not start anything. An issue it files sits there until a person with write
access reads it and applies a label. The work an agent does on this repository begins with that label, never
with an arriving report, because a report is text from a stranger and the alternative is letting a stranger
decide what gets written.


## Complete combat evidence (schema 5)

Deploy this relay before releasing a plugin that sends complete evidence. Summary-only sharing remains
supported. Full sharing defaults on for new installs and existing summary contributors; prior explicit opt-outs are preserved. It can be disabled in the welcome screen or settings.

The plugin writes `CombatEvidence/<sha256>/combat.log` beside its local summaries. This is an anonymized,
compressed BossMod replay, not a position sample collection. It preserves actor creation/destruction,
movement/facing, cast starts and effects, statuses, tethers, HP/MP/shields, party slots, client combat state,
waymarks and arena events. Actor names and typed actor/account references are replaced consistently within
the recording. User notes, system logs, raw network packets, RSV strings, inventory and level history are
excluded; the manifest lists excluded operation types and counts. Role assignments in the manifest are
explicitly **at export time**, not proof of the assignments used historically.

The compressed replay is split into 2 MiB pieces, each wrapped in JSON with a SHA-256 checksum. The exact
local JSON bytes are submitted, and each successful response contains their SHA-256. The manifest is sent
last, after all pieces are acknowledged. The relay checks each part's content hash and requires every
content-addressed filename before committing the manifest. A consumer must also verify the reconstructed
whole-file hash; the relay does not decompress and interpret the full recording.

Storage: `data/evidence/zone-<zone>/<recording-sha256>/part-<index>-<part-sha256>.json` and `manifest.json`.
The existing summary retains its usual path and points to this manifest. The `.uploaded` local marker is
written only after every part, the manifest and the summary succeed. Failed transfers keep their local
files. A one-time automatic backfill re-exports saved logs and awaits upload receipts one recording at a time.
It starts after welcome/setup close, pauses between recordings in duties, and persists completion only after
every file is acknowledged. Failures retry after five minutes, up to three attempts per launch, then resume
next launch; verified files are skipped. **Export every recording** remains available manually.
Changing the destination relay invalidates the previous receipt for retry purposes.

Reconstruct a checked-out recording without installing the plugin:

```sh
python relay/reassemble-evidence.py /path/to/manifest.json /path/to/combat.log
```

The resulting file opens in the plugin replay viewer. Older summaries cannot recover events already
omitted: re-export the original `.log` recordings with the new plugin. No plugin can recreate events the
recorder never captured. Keeping the original log, canonical evidence and upload pieces uses additional
local storage; compression and content-addressed reuse avoid duplicating an identical re-export.

Tests: `node --test relay/evidence.test.mjs`, plus `Tests/ReplayEvidence` against the built plugin.

## Resumable uploads (1.28)

The entry Worker forwards the request stream to one SQLite-backed `UploadCoordinator` Durable Object
per destination repository/branch. Parsing, native base64 decoding, checksum validation and GitHub commits
run there, outside the entry Worker's small CPU allowance. The object serializes the complete commit
operation across installations, bounds its in-memory queue to four requests, and returns a retry delay
when busy. Deploy `wrangler.toml` with its binding and migration before releasing the plugin. This uses
the existing account plan; no paid-plan upgrade is required by the configuration.

The coordinator does not acknowledge queued work: success is returned only after GitHub accepts the
commit. It skips identical Git blobs, creates immutable blobs once even during branch-conflict retries,
and forwards GitHub rate-limit cooldowns. Object eviction can interrupt a request, but retrying it cannot
lose an acknowledged recording or create another identical commit. No player names or installation IDs
are added to the protocol.

All successful submissions, including summaries, now return JSON `{path, sha256}`. Older clients accept
this response too. New clients save endpoint-and-checksum-bound `.receipt` files for each part, manifest
and summary; the existing recording-level `.uploaded` file still means the entire transaction succeeded.
Interrupted uploads skip acknowledged chunks, retry transient failures up to six attempts with exponential
backoff and jitter, and honor `Retry-After`. Permanent rejections or checksum mismatches remain failures.
Sharing opt-outs and shutdown prevent further requests. Failed backfills remain eligible on next launch.

Transport tests: `dotnet run --project Tests/Uploads/Uploads.csproj -c Release`. Its `--live` mode accepts
an endpoint, two pairs of anonymized manifest/summary paths, and a separate test receipt directory to run
two independent clients without altering the game's own upload receipts.
