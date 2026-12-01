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
        new("Your old pulls can help too", "Saved recordings now re-export and upload automatically after this welcome and setup close. The backlog runs outside duties, one recording at a time, and skips verified uploads. No Export every recording step needed."),
        new("Names stay out", "Character names are omitted and account IDs are replaced. Shared combat evidence includes positions, facing, debuffs, tethers, actions, damage, healing and arena events. Personal notes and raw network packets stay out."),
        new("On by default, always your choice", "Full sharing is now the default for new installs and existing summary contributors. Previous explicit opt-outs stay off. Use the switch above or settings to turn sharing off at any time."),
        new("Pick up where you left off", "Interrupted uploads resume without repeating recordings already verified. Failures retry in the background, and unfinished work is checked again next launch. Existing TEA, M12S and FRU guidance remains included.")
    ];
}
