using Dalamud.Bindings.ImGui;
using System.IO;
using System.Threading;

namespace BossMod;

public sealed class AutomaticReplayBackfill : IDisposable
{
    private static SetupConfig Config => Service.Config.Get<SetupConfig>();
    private static bool Enabled => ExportUploader.Wanted && Config.ShareFullReplayEvidence;
    private Task<ReplayBackfillRunner.Result>? _task;
    private CancellationTokenSource? _cancel;
    private volatile bool _ready;
    private bool _wasEnabled;
    private bool _stopping;
    private int _attempts;
    private DateTime _retryAt;
    private string _directory = "";
    private string _endpoint = "";
    private string _current = "";
    private int _done;
    private int _total;
    private ReplayBackfillRunner.Result? _status;
    private float _progress;
    public bool IsRunning => _task != null;

    // Called on the UI thread even while the recording window is closed.
    public void Update(DirectoryInfo logDir, bool ready)
    {
        if (_stopping)
            return;
        var enabled = Enabled;
        _ready = ready && enabled && !_stopping;
        if (enabled && !_wasEnabled)
        {
            _attempts = 0;
            _retryAt = default;
        }
        _wasEnabled = enabled;
        if (!enabled || _stopping)
            _cancel?.Cancel();

        if (_task?.IsCompleted == true)
        {
            if (_task.IsCompletedSuccessfully)
            {
                var result = _task.Result;
                if (result.Complete && enabled)
                {
                    Config.CompletedEvidenceBackfillVersion = ReplayAnalysis.ReplayExport.FormatVersion;
                    Config.CompletedEvidenceBackfillDirectory = _directory;
                    Config.CompletedEvidenceBackfillEndpoint = _endpoint;
                    Config.Modified.Fire();
                    Service.ChatGui.Print($"[BMR] Recording backfill complete: {result.Uploaded} uploaded, {result.Skipped} already verified. Names omitted.");
                }
                else
                    Service.Logger.Warning($"[backfill] {result.Failed} recordings unfinished; verified uploads will be skipped on retry");
            }
            else if (_task.IsFaulted)
                Service.Logger.Error($"[backfill] interrupted: {_task.Exception?.GetBaseException().Message}");
            _task = null;
            _cancel?.Dispose();
            _cancel = null;
            _retryAt = DateTime.UtcNow.AddMinutes(5);
        }

        if (_task != null || !_ready || _attempts >= 3 || DateTime.UtcNow < _retryAt || !logDir.Exists)
            return;
        if (Config.CompletedEvidenceBackfillVersion >= ReplayAnalysis.ReplayExport.FormatVersion
            && Config.CompletedEvidenceBackfillDirectory.Equals(logDir.FullName, StringComparison.OrdinalIgnoreCase)
            && Config.CompletedEvidenceBackfillEndpoint == ExportUploader.Endpoint)
            return;

        ++_attempts;
        _directory = logDir.FullName;
        _endpoint = ExportUploader.Endpoint;
        _status = null;
        _cancel = new();
        var token = _cancel.Token;
        var target = ReplayAnalysis.EncounterDump.TargetDirectory();
        _task = Task.Run(async () =>
        {
            var evidenceDirectory = Path.Combine(target, "CombatEvidence");
            var files = logDir.EnumerateFiles("*.log", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = false })
                .Where(f => ReplayBackfillRunner.IsSourceRecording(f.FullName, evidenceDirectory))
                .OrderByDescending(f => f.LastWriteTimeUtc).Select(f => f.FullName).ToArray();
            return await ReplayBackfillRunner.RunAsync(files, () => _ready, () => Enabled,
                path => ReplayAnalysis.ReplayExport.AlreadyCurrent(target, path),
                async (path, ct) =>
                {
                    _progress = 0;
                    var replay = ReplayParserLog.Parse(path, ref _progress, ct);
                    ct.ThrowIfCancellationRequested();
                    if (!Enabled)
                        throw new OperationCanceledException("Sharing disabled");
                    ReplayAnalysis.ReplayExport.Write(replay, throwOnFailure: true);
                    await ExportUploader.WaitForPendingAsync(ct).ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();
                    return Enabled && ReplayAnalysis.ReplayExport.AlreadyCurrent(target, path);
                },
                (done, total, path) => { _done = done; _total = total; _current = Path.GetFileName(path); },
                (path, error) => Service.Logger.Error($"[backfill] {Path.GetFileName(path)}: {error.Message}"), token,
                status: result => _status = result).ConfigureAwait(false);
        }, token);
        Service.ChatGui.Print("[BMR] Saved recordings are being uploaded automatically. Character names are omitted. Turn sharing off in the welcome screen or settings to stop.");
    }

    public void DrawProgress()
    {
        if (_task == null)
            return;
        ImGui.TextWrapped($"Automatic recording uploads: {Math.Min(_done + 1, _total)} of {_total}. {(_ready ? _current : "Paused until outside a duty")}");
        if (_status is { } status)
            ImGui.TextWrapped($"{status.Uploaded} uploaded, {status.Skipped} already verified, {status.Failed} need retry, {status.Total - status.Uploaded - status.Skipped - status.Failed} pending.");
        ImGui.ProgressBar(_progress, new Vector2(-1, 10));
        if (ImGui.Button("Turn off sharing and backfill"))
        {
            Config.ShareFightData = Config.ShareFullReplayEvidence = false;
            Config.ShareDecided = Config.FullReplaySharingDecided = true;
            Config.Modified.Fire();
            _cancel?.Cancel();
        }
    }

    public async Task StopAsync()
    {
        _stopping = true;
        _ready = false;
        await BulkExport.StopAsync(_task, _cancel).ConfigureAwait(false);
        _task = null;
        _cancel = null;
    }

    public void Dispose()
    {
        _stopping = true;
        _ready = false;
        _cancel?.Cancel();
        // StopAsync owns disposal after the background task has left the plugin.
    }
}
