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
        new("Match your sign to your spot", "In Party markers and static sync (beta), turn on arena waymarks and overhead symbols. Assign all eight roles and enable world projection and billboards when prompted. You can be the only plugin user."),
        new("Find your way in M12S", "For supported assignments, match the symbol over your head to the raised symbol and floor rings in the arena. Your spot says YOU. Only plugin users who opt in see these drawings. Game signs and waymarks stay put."),
        new("Replication holds your spot", "Rep 1 can adjust the opening formation to dodge cones while keeping role and pair assignments. Rep 2 keeps known destinations visible when another player is out of position. A blocked spot turns red. Wait for a safe route."),
        new("Superchain tank calls", "Watch for Provoke and Shirk cues and a reminder to avoid a second candy after your first hit."),
        new("What happened that pull?", "Wipe debrief opens after combat in duties. Review deaths, recent hits, healing and supported mechanic findings. In Wipe debrief and local coaching, you can reopen the last report or turn the popup off."),
        new("Names stay local", "Character names are off by default. Turn them on for local coaching reports if you like. Shared reports still use party slots and jobs.")
    ];
}
