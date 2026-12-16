using Dalamud.Bindings.ImGui;
using System.IO;

namespace BossMod;

public sealed class WipeDebriefWindow : UIWindow
{
    public static WipeDebriefWindow? Instance { get; private set; }
    private readonly WorldState _ws;
    private readonly WipeDebrief _analyzer;
    private readonly EventSubscription _finished;
    private readonly WipeDebriefConfig _config = Service.Config.Get<WipeDebriefConfig>();
    private WipeDebrief.Pull? _last;
    private Task? _save;
    private string _saveStatus = "";
    private string? _summary;
    private bool _summaryNames;
    public WipeDebriefWindow(WorldState ws) : base("Wipe debrief", false, new(650, 430))
    {
        _ws = ws; _analyzer = new(ws); Instance = this; IsOpen = false;
        _finished = _analyzer.Finished.Subscribe(pull =>
        {
            _last = pull;
            _summary = null;
            if (_config.ShowAfterPull && ws.CurrentCFCID != 0) IsOpen = true;
            var text = WipeDebrief.Summary(pull, _config.LocalNames);
            var json = WipeDebrief.Json([pull], _config.LocalNames);
            var dir = Path.Combine(ReplayAnalysis.EncounterDump.TargetDirectory(), "WipeDebriefs");
            var file = $"{pull.Start:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}";
            var previous = _save;
            _save = Task.Run(async () =>
            {
                if (previous != null) try { await previous; } catch { }
                Directory.CreateDirectory(dir);
                await File.WriteAllTextAsync(Path.Combine(dir, file + ".txt"), text);
                await File.WriteAllTextAsync(Path.Combine(dir, file + ".json"), json);
            });
            _saveStatus = "Saving local debrief...";
        });
    }
    public void Tick()
    {
        _analyzer.Update();
        if (_analyzer.Active) IsOpen = false;
        if (_save is { IsCompleted: true })
            _saveStatus = _save.IsCompletedSuccessfully ? "Saved locally in the exports/WipeDebriefs folder." : "Could not save debrief. You can still copy it here.";
    }
    public void OpenLast() => IsOpen = true;
    public override void Draw()
    {
        if (_last == null) { ImGui.TextWrapped("The next completed pull will appear here."); return; }
        var p = _last;
        if (ImGui.Checkbox("Include character names in local reports and copies", ref _config.LocalNames))
            _config.Modified.Fire();
        if (_summary == null || _summaryNames != _config.LocalNames)
        {
            _summaryNames = _config.LocalNames;
            _summary = WipeDebrief.Summary(p, _summaryNames);
        }
        if (ImGui.Button("Copy wipe summary")) ImGui.SetClipboardText(_summary);
        ImGui.SameLine();
        if (ImGui.Button("Copy full details")) ImGui.SetClipboardText(WipeDebrief.Details([p], _config.LocalNames));
        ImGui.Separator();
        ImGui.TextWrapped(_summary);
        ImGui.Separator();
        ImGui.TextWrapped(_saveStatus);
        if (!ImGui.CollapsingHeader("Death details")) return;
        foreach (var f in p.Findings)
            ImGui.TextWrapped($"+{(f.At - p.Start).TotalSeconds:f1}s {f.Fact} {(f.IdentifyPlayers ? string.Join(", ", f.Involved.Select(a => a.Label(_config.LocalNames))) : "")}");
        for (var i = 0; i < p.Deaths.Length; ++i)
        {
            var d = p.Deaths[i];
            if (!ImGui.TreeNode($"+{(d.At - p.Start).TotalSeconds:f1}s {d.Player.Label(_config.LocalNames)}##{i}")) continue;
            ImGui.TextWrapped(d.Cause);
            ImGui.TextWrapped("Statuses: " + string.Join(", ", d.Statuses));
            foreach (var h in d.Timeline)
                ImGui.TextWrapped($"{(h.At - d.At).TotalSeconds:f2}s {h.Action}: damage {h.Damage:N0}, healing {h.Healing:N0}; HP {h.HPBefore:N0}/{h.MaxHP:N0}, shield {h.Shield:N0} HP");
            ImGui.TreePop();
        }
        if (p.Deaths.Length == 0) ImGui.TextWrapped("No deaths recorded in this pull.");
    }
    protected override void Dispose(bool disposing)
    {
        _finished.Dispose(); _analyzer.Dispose();
        if (Instance == this) Instance = null;
        base.Dispose(disposing);
    }
}
