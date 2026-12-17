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
        new("New voice, same attitude", "Qwen 1.7B replaces the old voice packs with 564 AI-generated clips. Expect explicit language. Your volume and alert switches stay as you set them."),
        new("Twelve takes per call", "Each of the 47 calls shuffles through twelve lines before repeating. That includes universal warnings, personal M12S calls and reactions."),
        new("Mic check", "Use Test alert under Voice packs to check your volume. Expand a category and click Preview to hear different takes. Turn off Reactions to skip the roasts.")
    ];
}
