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
        new("One line per player", "The wipe debrief now lists each player's deaths in order, separated by commas. Times count from the start of the pull. Last hit means the recording could not confirm the killing blow."),
        new("Copy just what you need", "Use Copy wipe summary for your group chat. Open Death details or use Copy full details for the damage, healing and status history."),
        new("Who missed the stack?", "M12S calls out a missed Fourth Wall stack when the assignment is clear. It also flags repeat candy hits and missed Heavy Slam towers."),
        new("Check names before sharing", "If you enable character names, both copy buttons include them. Turn names off for party slots and jobs. Automatic uploads still omit character names.")
    ];
}
