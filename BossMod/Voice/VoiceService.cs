using Dalamud.Bindings.ImGui;
using System.Diagnostics;
using System.IO;

namespace BossMod;

public sealed class VoiceService : IDisposable
{
    public static VoiceService? Instance { get; private set; }
    private readonly VoiceConfig _config = Service.Config.Get<VoiceConfig>();
    private readonly VoiceOutput _output = new();
    private readonly VoiceDirector _director = new();
    private readonly WorldState _world;
    private readonly string _root, _bundledRoot;
    private readonly EventSubscription _events;
    private VoicePack? _pack;
    private string[] _names = [];
    private string _status = "";
    private BossModule? _module;
    private bool _inCombat, _wiped, _running;
    private long _next;
    private Task<string>? _export;
    private bool _missingOnly;

    public VoiceService(WorldState world, string configDirectory, string pluginDirectory)
    {
        _world = world;
        _root = Path.Combine(configDirectory, "VoicePacks");
        _bundledRoot = Path.Combine(pluginDirectory, "BundledVoices");
        _events = world.Actors.CastEvent.Subscribe(OnCast);
        Instance = this;
        if (_config.Enabled) Refresh();
    }

    private void Try(Action action)
    {
        try { action(); }
        catch (Exception ex) { _status = ex.Message; }
    }

    private void Refresh()
    {
        _output.Stop();
        _director.Reset();
        _pack = null;
        Try(() =>
        {
            Directory.CreateDirectory(Path.Combine(_root, "Sassy"));
            Directory.CreateDirectory(Path.Combine(_root, "Serious"));
            _names = Directory.EnumerateDirectories(_root).Select(d => Path.GetFileName(d)).Where(VoicePack.ValidName).Order().ToArray();
            if (!_names.Contains(_config.Pack)) _config.Pack = "Sassy";
            _pack = new(_root, _config.Pack, _bundledRoot);
            _status = _pack.Skipped > 0 ? $"{_pack.Skipped} takes skipped. Check filenames and file sizes." : "";
        });
    }

    private bool Available(VoiceCue cue) => _pack?.Clips.ContainsKey(cue.Id) == true && cue.Group switch
    {
        VoiceGroup.Universal => _config.Universal,
        VoiceGroup.M12S => _config.M12S,
        _ => _config.Reactions
    };

    private void OnCast(Actor caster, ActorCastEvent spell)
    {
        if (_running && _config.Reactions && _module != null && _world.Party[PartyState.PlayerSlot] is { IsDead: false } player
            && VoiceTriggers.Clipped(_module, player, spell)) _director.SpreadClip(Environment.TickCount64);
    }

    public void Tick(BossModule? module, Actor? player, bool hidden, BossComponent.TextHints? existing)
    {
        if (!_config.Enabled || hidden || player == null || !(_config.Volume > 0))
        {
            if (_running) { _output.Stop(); _director.Reset(); _module = null; _inCombat = _wiped = false; }
            _running = false;
            return;
        }
        if (!_running && _pack == null) Refresh();
        _running = true;
        if (_pack == null || _pack.Clips.Count == 0) return;
        var now = Environment.TickCount64;
        if (module != _module)
        {
            _module = module;
            _director.Reset();
        }
        if (now < _next) return;
        _next = now + 100;
        if (player.InCombat && !player.IsDead)
        {
            _wiped = false;
            _inCombat = true;
        }
        if (player.IsDead)
        {
            if (_inCombat && !_wiped && _world.CurrentCFCID != 0 && _config.Reactions)
            {
                var party = _world.Party.WithSlot(true).Where(p => p.Item1 < 8).Select(p => p.Item2).ToArray();
                if (party.Length >= 4 && party.All(p => p.IsDead))
                {
                    _wiped = true;
                    _output.Stop();
                    Speak(["wipe"], now);
                }
            }
            return;
        }
        if (!player.InCombat)
        {
            if (_inCombat) { _director.Reset(); _output.Stop(); }
            _inCombat = false;
            return;
        }
        if (module?.StateMachine.ActiveState == null || !ReferenceEquals(module.WorldState, _world)) return;
        var hints = existing ?? module.CalculateHintsForRaidMember(PartyState.PlayerSlot, player);
        var calls = VoiceTriggers.Current(module, player, hints, _world.CurrentZone == 1327);
        Speak(calls, now);
    }

    private void Speak(IEnumerable<string> calls, long now)
    {
        if (_director.Next(calls, now, Available, _output.Busy) is { } cue)
            Play(_pack!.Pick(cue.Id), cue.Priority);
    }

