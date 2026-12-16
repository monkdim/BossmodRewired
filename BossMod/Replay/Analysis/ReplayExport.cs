using System.IO;

namespace BossMod.ReplayAnalysis;

/// <summary>
/// Turns a parsed replay into the text export, whether or not it contains encounters, and writes it out.
///
/// Both the prompt that appears after a duty and the analysis window need to do exactly this. They used to do
/// it separately, and the analysis window only offered the encounter half, so a recording with no module had
/// no export button anywhere despite the fallback existing.
/// </summary>
static class ReplayExport
{
    /// <summary>
    /// Bumped when an export made by an older build is worth redoing rather than keeping.
    ///
    /// Version 2 is the first that never writes a character name: before it, handles were the player's actual
    /// name, so every export made by an earlier build is fine to keep and unsafe to hand anybody. It is also
    /// the first to measure each fight against its own arena and to record which duty it came from.
    ///
    /// Version 3 puts the right pull number on each sample. Version 2 stamped every sample in a pooled export
    /// with the last pull, so a six-pull night claimed all eight thousand of its samples came from pull six.
    /// The number is the only thing that changed, and it changed on every row, which is exactly the case this
    /// version exists to catch: without the bump a re-export would look current and be skipped.
    /// </summary>
    public const int FormatVersion = 10;

    private static string Stamp => $"Export format {FormatVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)}.";

    public static string FileName(string logPath) => $"{Path.GetFileNameWithoutExtension(logPath)}.txt";
    public static string DataFileName(string logPath) => $"{Path.GetFileNameWithoutExtension(logPath)}.json";

    /// <summary>Everything worth reading about one recording, and a one-line description of what that was.</summary>
    public static (string Text, string Summary) Build(Replay replay) => Build(replay, null, null);

    public static (string Text, string Summary) Build(Replay replay, PositionExport? export) => Build(replay, export, null);

    /// <summary>
    /// The same, collecting the positions as data on the way past when asked.
    ///
    /// A recording with several bosses in it produces one data file rather than one per boss, since the samples
    /// carry the ability they belong to and a reader can split them far more easily than it could stitch
    /// several files back together.
    /// </summary>
    public static (string Text, string Summary) Build(Replay replay, PositionExport? export, LearnedPositions? learned)
        => Build(replay, export, learned, WipeDebrief.Analyze(replay));

    private static (string Text, string Summary) Build(Replay replay, PositionExport? export, LearnedPositions? learned, List<WipeDebrief.Pull> debrief)
    {
        var sb = new StringBuilder();

        // First line, so deciding whether a file needs redoing costs one read of a few bytes rather than a
        // parse of the recording behind it.
        sb.AppendLine(Stamp);
        sb.AppendLine(WipeDebrief.Text(debrief));
        sb.AppendLine();

        if (replay.Encounters.Count == 0)
        {
            // Encounters only exist where a module activated, so content nobody has covered yet produces none.
            // That is the content most worth capturing, so it gets dumped wholesale rather than skipped.
            sb.Append(RecordingDump.Build(replay, export, learned));
            return (sb.ToString(), "no boss module for this duty, exported the whole recording");
        }

        var replays = new List<Replay> { replay };
        var oids = new HashSet<uint>();
        foreach (var enc in replay.Encounters)
        {
            if (oids.Add(enc.OID))
            {
                sb.Append(new EncounterDump(replays, enc.OID).BuildAll(export, learned));
                sb.AppendLine();
            }
        }

        return (sb.ToString(), $"{oids.Count} encounter(s)");
    }

