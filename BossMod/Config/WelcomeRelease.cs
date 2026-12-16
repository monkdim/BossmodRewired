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
        new("Where’s my spot?", "In the M12S readability beta, Rep 1 estimates the wait for clones, previews the direction and highlights your confirmed spot. An edge arrow points to off-screen destinations with world projection on. Only a green line indicates a clear route."),
        new("Check your roles", "If any party role is missing or duplicated, Rep 1 warns you. Fill each of the eight slots once to restore personal guidance."),
        new("Idyllic Dream", "The beta calls your assigned stack side even while the carrier moves. It names your tether, checks more south waiting spots and marks covered destinations in red."),
        new("Sassy has all 47 calls", "The 35 new voice lines include Rep 1, Idyllic and more universal mechanics. Recorded callouts contain explicit language. Adjust or mute them under Voice packs.")
    ];
}
