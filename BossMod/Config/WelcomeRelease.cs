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
        new("Your raid caller is here", "Sassy is on by default and contains explicit language. Open Voice packs to preview calls, adjust volume, mute reactions or turn voice off."),
        new("Stack, spread, dodge", "Listen for these calls in supported fights, plus spread clips and wipes. For personal M12S calls, set your party roles and enable the readability beta."),
        new("Bring your own voice", "Add WAV or MP3 files under VoicePacks, then refresh. A single take works. Add up to eight per call for variety."),
        new("Stow between GCDs", "Use /bmr stow on for automatic sheathing during idle PvE rotation gaps. Use /bmr stow off to disable it or /bmr stow to try it once. Sheathing may cost auto-attacks.")
    ];
}
