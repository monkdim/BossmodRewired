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
        new("A little green guide through Superchain", "M12S now marks your moving pop object, both black-hole dodge pockets, and your final near/far position. Instructions follow your alpha/beta swap, with tank north and other beta players south."),
        new("Every orb keeps its own timing", "Fixed a nearby untouched orb being delayed incorrectly and a late orb losing its warning before it attacked. Uncertain contacts or failed patterns with no validated destination do not get a misleading green safe spot."),
        new("Three more little guides are ready", "Pharos Sirius (Hard)'s final encounter, Thanatos and Cloud of Darkness now load with normal defaults. Individual encounter switches still apply; you do not need to enable all WIP modules."),
        new("Through both Pharos bosses", "The final encounter now starts at Progenitrix and continues through Progenitor, with cleave and Sap warnings, bomb priorities, Remedy Bomb tether lines, and raidwide warnings."),
        new("Clearer Crystal Tower mechanics", "Thanatos gains the missing casted cleave and loses a false danger circle on magic pots. Cloud of Darkness gains tower soak markers and cloud-add instructions alongside the chasing-blast guidance."),
        new("Angra is making progress", "Angra's WIP module gains personal green Doom-pad markers, a Roulette stop warning, frontal-cleave guidance and add raidwide warnings. It remains WIP: all four Roulette danger quadrants still need verification."),
        new("All your earlier progress stays", "The 39 encounters enabled in the previous update remain available, along with all M12S, FRU, TEA, timer and upload improvements. Seven reviewed encounters remain WIP."),
        new("Names stay out", "Character names are omitted and account IDs are replaced. Shared combat evidence includes positions, facing, debuffs, tethers, actions, damage, healing and arena events. Personal notes and raw network packets stay out."),
        new("Keep every little bit of progress", "Resumable recording uploads and all previous encounter and timer updates remain included. Use the sharing switch above or settings to turn sharing off at any time.")
    ];
}
