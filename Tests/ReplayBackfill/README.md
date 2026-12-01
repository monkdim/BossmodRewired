# Automatic recording backfill

`dotnet run --project Tests/ReplayBackfill -c Release`

Checks migration from untouched and summary-only defaults, preservation of explicit opt-outs, and
persistence of later off choices. The real backfill runner is exercised with delayed receipts to prove
serial uploads, no premature completion, skipping acknowledged files, cancellation during upload,
resume after interruption, pauses while not ready, and continuing past failed recordings. Exported
combat evidence is excluded from recursive source discovery.

`Tests/ReplayEvidence` additionally loads the actual plugin settings serializer, migrates an old config,
and verifies that the off switch and completed-backfill checkpoint survive save/reload. Its saved-log
round trips continue to check that names are removed and combat events survive export.

Automatic historical work starts only after the welcome/setup windows close, while logged in and outside
a duty or recording. It finishes an in-progress recording before pausing between files. A backlog version
is marked complete only after every discovered recording has a verified upload receipt. Failures retry
at five-minute intervals, at most three passes per launch, then resume next launch. Original recordings
are retained, and new completed duties use the existing automatic-export path.
