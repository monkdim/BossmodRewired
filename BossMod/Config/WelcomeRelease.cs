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
        new("Tiny dolls, clearer jobs", "TEA P1 fixes doll assignments and adds HP, stop-attacking, and NAUR feeding instructions. Melee feed after Exhaust 1; ranged wait for Exhaust 2. Doll HP must be below 25%, with pending damage confirmed first."),
        new("Little green circles for Living Liquid", "NAUR guidance is on by default for the first boss Protean pair: tanks and melee in first, healers and ranged in second. Personal destinations rotate with the tornado layout and hide when known hazards or teammates obstruct them. Lines point to destinations, not safe walking routes."),
        new("Watch those splashes!", "New warnings identify overlapping doll Exhausts, double tornado cones, and Drainage tethers on the wrong player. Drainage circles follow their actual holder; separate tanks no longer get a false overlap warning."),
        new("Ready for another pull", "Checked against 37 saved TEA pulls plus assignment, geometry, and event regressions. Later combined Proteans retain live warnings without first-set personal spots. In-game visual validation is pending. Your M12S Clone Relative/Banana Codex defaults and FRU NAUR updates remain included.")
    ];
}
