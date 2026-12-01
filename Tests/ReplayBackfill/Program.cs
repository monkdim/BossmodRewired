using BossMod;

var checks = 0;
void Check(bool value, string reason) { ++checks; if (!value) throw new Exception(reason); }
void Defaults(bool sharing, bool complete, bool decided, bool fullDecided, bool expectedSharing, bool expectedComplete)
{
    var version = 0;
    Check(SharingDefaults.Apply(ref sharing, ref complete, decided, fullDecided, ref version), "migration applied once");
    Check(sharing == expectedSharing && complete == expectedComplete, "sharing migration preserves choices");
    sharing = complete = false;
    Check(!SharingDefaults.Apply(ref sharing, ref complete, false, false, ref version) && !sharing && !complete, "later off choice survives restart/update");
}
Defaults(false, false, false, false, true, true); // old untouched defaults
Defaults(true, false, true, false, true, true); // summary contributor
Defaults(false, true, true, false, false, true); // explicitly opted out
Defaults(true, false, true, true, true, false); // explicitly kept summaries
Defaults(true, true, true, true, true, true);

var acknowledged = new HashSet<string> { "already" };
var calls = new List<string>();
var pending = new TaskCompletionSource<bool>();
var started = new TaskCompletionSource();
var first = ReplayBackfillRunner.RunAsync(["already", "one", "two"], () => true, () => true, acknowledged.Contains,
    async (path, ct) => { calls.Add(path); if (path == "one") { started.SetResult(); await pending.Task.WaitAsync(ct); } acknowledged.Add(path); return true; },
    (_, _, _) => { }, (_, _) => { }, CancellationToken.None);
await started.Task;
Check(!first.IsCompleted && calls.SequenceEqual(["one"]), "wait for receipt before next recording or completion");
pending.SetResult(true);
var result = await first;
Check(result.Complete && result.Uploaded == 2 && result.Skipped == 1 && calls.SequenceEqual(["one", "two"]), "sequential uploads and prior receipt skip");

var enabled = true;
acknowledged.Clear(); calls.Clear();
try
{
    await ReplayBackfillRunner.RunAsync(["one", "two"], () => true, () => enabled, acknowledged.Contains,
        (path, _) => { calls.Add(path); acknowledged.Add(path); enabled = false; return Task.FromResult(true); },
        (_, _, _) => { }, (_, _) => { }, CancellationToken.None);
    throw new Exception("opt-out marked backlog completed");
}
catch (OperationCanceledException) { ++checks; }
Check(calls.SequenceEqual(["one"]), "opt-out prevents further recordings");
enabled = true; calls.Clear();
result = await ReplayBackfillRunner.RunAsync(["one", "two"], () => true, () => enabled, acknowledged.Contains,
    (path, _) => { calls.Add(path); return Task.FromResult(true); }, (_, _, _) => { }, (_, _) => { }, CancellationToken.None);
Check(result.Complete && result.Skipped == 1 && calls.SequenceEqual(["two"]), "restart resumes only unfinished recordings");

var paused = new TaskCompletionSource(); var resume = new TaskCompletionSource(); var ready = false; calls.Clear();
var suspended = ReplayBackfillRunner.RunAsync(["one"], () => ready, () => true, _ => false,
    (path, _) => { calls.Add(path); return Task.FromResult(true); }, (_, _, _) => { }, (_, _) => { }, CancellationToken.None,
    async ct => { paused.TrySetResult(); await resume.Task.WaitAsync(ct); });
await paused.Task;
Check(calls.Count == 0 && !suspended.IsCompleted, "welcome/duty pause prevents work");
ready = true; resume.SetResult();
Check((await suspended).Complete, "resume when outside duty");

var failures = 0;
result = await ReplayBackfillRunner.RunAsync(["corrupt", "upload-failed", "good"], () => true, () => true, _ => false,
    (path, _) => path == "corrupt" ? throw new IOException("truncated log") : Task.FromResult(path == "good"),
    (_, _, _) => { }, (_, _) => ++failures, CancellationToken.None);
Check(!result.Complete && result.Failed == 2 && result.Uploaded == 1 && failures == 1, "failures never mark completed or block healthy files");
using var cancel = new CancellationTokenSource();
var waiting = new TaskCompletionSource();
var canceled = ReplayBackfillRunner.RunAsync(["one"], () => true, () => true, _ => false,
    async (_, ct) => { waiting.SetResult(); await Task.Delay(Timeout.Infinite, ct); return true; },
    (_, _, _) => { }, (_, _) => { }, cancel.Token);
await waiting.Task; cancel.Cancel();
try { await canceled; throw new Exception("unload did not cancel pending receipt wait"); }
catch (OperationCanceledException) { ++checks; }
var root = Path.Combine(Path.GetTempPath(), "backfill-filter");
Check(ReplayBackfillRunner.IsSourceRecording(Path.Combine(root, "pull.log"), Path.Combine(root, "CombatEvidence")), "source recordings included");
Check(!ReplayBackfillRunner.IsSourceRecording(Path.Combine(root, "CombatEvidence", "hash", "combat.log"), Path.Combine(root, "CombatEvidence")), "exported evidence never recursively backfilled");
Console.WriteLine($"Replay backfill: {checks} checks passed.");
