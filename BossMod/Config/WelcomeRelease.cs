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
        new("Crystal Tower lights up", "Bone Dragon, Scylla, Glasya Labolas, Angra Mainyu, Five-headed Dragon and Cerberus now run by default. Angra shows which half to avoid based on your brand."),
        new("More help on your roulettes", "New encounters cover ARR dungeons and trials, Syrcus Tower, the World of Darkness and Rabanastre. Three unfinished Labyrinth packs stay off by default."),
        new("All eight Pandaemonium normals", "Look for flail directions, Fireplume starting positions, Pinax stack or spread calls and Bough of Attis side reminders."),
        new("Rathalos EX joins the hunt", "Watch for charges, fire puddles and stacks. Get behind Garula for the blast and attack the tail when Rathalos goes down."),
        new("M12S Doom reminders", "Idyllic Dream now tracks who has Doom and clears the reminder when the debuff disappears."),
        new("Two optional Ultimate settings", "FRU can use Reborn priorities for Diamond Dust and Crystallize Time. In DSR, set all eight roles and enable P6 Wroth Flames personal assignments for your spread or pair spot. Both options keep your existing defaults unless you turn them on.")
    ];
}
