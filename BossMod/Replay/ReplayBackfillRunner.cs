using System.IO;
using System.Threading;

namespace BossMod;

// The upload callback must await its receipts. A successful export alone is not a completed backfill.
public static class ReplayBackfillRunner
{
    public sealed record Result(int Total, int Uploaded, int Skipped, int Failed)
    {
        public bool Complete => Failed == 0 && Uploaded + Skipped == Total;
    }

    public static bool IsSourceRecording(string path, string evidenceDirectory)
        => Path.GetExtension(path).Equals(".log", StringComparison.OrdinalIgnoreCase)
        && !Path.GetFullPath(path).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(evidenceDirectory)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    public static async Task<Result> RunAsync(IReadOnlyList<string> files, Func<bool> ready, Func<bool> enabled,
        Func<string, bool> acknowledged, Func<string, CancellationToken, Task<bool>> upload,
        Action<int, int, string> progress, Action<string, Exception> failure, CancellationToken token,
        Func<CancellationToken, Task>? pause = null, Action<Result>? status = null)
    {
        pause ??= ct => Task.Delay(1000, ct);
        var uploaded = 0;
        var skipped = 0;
        var failed = 0;
        for (var i = 0; i < files.Count; ++i)
        {
            while (!ready())
            {
                token.ThrowIfCancellationRequested();
                if (!enabled())
                    throw new OperationCanceledException("Sharing disabled");
                await pause(token).ConfigureAwait(false);
            }
            token.ThrowIfCancellationRequested();
            if (!enabled())
                throw new OperationCanceledException("Sharing disabled");
            var file = files[i];
            progress(i, files.Count, file);
            try
            {
                if (acknowledged(file))
                    ++skipped;
                else if (await upload(file, token).ConfigureAwait(false))
                    ++uploaded;
                else
                    ++failed;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception e)
            {
                ++failed;
                failure(file, e);
            }
            // Opting out during the final request must not mark the backlog completed.
            token.ThrowIfCancellationRequested();
            if (!enabled())
                throw new OperationCanceledException("Sharing disabled");
            status?.Invoke(new(files.Count, uploaded, skipped, failed));
        }
        return new(files.Count, uploaded, skipped, failed);
    }
}
