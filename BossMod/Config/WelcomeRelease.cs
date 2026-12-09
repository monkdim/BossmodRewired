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
        new("Your own little guide, now in beta", "Optional M12S streamlined guidance puts your current responsibility first, with the next step underneath. Your verified spot stays green. Turn the beta off at any time to restore the existing presentation."),
        new("Let the arena breathe", "A new 0-100% in-world opacity setting makes arena overlays lighter without changing radar opacity or mechanic calculations."),
        new("Matching labels, even on your own", "Optional party markers match player labels to supported M12S destinations. Your spot says YOU; shared stack labels combine. Works when you are the only plugin user, with all eight party roles configured."),
        new("A private home for your static", "Optional static sync shares the leader's supported M12S, FRU and TEA mechanic settings and roles. Any number of plugin users can join; all eight party members can have assignments. Changes wait until between pulls and reconnects restore the shared plan."),
        new("Your choices stay yours", "Display preferences, opacity, beta guidance, automation and upload settings stay local. Leaving restores your original settings. All moving labels are plugin drawings: real game signs and waymarks never move, and non-plugin users see no changes."),
        new("All your progress stays", "Previous encounter, Superchain, Idyllic, timer and recording-upload improvements remain included. Recording sharing still omits character names; static sync uses private room-specific fingerprints instead of names or raw character IDs.")
    ];
}
