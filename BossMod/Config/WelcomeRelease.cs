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
        new("Your recordings get another try", "The upload service now handles large recordings and simultaneous contributors through one shared coordinator. Unfinished automatic reuploads resume after this welcome closes, while you are outside a duty."),
        new("Names stay out", "Character names are omitted and account IDs are replaced. Shared combat evidence includes positions, facing, debuffs, tethers, actions, damage, healing and arena events. Personal notes and raw network packets stay out."),
        new("On by default, always your choice", "Full sharing is now the default for new installs and existing summary contributors. Previous explicit opt-outs stay off. Use the switch above or settings to turn sharing off at any time."),
        new("Keep every little bit of progress", "Each verified recording chunk is remembered. Interrupted transfers resume at the missing chunks and wait longer when the service is busy. Your original recordings stay on disk. Existing TEA, M12S and FRU guidance remains included.")
    ];
}
