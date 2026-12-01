using System.Reflection;

namespace BossMod;

static class WelcomeRelease
{
    public static string Version => Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0.0";

    public static bool ShouldShow(string lastSeen, string current)
        => System.Version.TryParse(current, out var installed)
        && (!System.Version.TryParse(lastSeen, out var seen) || installed > seen);

    public readonly record struct Note(string Title, string Body);

    // Update these alongside each release. Older releases remain available through the release-history link.
    public static readonly Note[] Notes =
    [
        new("More memories from every pull", "Complete combat recordings now keep recorded positions and facing, debuffs, tethers, casts, actions, damage, healing and arena events. The same anonymised combat evidence is saved locally and uploaded when you enable complete recording sharing."),
        new("Big raids fit too", "Large recordings travel in checked pieces. Missing or corrupted pieces cannot count as a completed upload. Failed transfers keep their local evidence and can be retried with Export every recording."),
        new("Your sharing choice", "Existing summary-only choices stay in place. Enable Share complete recordings above or in settings to contribute full combat evidence. Names and account IDs are replaced; personal notes, raw packets and system logs are excluded."),
        new("Bring older pulls along", "Re-export your original recordings to add the combat events older summaries left out. Existing TEA, M12S and FRU guidance remains included.")
    ];
}
