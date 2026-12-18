using Dalamud.Bindings.ImGui;

namespace BossMod;

/// <summary>Whether the first-run walkthrough has been shown, and what was decided in it.</summary>
public sealed class SetupConfig : ConfigNode
{
    // Bumped when the walkthrough gains a step worth going back for. Existing installs are the ones most
    // likely to have something to say and would otherwise never be asked anything, since they have no first
    // run left to have.
    public const int CurrentVersion = 1;

    public int CompletedVersion = 0;

    [PropertyDisplay("Share anonymised fight data", tooltip: "Master sharing switch. Sends summaries, and complete combat evidence when the separate option below is enabled.")]
    public bool ShareFightData = true;

    [PropertyDisplay("Share complete anonymised combat recordings", tooltip: "Uploads the same verified combat evidence saved locally: all recorded positions and facing, debuffs, tethers, casts, actions, damage, healing and arena events. Character names and account IDs are replaced. This includes combat details even when the optional summary switches below are off.")]
    public bool ShareFullReplayEvidence = true;
    public bool FullReplaySharingDecided = false;
    public int FullSharingDefaultsVersion = 0;
    public int CompletedEvidenceBackfillVersion = 0;
    public string CompletedEvidenceBackfillDirectory = "";
    public string CompletedEvidenceBackfillEndpoint = "";

    public void ApplySharingDefaults()
    {
        if (SharingDefaults.Apply(ref ShareFightData, ref ShareFullReplayEvidence, ShareDecided,
            FullReplaySharingDecided, ref FullSharingDefaultsVersion))
            Modified.Fire();
    }


    [PropertyDisplay("Relay address", tooltip: "The relay that receives shared exports. Leave empty to use whatever address this build ships with, if any.")]
    public string ShareEndpoint = "";

    [PropertyDisplay("Also record damage, healing and deaths", tooltip: "Adds what each player dealt and took, per pull, to the exports written on this machine. It is what tells you whether a pull was worth learning positions from. Controls the local summary. Full combat recordings already contain these events; complete recording sharing is controlled separately.")]
    public bool CaptureContributions = false;

    [PropertyDisplay("Include those figures when sharing", tooltip: "Controls damage and healing in summary-only sharing. Complete recording sharing includes these events regardless of this summary setting.")]
    public bool ShareContributions = false;

    [PropertyDisplay("Also record what everybody pressed", tooltip: "Adds every ability each player used, per pull, and how much of the pull they spent on weaponskills. It is what turns a position into a cost: a spot that drops two casts is a worse spot than one that drops none. Off by default, and heavier than the rest, since a busy pull is a few thousand button presses.")]
    public bool CaptureRotations = false;

    [PropertyDisplay("Include the uptime summary when sharing", tooltip: "Off by default and separate again. Controls the legacy uptime summary. Complete combat recording sharing, when enabled separately above, includes recorded actions as part of the replay.")]
    public bool ShareRotations = false;

    /// <summary>
    /// Whether the question has ever actually been answered.
    ///
    /// Kept apart from the answer itself, because "no" and "never asked" are different states and only one of
    /// them is worth asking about again. Closing the window is the second, never the first.
    /// </summary>
    public bool ShareDecided = false;
}

/// <summary>
/// The walkthrough shown once, covering the settings worth having before a first pull and ending on the one
/// explanation of automatic sharing and its off switch.
///
/// It exists because a setting nobody navigates to is a setting nobody uses. The radar is the most useful
/// thing here and lives behind a config tree; roles are what make the position hints work at all and are
/// invisible until somebody goes looking. Both were being missed by people who would have wanted them.
///
/// The data question sits last on purpose. By then they have seen what the plugin does for them and read how
/// their identity is handled, which is the difference between a decision and a dismissal.
/// </summary>
public sealed class SetupWizard : UIWindow
{
    private readonly Action _openRoleSettings;
    private int _page;

    private static SetupConfig Config => Service.Config.Get<SetupConfig>();
    private static BossModuleConfig Radar => Service.Config.Get<BossModuleConfig>();

    public SetupWizard(Action openRoleSettings) : base("BossMod Rewired: first-time setup", false, new(540f, 420f))
    {
        _openRoleSettings = openRoleSettings;
        RespectCloseHotkey = false;
        IsOpen = Config.CompletedVersion < SetupConfig.CurrentVersion;
    }

    public override void OnClose()
    {
        // Closing keeps the displayed defaults or the user's current settings.
        var config = Config;
        config.CompletedVersion = SetupConfig.CurrentVersion;
        config.Modified.Fire();

        // Leaving the demo up after setup would be a radar nobody asked for following them around.
        if (Radar.ShowDemo)
        {
            Radar.ShowDemo = false;
            Radar.Modified.Fire();
        }
    }

    public override void Draw()
    {
        switch (_page)
        {
            case 0: Welcome(); break;
            case 1: RadarPage(); break;
            case 2: RolesPage(); break;
            case 3: IdentityPage(); break;
            default: SharingPage(); return; // draws its own buttons, since neither may be the default
        }

        ImGui.Separator();
        if (_page > 0 && ImGui.Button("Back"))
        {
            --_page;
        }

        if (_page > 0)
        {
            ImGui.SameLine();
        }

        if (ImGui.Button("Next"))
        {
            ++_page;
        }

        ImGui.SameLine();
        ImGui.TextDisabled($"step {_page + 1} of 5");
    }

    private static void Welcome()
    {
        ImGui.TextWrapped("This is a fork of BossMod Reborn that tries to answer a different question.");
        ImGui.Spacing();
        ImGui.TextWrapped("Reborn tells you a mechanic is coming. This also tries to tell you where you, in your role, should be standing for it, learned from recordings of fights you have actually been in.");
        ImGui.Spacing();
        ImGui.TextWrapped("Four short steps. Two are settings worth having before your next pull, one is a thing to do later, and the last explains automatic sharing and lets you turn it off.");
    }

