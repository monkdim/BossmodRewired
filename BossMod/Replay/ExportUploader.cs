using System.Security.Cryptography;
using System.Text.Json;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Threading;

namespace BossMod;

/// <summary>
/// Serializes uploads to the configured relay. Full combat sharing defaults on, can be disabled at any
/// time, and never sends character names. Local files remain available when a transfer fails.
/// </summary>
public static class ExportUploader
{
    // Kept for the plugin's lifetime rather than per send. Creating one per upload is the classic way to
    // exhaust sockets, and a raid night is a lot of uploads.
    // Generous, because the thing most worth sending is the thing that takes longest. A full alliance raid
    // with everybody's weaponskills in it is fifteen megabytes, and the relay files it as half a dozen small
    // requests once it arrives, none of which has finished when the thirty seconds this used to allow are up.
    // Nothing is waiting on the result, so a long ceiling costs nothing and a short one loses the recording.
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(3) };

    // Sends run one after another rather than all at once. A duty finishing produces a single export and would
    // not care either way, but exporting a folder of recordings produces a hundred within a few seconds, and a
    // hundred at once is both a burst nobody asked the relay to absorb and a pile of writes racing each other
    // for the same branch. A queue costs nothing here: nothing is waiting on the result.
    private static readonly object _gate = new();
    private static Task _chain = Task.CompletedTask;
    private static readonly CancellationTokenSource Shutdown = new();

    public static Task WaitForPendingAsync(CancellationToken token)
    {
        lock (_gate)
            return _chain.WaitAsync(token);
    }

    public static async Task StopAsync()
    {
        Shutdown.Cancel();
        Task pending;
        lock (_gate)
            pending = _chain;
        try { await pending.ConfigureAwait(false); }
        catch (OperationCanceledException) { }
    }

    /// <summary>
    /// The relay a build ships pointed at, used when nobody has set one by hand.
    ///
    /// Safe to have here, and safe to hand out. It is a write-only front door: it accepts exports, holds no
    /// credential of its own, and cannot be read back through. The token that lets it file anything lives in
    /// the relay's own secrets, which is the entire reason the relay exists.
    ///
    /// Empty means a build sends nowhere no matter what anybody answers during setup, which is the correct
    /// state for a fork that has not deployed a relay of its own. Anybody forking this should replace it or
    /// clear it rather than quietly posting somebody else's fights at somebody else's storage.
    /// </summary>
    public const string DefaultEndpoint = "https://bossmod-rewired-relay.dimaggio-colby.workers.dev";

    private static SetupConfig Config => Service.Config.Get<SetupConfig>();

    /// <summary>Where this install would actually post, whether that was chosen or shipped.</summary>
    public static string Endpoint
    {
        get
        {
            var chosen = Config.ShareEndpoint.Trim();
            return chosen.Length > 0 ? chosen : DefaultEndpoint;
        }
    }

    /// <summary>Whether anything would be sent at all, so the caller can skip the work of preparing it.</summary>
    public static bool Wanted => !Shutdown.IsCancellationRequested && Config.ShareFightData && Endpoint.Length > 0;

    /// <summary>
    /// Sends one export, on a thread that is not the game's.
    ///
    /// Takes the body rather than a path, because what is sent is not always what was written: a recording
    /// that captured damage keeps it on disk and sends a copy without it, unless that was asked for too.
    ///
    /// Fire and forget on purpose. The caller has already written the file, which is the part that matters;
    /// whether it also reached a server is not something worth making anybody wait for. It joins a queue
    /// rather than starting immediately, so exporting a folder of recordings arrives as a hundred sends in a
    /// row instead of a hundred at once.
    /// </summary>
    public static void Send(string name, string json)
    {
        if (!Wanted)
        {
            return;
        }

        var endpoint = Submit(Endpoint);
        lock (_gate)
        {
            _chain = _chain.ContinueWith(_ => SendOne(name, json, endpoint), TaskScheduler.Default).Unwrap();
        }
    }

    public static bool EvidenceWasUploaded(string manifestPath, string hash)
    {
        try
        {
            using var receipt = JsonDocument.Parse(File.ReadAllBytes(manifestPath + ".uploaded"));
            return receipt.RootElement.GetProperty("sha256").GetString() == hash
                && receipt.RootElement.GetProperty("endpoint").GetString() == Submit(Endpoint)
                && receipt.RootElement.GetProperty("manifestSha256").GetString() == Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(manifestPath)));
        }
        catch { return false; }
    }

    public static void SendEvidence(ReplayEvidence.Artifact evidence, string summaryName, string summary)
    {
        if (!Wanted || !Config.ShareFullReplayEvidence)
            return;
        var endpoint = Submit(Endpoint);
        lock (_gate)
        {
            _chain = _chain.ContinueWith(async _ =>
            {
                try
                {
                    string? manifestSha256 = null;
                    foreach (var path in evidence.UploadPaths)
                    {
                        if (!Wanted || !Config.ShareFullReplayEvidence)
                            return;
                        var bytes = await File.ReadAllBytesAsync(path);
                        var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
                        if (path == evidence.ManifestPath)
                            manifestSha256 = sha;
                        for (var attempt = 0; ; ++attempt)
                        {
                            try
                            {
                                if (!Wanted || !Config.ShareFullReplayEvidence)
                                    return;
                                using var body = new ByteArrayContent(bytes);
                                body.Headers.ContentType = new("application/json");
                                using var response = await _http.PostAsync(endpoint, body, Shutdown.Token);
                                response.EnsureSuccessStatusCode();
                                using var receipt = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                                if (receipt.RootElement.GetProperty("sha256").GetString() != sha)
                                    throw new InvalidDataException("Evidence receipt checksum mismatch");
                                break;
                            }
                            catch when (attempt < 2 && Wanted && Config.ShareFullReplayEvidence)
                            {
                                await Task.Delay(TimeSpan.FromSeconds(2 * (attempt + 1)), Shutdown.Token);
                            }
                        }
                    }
                    // The summary points at a complete, acknowledged manifest, never a partially uploaded replay.
                    if (!Wanted || !Config.ShareFullReplayEvidence)
                        return;
                    if (!await SendOne(summaryName, summary, endpoint))
                        throw new IOException("Combat evidence arrived but its summary failed; retry required");
                    await File.WriteAllTextAsync(evidence.ManifestPath + ".uploaded", JsonSerializer.Serialize(new { sha256 = evidence.Sha256, endpoint, manifestSha256 }));
                    Service.Logger.Information($"[upload] complete combat evidence verified: {evidence.Sha256} ({evidence.Bytes} bytes, {evidence.Operations} events)");
                }
                catch (Exception e)
                {
                    Service.Logger.Error($"[upload] combat evidence incomplete; retained locally for re-export: {evidence.Sha256}: {e.Message}");
                }
            }, TaskScheduler.Default).Unwrap();
        }
    }

    private static async Task<bool> SendOne(string path, string json, string endpoint)
    {
        try
        {
            if (!Wanted)
                return false;
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var res = await _http.PostAsync(endpoint, content, Shutdown.Token);
            var reply = await res.Content.ReadAsStringAsync();

            if (res.IsSuccessStatusCode)
            {
                Service.Logger.Information($"[upload] sent {Path.GetFileName(path)} ({json.Length} bytes): {reply}");
                return true;
            }
            else
            {
                // The size goes in the line because it is the thing most likely to be at fault. A relay has
                // limits, and the export that trips them is the twenty-four player fight nobody else has
                // recorded, which is exactly the one worth having.
                Service.Logger.Error($"[upload] {Path.GetFileName(path)} ({json.Length} bytes) refused with {(int)res.StatusCode}: {reply}");
            }
        }
        catch (Exception e)
        {
            // Never surfaced in game. The file is still on disk, so nothing has been lost that cannot be
            // sent again, and a raid is the worst possible moment to be told about a network error.
            Service.Logger.Error($"[upload] could not send {Path.GetFileName(path)} ({json.Length} bytes): {e.Message}");
        }
        return false;
    }

    /// <summary>
    /// The address to post to.
    ///
    /// A relay accepts submissions on one path, and somebody pasting its address is more likely to paste the
    /// root than to remember that. Adding the path when it is missing costs nothing; adding it twice would
    /// produce a silent stream of rejections, so an address that already carries it is left alone.
    /// </summary>
    private static string Submit(string endpoint)
    {
        var trimmed = endpoint.TrimEnd('/');
        return trimmed.EndsWith("/submit", StringComparison.OrdinalIgnoreCase) ? trimmed : $"{trimmed}/submit";
    }
}
