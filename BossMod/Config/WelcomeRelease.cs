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
        new("Your NAUR adventure continues", "P3–P5 gain personal green circles and next-step instructions: Apocalypse stacks, Darklit towers/cones/spreads, CT cleanses and final spreads, Paradise towers and Polarizing Strikes."),
        new("A little help with the tricky bits", "Clearer Relativity and water-swap instructions; wing-aware Paradise waiting spots; CT spread spots that respect the north crystal. P4 Akh Morn defaults to 4/4, with an explicit 7/1 option for parties using tank invulnerability."),
        new("Ready for practice", "Confirm your party roles and apply NAUR mechanic defaults in FRU settings. AI-only preferences stay unchanged. Assignment, geometry and event tests pass; recorded FRU and in-game validation are still pending. Type /bmr welcome to visit again.")
    ];
}
