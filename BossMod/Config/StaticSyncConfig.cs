using Dalamud.Bindings.ImGui;

namespace BossMod;

[ConfigDisplay(Name = "Party markers and static sync (beta)", Order = 3)]
public sealed class StaticSyncConfig : ConfigNode
{
    [PropertyDisplay("Join my static's shared mechanic settings and roles", tooltip: "Optional. Works with any number of plugin users. Leaving restores your own settings. No real game signs or waymarks are moved.")]
    public bool Enabled;

    [PropertyDisplay("Show my personal waymark and overhead symbol", tooltip: "Works when you are the only plugin user, without joining a static. Uses your configured roles and strategy, or the shared plan when static sync is enabled. Only your assignment appears on the radar and in the arena. Currently supports verified M12S destinations. Never moves real signs or waymarks.")]
    public bool GroupView;

    // Credentials are never included in a shared mechanic plan, logs or recordings.
    public string Room = "";
    public string MemberKey = "";
    public string OwnerKey = "";

    public override void DrawCustom(UITree tree, WorldState ws)
        => StaticSyncService.Instance?.DrawSettings();
}
