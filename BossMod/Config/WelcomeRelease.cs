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
        new("Just your marker", "Your waymark and overhead symbol now show only your assignment in the arena and on the radar. Idyllic stacks stay at their assigned spots even if the carrier moves away."),
        new("More fight warnings", "Selected mechanics now have guidance in Alexander 6, 10, 11 and 12, Eden 2 through 4 on normal, and the Kraken in Sastasha (Hard)."),
        new("Sharing controls", "Complete automatic replay sharing with Rewired includes installation statistics by default. You can share recordings alone by turning off usage statistics.")
    ];
}