    private static void RadarPage()
    {
        ImGui.TextWrapped("The radar is the part you will look at most. It is drawn as a window, so it can go wherever suits you.");
        ImGui.Spacing();

        var radar = Radar;
        var dirty = false;

        // The demo radar exists so this can be done outside an encounter, which is the only reason a setup
        // step for it is possible at all.
        var demo = radar.ShowDemo;
        if (ImGui.Checkbox("Show a practice radar now, so you can place and size it", ref demo))
        {
            radar.ShowDemo = demo;
            dirty = true;
        }

        ImGui.Spacing();
        ImGui.TextWrapped("Drag it where you want it and use the scale below. Turning this off again happens automatically when you finish setup.");
        ImGui.Spacing();

        var scale = radar.ArenaScale;
        if (ImGui.SliderFloat("Size", ref scale, 0.5f, 3f, "%.2f"))
        {
            radar.ArenaScale = scale;
            dirty = true;
        }

        var transparent = radar.TrishaMode;
        if (ImGui.Checkbox("No window background, just the arena", ref transparent))
        {
            radar.TrishaMode = transparent;
            dirty = true;
        }

        var rotate = radar.RotateArena;
        if (ImGui.Checkbox("Rotate with the camera", ref rotate))
        {
            radar.RotateArena = rotate;
            dirty = true;
        }

        var locked = radar.Lock;
        if (ImGui.Checkbox("Lock it in place once you are happy", ref locked))
        {
            radar.Lock = locked;
            dirty = true;
        }

        if (dirty)
        {
            radar.Modified.Fire();
        }
    }

    private void RolesPage()
    {
        ImGui.TextWrapped("Role assignments are what turn \"somebody stood here\" into \"the second healer stands here\".");
        ImGui.Spacing();
        ImGui.TextWrapped("They are worth doing, and they cannot be done now: assigning them needs a party to assign, so it has to happen once you are in a duty with one.");
        ImGui.Spacing();
        ImGui.TextWrapped("Next time you are in a full party, open the settings and set them once. Without them the plugin still works, but everything it learns is filed under you alone rather than under a role anybody can use.");
        ImGui.Spacing();

        if (ImGui.Button("Show me where that is"))
        {
            _openRoleSettings();
        }
    }

    private static void IdentityPage()
    {
        ImGui.TextWrapped("Recordings contain combat events: where actors moved and faced, casts, debuffs, tethers, damage, healing, and arena changes.");
        ImGui.Spacing();
        ImGui.TextWrapped("Exports also include a smaller summary for browsing. Complete combat evidence keeps the event stream, so we can investigate mechanics the summary did not know to look for.");
        ImGui.Spacing();
        ImGui.TextWrapped("Character names and account IDs are replaced. Replay aliases stay consistent within a recording; summary handles use your private local sharing key. Personal notes, raw network packets, inventory history, and system logs are excluded.");
        ImGui.Spacing();
        ImGui.TextWrapped("The next page lets you choose whether to share these combat recordings or keep them on your machine.");
    }

    private void SharingPage()
    {
        ImGui.TextWrapped("Complete recording sharing includes usage statistics by default.");
        ImGui.Spacing();
        ImGui.TextWrapped("What it is for: the plugin can only tell you where to stand for fights it has seen enough of. Pooling recordings is what makes that work for content you personally have not run twenty times, and for roles other than your own.");
        ImGui.Spacing();
        ImGui.TextWrapped("What is sent: the combat recording, including positions, facing, debuffs, tethers, casts, actions, damage, healing, and arena events. Names and account IDs are replaced. Chat, personal notes, and raw network packets are excluded. The same combat evidence is saved locally and uploaded without trimming.");
        ImGui.Spacing();
        DrawUsageOption();
        ImGui.TextWrapped("Saved recordings will be re-exported and uploaded automatically in the background after setup. You can turn sharing off here or in settings at any time.");

        // Said plainly rather than hidden, because a yes that quietly does nothing is worse than a no.
        if (ExportUploader.Endpoint.Length == 0)
        {
            ImGui.Spacing();
            ImGui.TextDisabled("This build has no relay set, so yes will not send anything until an address is filled in under Sharing.");
        }

        ImGui.Separator();

        // Keep the off switch as accessible as the default.
        var size = new Vector2(200f, 0f);
        if (ImGui.Button("Keep sharing on", size))
        {
            Decide(true);
        }

        ImGui.SameLine();
        if (ImGui.Button("Turn sharing off", size))
        {
            Decide(false);
        }

        ImGui.Spacing();
        if (ImGui.Button("Back"))
        {
            --_page;
        }

        ImGui.SameLine();
        ImGui.TextDisabled("step 5 of 5");
    }

    internal static void DrawUsageOption()
    {
        var stats = Service.Config.Get<InsightsConfig>();
        if (ImGui.Checkbox("Include usage statistics with complete replay sharing", ref stats.Enabled))
            stats.Modified.Fire();
        ImGui.TextWrapped("While sharing complete replays with Rewired, a separate report counts active installations, duty numbers, plugin version and enabled features. A random key changes monthly. No names or account IDs. Turn this off to share replays alone.");
    }

    private void Decide(bool share)
    {
        var config = Config;
        config.ShareFightData = share;
        config.ShareFullReplayEvidence = share;
        config.FullReplaySharingDecided = true;
        config.ShareDecided = true;
        config.Modified.Fire();
        IsOpen = false;
    }
}
