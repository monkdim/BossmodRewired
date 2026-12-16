using System.IO;
using System.IO.Compression;

namespace BossMod;

// A pack is a local folder of clips. Never load scripts, paths from a manifest, or remote URLs.
public sealed class VoicePack
{
    public readonly Dictionary<string, List<string>> Clips = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _last = [];
    public readonly string Folder;
    public int Skipped { get; private set; }
    private const long MaxFile = 4 * 1024 * 1024;
    private const int MaxTakes = 8;
    public static bool ValidName(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 64
        && name == name.Trim() && name.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_');

    public VoicePack(string root, string name, string? bundledRoot = null)
    {
        if (!ValidName(name)) throw new ArgumentException("Choose a pack folder under VoicePacks.");
        Folder = Path.Combine(root, name);
        var dir = Directory.CreateDirectory(Folder);
        if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Use a local pack folder.");
        foreach (var file in dir.EnumerateFiles().Take(1024))
        {
            if (file.Extension.ToLowerInvariant() is not (".wav" or ".mp3")) continue;
            var stem = Path.GetFileNameWithoutExtension(file.Name).Split('_');
            if (stem.Length > 2 || stem.Length == 2 && (stem[1].Length is < 1 or > 3 || !stem[1].All(char.IsAsciiDigit))
                || !VoiceCue.ById.TryGetValue(stem[0], out var cue) || !Usable(file))
            { Skipped++; continue; }
            if (!Clips.TryGetValue(cue.Id, out var list)) Clips[cue.Id] = list = [];
            if (list.Count < MaxTakes) list.Add(file.FullName);
            else Skipped++;
        }
        // A local Sassy recording replaces all bundled takes for its cue. Custom packs stay independent.
        if (bundledRoot != null && name == "Sassy" && Directory.Exists(Path.Combine(bundledRoot, name)))
            foreach (var (cue, files) in new VoicePack(bundledRoot, name).Clips)
                Clips.TryAdd(cue, files);
        foreach (var list in Clips.Values) list.Sort(StringComparer.OrdinalIgnoreCase);
    }

    public static bool Usable(FileInfo f) => f.Exists && !f.Attributes.HasFlag(FileAttributes.ReparsePoint) && f.Length is > 0 and <= MaxFile;
    public string Pick(string id)
    {
        var list = Clips[id];
        var i = Random.Shared.Next(list.Count);
        if (list.Count > 1 && list[i] == _last.GetValueOrDefault(id))
            i = (i + Random.Shared.Next(1, list.Count)) % list.Count;
        return _last[id] = list[i];
    }

    public string Export()
    {
        var name = Path.GetFileName(Folder);
        var path = Path.Combine(Path.GetDirectoryName(Folder)!, $"{name}-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
        foreach (var clip in Clips.Values.SelectMany(c => c))
        {
            if (!Usable(new FileInfo(clip))) throw new IOException("Clips changed. Refresh the pack.");
            zip.CreateEntryFromFile(clip, name + "/" + Path.GetFileName(clip), CompressionLevel.NoCompression);
        }
        return path;
    }
}