    /// <summary>
    /// Whether an export for this recording already exists and was made by this build.
    ///
    /// The bulk pass used to ask only whether a file was there, which is the wrong question after an upgrade:
    /// the exports most worth redoing are exactly the ones that already exist. Anything older, or with no
    /// stamp at all, is treated as needing another pass.
    /// </summary>
    public static bool AlreadyCurrent(string dir, string logPath)
    {
        try
        {
            var target = Path.Combine(dir, FileName(logPath));
            if (!File.Exists(target))
            {
                return false;
            }

            using var reader = new StreamReader(target);
            if (reader.ReadLine()?.StartsWith(Stamp, StringComparison.Ordinal) != true)
                return false;
            using var data = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir, DataFileName(logPath))));
            var hash = data.RootElement.GetProperty("evidence").GetProperty("sha256").GetString();
            if (hash == null || hash.Length != 64 || !hash.All(Uri.IsHexDigit))
                return false;
            var manifest = Path.Combine(dir, "CombatEvidence", hash, "manifest.json");
            return File.Exists(manifest) && File.Exists(Path.Combine(dir, "CombatEvidence", hash, "combat.log"))
                && (!ExportUploader.Wanted || !Service.Config.Get<SetupConfig>().ShareFullReplayEvidence
                    || ExportUploader.EvidenceWasUploaded(manifest, hash));
        }
        catch (Exception)
        {
            // Unreadable is not current. Redoing one file needlessly costs a parse; skipping one wrongly
            // leaves a stale export in place indefinitely.
            return false;
        }
    }

    /// <summary>Writes the export next to the others and returns a line describing where it went.</summary>
    private static readonly object WriteGate = new();
    public static string Write(Replay replay, bool throwOnFailure = false)
    {
        lock (WriteGate)
            return WriteCore(replay, throwOnFailure);
    }

    private static string WriteCore(Replay replay, bool throwOnFailure)
    {
        var export = new PositionExport();
        var learned = new LearnedPositions();
        var debrief = WipeDebrief.Analyze(replay);
        var (text, summary) = Build(replay, export, learned, debrief);
        var dir = EncounterDump.TargetDirectory();
        Directory.CreateDirectory(dir);
        var target = Path.Combine(dir, FileName(replay.Path));
        File.WriteAllText(target, text);
        if (Service.Config.Get<WipeDebriefConfig>().LocalNames)
            File.WriteAllText(Path.Combine(dir, Path.GetFileNameWithoutExtension(replay.Path) + ".local-coaching.txt"), WipeDebrief.Text(debrief, true));

        // The data file is written alongside rather than instead. The text is what a person reads; this is what
        // anything else reads, and a failure to write it must not cost the export that was already produced.
        try
        {
            var setup = Service.Config.Get<SetupConfig>();
            // The artifact is built once. Uploads read these exact files; they never rebuild a reduced copy.
            var evidence = ReplayEvidence.Write(replay, Path.Combine(dir, "CombatEvidence"), export.Boss, export.Zone,
                Service.Config.Get<PartyRolesConfig>().Assignments);


            // The copy kept here carries whatever was captured. The copy that leaves is built separately when
            // the two switches disagree, so what is shared never contains something that was meant to be
            // removed on the way out.
            var mine = export.Build(setup.CaptureContributions, setup.CaptureRotations, true);
            var reference = System.Text.Json.JsonSerializer.Serialize(new { schema = ReplayEvidence.Schema, sha256 = evidence.Sha256, bytes = evidence.Bytes, path = evidence.RepositoryPath });
            mine = mine.Insert(mine.LastIndexOf('}'), ",\n  \"debrief\": " + WipeDebrief.Json(debrief) + "\n");
            mine = mine.Insert(mine.LastIndexOf('}'), ",\n  \"evidence\": " + reference + "\n");
            File.WriteAllText(Path.Combine(dir, DataFileName(replay.Path)), mine);
            LearnedPositions.Merge(Path.Combine(dir, LearnedPositions.FileName), learned);

            // Full evidence remains useful even when the summary does not recognize any mechanics.
            // Summary-only sharing continues to skip empty summaries.
            if (export.HasContent || setup.ShareFullReplayEvidence)
            {
                // Rebuilt whenever anything captured is not also shared. The button list is excluded from the
                // shared copy unconditionally, so a recording that captured it always needs the second build.
                var trim = (setup.CaptureContributions && !setup.ShareContributions)
                        || (setup.CaptureRotations && !setup.ShareRotations)
                        || setup.CaptureRotations;
                var shared = trim
                    ? export.Build(setup.CaptureContributions && setup.ShareContributions,
                                   setup.CaptureRotations && setup.ShareRotations, false)
                    : mine;
                if (trim) shared = shared.Insert(shared.LastIndexOf('}'), ",\n  \"debrief\": " + WipeDebrief.Json(debrief) + "\n");
                if (setup.ShareFullReplayEvidence)
                    ExportUploader.SendEvidence(evidence, DataFileName(replay.Path), mine);
                else
                    ExportUploader.Send(DataFileName(replay.Path), shared);
            }

            // So the next pull uses what this export just learned, without restarting the game.
            MechanicTimersWindow.ForgetLearned();
        }
        catch (Exception e)
        {
            Service.Logger.Error($"[ReplayExport] combat evidence export failed: {e}");
            if (throwOnFailure)
                throw;
            return $"Text exported, but combat evidence failed: {e.Message}";
        }

        return $"Exported {summary} to {target}";
    }
}
