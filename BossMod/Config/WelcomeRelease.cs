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
        new("A little green trail for Replication 2", "Banana Codex now shows a route around replay hazards and the boss to your next stack. STACK HERE and HOLD keep your destination clear until the stack resolves. If no safe route is available, the guide asks you to wait or adjust."),
        new("Your job, front and center", "Replication 2 personal focus is on by default. Your route, destination, facing and nearby dangers stay visible while unrelated shapes and tethers are quieter. Turn personal focus off in M12S Phase 2 settings for the full overview."),
        new("Replay positions and timing corrected", "Replay jumps and defamations now use their recorded impact positions. Resolving stacks and failure packets no longer remove unrelated hazards or skip the next stack."),
        new("Names stay out", "Character names are omitted and account IDs are replaced. Shared combat evidence includes positions, facing, debuffs, tethers, actions, damage, healing and arena events. Personal notes and raw network packets stay out."),
        new("Keep every little bit of progress", "Resumable recording uploads and all previous encounter and timer updates remain included. Use the sharing switch above or settings to turn sharing off at any time.")
    ];
}
