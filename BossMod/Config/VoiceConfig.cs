namespace BossMod;

[ConfigDisplay(Name = "Voice packs", Order = 5)]
public sealed class VoiceConfig : ConfigNode
{
    [PropertyDisplay("Enable recorded callouts", tooltip: "The bundled Sassy pack contains explicit language. Local playback only. Only loaded recordings can play. No microphone access or automatic sharing.")]
    public bool Enabled = true;
    [PropertyDisplay("Voice volume (%)")]
    [PropertySlider(0, 100, Speed = 1)]
    public float Volume = 70;
    [PropertyDisplay("Universal mechanics")]
    public bool Universal = true;
    [PropertyDisplay("M12S personal callouts", tooltip: "Uses the same active personal instructions as your module. Enable the M12S readability beta for the full set.")]
    public bool M12S = true;
    [PropertyDisplay("Reactions to a spread clip or full party wipe")]
    public bool Reactions = true;
    public string Pack = "Sassy";
    public override void DrawCustom(UITree tree, WorldState ws) => VoiceService.Instance?.DrawSettings();
}
