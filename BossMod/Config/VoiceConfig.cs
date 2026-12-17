namespace BossMod;

[ConfigDisplay(Name = "Voice packs", Order = 5)]
public sealed class VoiceConfig : ConfigNode
{
    [PropertyDisplay("Enable recorded callouts", tooltip: "The bundled Qwen 1.7B voice contains explicit language. Local playback only. Only loaded recordings can play. No microphone access or automatic sharing.")]
    public bool Enabled = true;
    [PropertyDisplay("Boost and balance recorded voices", tooltip: "Makes quieter speech easier to hear and limits peaks. Also applies to previews. Turn off at 100% or below for the original mix.")]
    public bool LevelSpeech = true;
    public float Volume = 107;
    public float PlaybackVolume() => float.IsFinite(Volume) ? Math.Clamp(Volume / 100, 0, 1.5f) : 0;
    [PropertyDisplay("Universal mechanics (all supported duties, including M12S)")]
    public bool Universal = true;
    [PropertyDisplay("M12S personal callouts", tooltip: "Uses the same active personal instructions as your module. Enable the M12S readability beta for the full set.")]
    public bool M12S = true;
    [PropertyDisplay("Reactions to a spread clip or full party wipe")]
    public bool Reactions = true;
    public string Pack = VoicePack.DefaultName;
    public override void DrawCustom(UITree tree, WorldState ws) => VoiceService.Instance?.DrawSettings();
}
