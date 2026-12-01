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
        new("Your strategies, ready to go", "M12S now defaults to Clone Relative for Rep 1 and Banana Codex for Rep 2. Existing configurations still on the former default pair upgrade automatically; later manual choices are remembered."),
        new("A clearer path through Replication", "M12S Clone Relative spots now check clone cones and the full bait formation. Fire and dark instructions stay assigned through resolution, with warnings when the party's live bait order is wrong."),
        new("Little circles, clearer cones", "Banana Codex gains separated stack spots and early facing guidance: red is your current direction, green points toward the boss when the party is clear. Cone holders stand inside the boss ring. Replay movement lines are withheld when a known hazard blocks the path."),
        new("Ready for your next pull", "Checked against saved M12S formations and event sequences, with assignment and geometry regressions. Use Clone Relative for Rep 1 and Banana Codex for Rep 2. In-game visual validation is still pending. Your FRU NAUR updates are included too.")
    ];
}