    private bool Play(string path, int priority) => _output.Play(path, priority, _config.PlaybackVolume(), _config.LevelSpeech);

    private void DrawVolume()
    {
        var volume = _config.PlaybackVolume() * 100;
        ImGui.SetNextItemWidth(Math.Min(ImGui.GetWindowWidth() * .50f, 300));
        if (ImGui.SliderFloat("Alert volume", ref volume, 0, 150, "%.0f%%"))
        {
            _config.Volume = Math.Clamp(MathF.Round(volume), 0, 150);
            if (_config.PlaybackVolume() == 0) _output.Stop();
            _config.Modified.Fire();
        }
        var sample = _pack?.TestClip();
        if (ImGui.Button("Test alert"))
        {
            if (sample == null) _status = "No recordings in this pack.";
            else if (_config.PlaybackVolume() == 0) _status = "Muted. Raise Alert volume to hear a test.";
            else _status = Play(sample, VoiceOutput.PreviewPriority) ? "" : "A live alert is playing. Try again when it finishes.";
        }
        ImGui.SameLine();
        if (ImGui.Button("Stop voice")) _output.Stop();
        ImGui.TextWrapped("Test and live alerts share this volume. Above 100% adds extra boost. Test repeats the same clip for comparison.");
    }

    public void DrawSettings()
    {
        if (_pack == null && _status.Length == 0) Refresh();
        if (ImGui.BeginCombo("Active pack", _config.Pack))
        {
            foreach (var name in _names)
                if (ImGui.Selectable(name, _config.Pack == name))
                {
                    _config.Pack = name;
                    _config.Modified.Fire();
                    Refresh();
                }
            ImGui.EndCombo();
        }
        DrawVolume();
        if (ImGui.Button("Open VoicePacks folder")) Try(() => Process.Start(new ProcessStartInfo(_root) { UseShellExecute = true }));
        ImGui.SameLine();
        if (ImGui.Button("Refresh packs")) Refresh();
        ImGui.TextWrapped("Sassy includes explicit language. Add clips in VoicePacks/Sassy to replace a call or Sassy/Extras to add new takes. Each take plays once per shuffle.");
        ImGui.TextWrapped("Put WAV or MP3 clips inside a pack folder. Use stack.wav, stack_2.mp3, etc. Up to 8 takes per cue, 6 seconds and 4 MB each. Refresh after edits. Missing clips stay silent.");
        ImGui.TextWrapped("To install a shared pack, extract its folder into VoicePacks. To share yours, send the exported ZIP yourself. Only recognized audio files are included.");
        if (_export?.IsCompleted == true)
        {
            _status = _export.IsCompletedSuccessfully ? "Saved " + _export.Result : _export.Exception?.GetBaseException().Message ?? "Export failed";
            _export = null;
        }
        if (_status.Length != 0) ImGui.TextWrapped(_status);
        if (_output.Error.Length != 0) ImGui.TextWrapped(_output.Error);
        if (_pack is not { } pack) return;
        ImGui.TextUnformatted($"{pack.Clips.Count}/{VoiceCue.All.Length} cues recorded");
        if (pack.Clips.Count > 0 && _export == null)
        {
            ImGui.SameLine();
            if (ImGui.Button("Export pack ZIP")) _export = Task.Run(pack.Export);
        }
        ImGui.Checkbox("Missing only", ref _missingOnly);
        foreach (var group in Enum.GetValues<VoiceGroup>())
        {
            if (!ImGui.CollapsingHeader(group.ToString())) continue;
            foreach (var cue in VoiceCue.All.Where(c => c.Group == group))
            {
                var takes = pack.Clips.GetValueOrDefault(cue.Id);
                if (_missingOnly && takes != null) continue;
                ImGui.TextUnformatted($"{cue.Id}.wav   |   {cue.Trigger}");
                if (takes != null)
                {
                    ImGui.SameLine();
                    if (ImGui.SmallButton($"Preview ({takes.Count})##{cue.Id}"))
                        Play(pack.Pick(cue.Id), VoiceOutput.PreviewPriority);
                }
                ImGui.TextWrapped(takes == null
                    ? "Missing   " + (_config.Pack == "Serious" ? cue.Serious : cue.Sassy)
                    : string.Join("  ", takes.Select(s => Path.GetFileName(s))));
            }
        }
    }

    public void Dispose()
    {
        _events.Dispose();
        _output.Dispose();
        if (Instance == this) Instance = null;
    }
}
