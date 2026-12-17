using System.IO;
using System.IO.Compression;

namespace BossMod;

// A pack is a local folder of clips. Never load scripts, paths from a manifest, or remote URLs.
public sealed class VoicePack
{
    public readonly Dictionary<string, List<string>> Clips = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _last = [];
    private readonly Dictionary<string, Queue<string>> _remaining = [];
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
        {
            foreach (var (cue, files) in new VoicePack(bundledRoot, name).Clips)
            {
                // An in-place update can leave the retired 1.40.0.0 take on disk.
                // Reserve this filename in the bundled pack only. Local overrides still work.
                if (cue == "dodge")
                    files.RemoveAll(path => Path.GetFileName(path).Equals("dodge_6.wav", StringComparison.OrdinalIgnoreCase));
                if (files.Count != 0) Clips.TryAdd(cue, files);
            }
        }
        // Explicit opt-in to extending Sassy. Keep existing local replacements
        // and never overwrite a numbered take, even if its format differs.
        if (name == "Sassy" && Directory.Exists(Path.Combine(Folder, "Extras")))
        {
            var extras = new VoicePack(Folder, "Extras");
            Skipped += extras.Skipped;
            foreach (var (cue, takes) in extras.Clips)
            {
                if (!Clips.TryGetValue(cue, out var clips)) Clips[cue] = clips = [];
                foreach (var take in takes)
                {
                    if (clips.Count >= MaxTakes || clips.Any(path => string.Equals(Path.GetFileNameWithoutExtension(path),
                        Path.GetFileNameWithoutExtension(take), StringComparison.OrdinalIgnoreCase))) Skipped++;
                    else clips.Add(take);
                }
            }
        }
        foreach (var list in Clips.Values) list.Sort(StringComparer.OrdinalIgnoreCase);
    }

    public static bool Usable(FileInfo f) => f.Exists && !f.Attributes.HasFlag(FileAttributes.ReparsePoint) && f.Length is > 0 and <= MaxFile;
    // Repeat a stable reference without consuming a live shuffle slot.
    public string? TestClip() => Clips.GetValueOrDefault("stack")?.FirstOrDefault()
        ?? VoiceCue.All.Select(c => Clips.GetValueOrDefault(c.Id)?.FirstOrDefault()).FirstOrDefault(p => p != null);

    public string Pick(string id)
    {
        if (!_remaining.TryGetValue(id, out var bag) || bag.Count == 0)
        {
            var order = Clips[id].ToArray();
            Random.Shared.Shuffle(order);
            if (order.Length > 1 && order[0] == _last.GetValueOrDefault(id))
            {
                var other = Random.Shared.Next(1, order.Length);
                (order[0], order[other]) = (order[other], order[0]);
            }
            _remaining[id] = bag = new Queue<string>(order);
        }
        return _last[id] = bag.Dequeue();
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
