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
        new("A little guide for your NAUR adventure", "FRU now defaults to NAUR mechanic assignments. Existing setups: open FRU encounter settings and choose Apply NAUR mechanic defaults. Confirm your party role; AI-only settings stay unchanged."),
        new("Follow your little green circle", "P1 fixed tethers and Fall of Faith gain clearer instructions. P2 adds E/W Light Rampant puddle steps, personal mirror baits, center-tower and Banish spots. Diamond Dust marks where to stand for knockback."),
        new("Ready for practice", "NAUR Relativity priorities, static Apocalypse spreads and Darklit role quadrants are aligned. Assignment and event-sequence checks pass; FRU replay validation is still pending your first captures. Type /bmr welcome to visit again.")
    ];
}
