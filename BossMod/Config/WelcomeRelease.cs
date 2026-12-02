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
        new("More little guides, ready to help", "39 previously WIP encounters now load with the normal defaults, including Heavensward and Stormblood alliance bosses, Smileton, Stigma Dreamscape, and normal Arkveld. Your individual encounter switches still apply; enabling every WIP module is not required."),
        new("A clearer answer for your mechanic", "New coverage includes alliance-raid stacks, spreads, tethers and attack sequences, Construct 7 math circles, and Smileton face lanes chosen from your debuff. King Behemoth, Phlegethon and Xande now load normally too."),
        new("Your recordings made these fixes possible", "Xande's stacks and levitation warning are active. WIP Five-headed Dragon gains thunder stacks, and WIP Cloud of Darkness now follows the full chasing-blast sequence with the correct first and follow-up sizes. Ten encounters still need more work before automatic activation."),
        new("Steadier movement hints", "Wall knockbacks no longer fail for small or transformed characters. Stop/move warnings now correctly compare your current and previous positions. All prior M12S, FRU, TEA, timer and upload improvements remain included."),
        new("Names stay out", "Character names are omitted and account IDs are replaced. Shared combat evidence includes positions, facing, debuffs, tethers, actions, damage, healing and arena events. Personal notes and raw network packets stay out."),
        new("Keep every little bit of progress", "Resumable recording uploads and all previous encounter and timer updates remain included. Use the sharing switch above or settings to turn sharing off at any time.")
    ];
}
