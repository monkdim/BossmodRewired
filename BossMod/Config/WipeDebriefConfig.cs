using Dalamud.Bindings.ImGui;

namespace BossMod;

[ConfigDisplay(Name = "Wipe debrief and local coaching", Order = 4)]
public sealed class WipeDebriefConfig : ConfigNode
{
    [PropertyDisplay("Show wipe debrief after each pull", tooltip: "Shows recorded deaths, recent damage/healing and supported mechanic failures. Closes when the next pull starts. Uncertain causes are labeled.")]
    public bool ShowAfterPull = true;
    [PropertyDisplay("Use character names in my local debriefs and coaching reports", tooltip: "Optional, local only. Named reports are saved separately on this computer. Shared uploads and static sync remain anonymous. Previously anonymized recordings cannot recover names.")]
    public bool LocalNames;
    public override void DrawCustom(UITree tree, WorldState ws)
    {
        ImGui.TextWrapped("Names stay on this computer. Shared recording reports use party slots and jobs. A missing heal alone is not evidence of healer fault.");
        if (ImGui.Button("Open last wipe debrief")) WipeDebriefWindow.Instance?.OpenLast();
    }
}
