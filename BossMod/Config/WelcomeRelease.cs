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
        new("Mic check", "Sassy has 142 takes across 47 alerts. New setups start at 107% volume. Your saved volume stays the same. Use Test alert in Voice packs to hear it. The pack contains explicit language."),
        new("Your usual spot", "Under Party roles assignment, turn on eight-player auto-assignment and choose your preferred slot. Returning groups can reuse saved layouts. A shared static plan takes priority."),
        new("More fights, more calls", "New cast warnings cover parts of Alexander, Deltascape V2.0, the Striking Tree (Hard) and the Copied Factory. Universal alerts also play alongside M12S personal instructions.")
    ];
}
