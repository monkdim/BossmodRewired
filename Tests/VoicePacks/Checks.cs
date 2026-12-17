using BossMod;
using NAudio.Wave;
using System.IO.Compression;

static class Checks
{
    private static int _count;
    private static void Check(bool result, string msg)
    {
        if (!result) throw new Exception(msg);
        ++_count;
    }

    private static (double energy, int samples) Measure(string file, float volume, bool level)
    {
        using var decoder = new NAudio.Wave.MediaFoundationReader(file);
        using var source = new VoiceSamples(decoder.ToSampleProvider(), volume, level);
        var block = new float[1536];
        int n, length = 0;
        double energy = 0;
        float peak = 0;
        while ((n = source.Read(block, 2, block.Length - 2)) > 0)
        {
            for (int i = 2; i < n + 2; ++i)
            {
                peak = Math.Max(peak, Math.Abs(block[i]));
                energy += block[i] * block[i];
            }
            length += n;
        }
        Check(length > 0 && double.IsFinite(energy) && peak <= (level || volume > 1 ? .971f : 1), "bounded output for " + Path.GetFileName(file));
        return (energy, length);
    }

    public static void Run()
    {
        Service.Config.Initialize();
        var config = Service.Config.Get<VoiceConfig>();
        Check(config.Enabled && config.Pack == "Qwen" && config.Universal && config.Reactions && config.M12S && config.Volume > 0, "default Qwen voice and categories");
        Check(VoiceTriggers.Hint("Stop everything!",false,false) == "stop", "stop");
        Check(VoiceTriggers.Hint("Move!",true,false) == "move", "move");
        Check(VoiceTriggers.Hint("Turn away from gaze!",true,false) == "away", "gaze");
        Check(VoiceTriggers.Hint("Face the eye!",true,false) == "look", "inverted gaze");
        Check(VoiceTriggers.Hint("NOW: TAKE YOUR CONE-BAIT POSITION",true,true) == "cone-bait", "Idyllic cone");
        Check(new VoiceDirector().Next(["wipe"],1000,_=>true)?.Id == "wipe", "party down reaction");
        var dir = Directory.CreateTempSubdirectory("RewiredVoice-");
        try
        {
            // Known silence only. Do not use a player's own recordings in playback tests.
            var silent = dir.FullName;
            using (var wav = new NAudio.Wave.WaveFileWriter(Path.Combine(silent, "silent.wav"), new NAudio.Wave.WaveFormat(44100, 16, 1)))
                wav.Write(new byte[44100], 0, 44100);
            var frame = new byte[417];
            frame[0] = 0xff; frame[1] = 0xfb; frame[2] = 0x90;
            File.WriteAllBytes(Path.Combine(silent, "silent.mp3"), Enumerable.Repeat(frame, 20).SelectMany(f => f).ToArray());
            var bundled = Path.Combine(AppContext.BaseDirectory, "BundledVoices");
            var installed = new VoicePack(dir.FullName, config.Pack, bundled);
            string[] starter = ["stack", "spread", "dodge", "clip", "wipe", "provoke", "shirk", "no-candy", "blocked", "face", "route", "cleanse"];
            Check(installed.TestClip() == installed.Clips["stack"][0] && installed.TestClip() == installed.TestClip(), "repeatable test clip");
            Check(new VoicePack(dir.FullName, "Serious").TestClip() == null, "empty pack test");
            Check(config.Volume == 107 && config.PlaybackVolume() == 1.07f, "shared default test and live volume");
            foreach (var saved in new[] { 0, 70, 107, 128 })
            {
                var existing = new VoiceConfig();
                existing.Deserialize(System.Text.Json.JsonSerializer.SerializeToElement(new { Volume = saved }), Serialization.BuildSerializationOptions());
                Check(existing.Volume == saved, "preserve saved volume");
            }
            foreach (var name in new[] { "Sassy", "Serious", "Nicole" })
            {
                var old = dir.CreateSubdirectory(name);
                File.Copy(Path.Combine(silent, "silent.wav"), Path.Combine(old.FullName, "stack.wav"));
                Check(!VoicePack.AvailableNames(dir.FullName).Contains(name) && File.Exists(Path.Combine(old.FullName, "stack.wav")), "retired pack hidden without deleting files");
            }
            foreach (var (value, expected) in new (float, float)[] { (-1, 0), (0, 0), (30, .3f), (100, 1), (150, 1.5f), (200, 1.5f), (float.NaN, 0) })
                Check(new VoiceConfig { Volume = value }.PlaybackVolume() == expected, "volume limits");
            Check(installed.Skipped == 0 && installed.Clips.Count == 47, "exact bundle");
            foreach (var cue in VoiceCue.All)
            {
                Check(installed.Clips[cue.Id].Count == 12, $"variations for {cue.Id}");
                string? previous = null;
                for (int n = 0; n < 4; n++)
                {
                    var cycle = Enumerable.Range(0, 12).Select(_ => installed.Pick(cue.Id)).ToArray();
                    Check(cycle.Distinct().Count() == 12 && cycle[0] != previous, $"shuffle for {cue.Id}");
                    previous = cycle[^1];
                }
            }
            var roast = Path.Combine(bundled, config.Pack, "wipe.wav");
            Check(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(roast))) ==
                "4ddf52e8db640cd814b2c764dc4c248e2184166805f301c96378511177a7e881", "original Qwen 1.7B roast");
            Check(starter.All(installed.Clips.ContainsKey), "default pack includes every starter cue");
            Check(VoiceCue.All.All(c => installed.Clips.ContainsKey(c.Id)), "complete bundled pack");
            Check(VoiceTriggers.Hint("NOW: GRAB THE NE DEFAMATION TETHER",true,true)=="tether","Idyllic grab");
            Check(VoiceTriggers.Hint("NOW: KEEP THE SE STACK TETHER",false,true)=="keep-tether","Idyllic keep");
            Check(VoiceTriggers.Hint("NOW: LOOK E — WAIT FOR CONES",false,true)==null,"preview is not a move call");
            foreach (var m12 in new[] { false, true })
            {
                Check(VoiceTriggers.Hint("GTFO from cleave!", true, m12) == "dodge", "personal cleave");
                Check(VoiceTriggers.Hint("GTFO from tank!", false, m12) == null, "safe from tank");
                Check(VoiceTriggers.Hint("GTFO from baited AOE!", true, m12) == "avoid", "personal avoid");
                Check(VoiceTriggers.Hint("Stack!", true, m12) == "stack", "universal stack");
            }
            Check(VoiceTriggers.Hint("NOW: SOAK YOUR WIND TOWER", true, true) == "tower", "Idyllic elemental tower");
            Check(VoiceTriggers.Hint("Your assigned tower conflicts with your debuff", true, true) == null, "no unsafe tower");
            Check(VoiceTriggers.Hint("NOW: YOUR TANK STACK", true, true) == "stack", "reenactment");
            Check(VoiceTriggers.Hint("NOW: YOUR TANK STACK", true, false) == null, "M12S scope");
            Check(new VoiceDirector().Next(["stack", "east-stack"], 1000, _ => true)?.Id == "east-stack", "direction beats general stack");
            Check(new VoiceDirector().Next(["tower", "leave-tower"], 1000, _ => true)?.Id == "leave-tower", "wrong tower first");
            var gains = new List<double>();
            Check(config.LevelSpeech, "speech leveling enabled by default");
            Check(Measure(Path.Combine(silent, "silent.wav"), 1.5f, true).energy == 0, "silence preserved");
            foreach (var file in installed.Clips.Values.SelectMany(takes => takes))
            {
                using var audio = new NAudio.Wave.MediaFoundationReader(file);
                Check(audio.TotalTime.TotalSeconds is > 0 and <= 6 && audio.WaveFormat.Channels == 1, file);
                var buffer = new byte[8192];
                int read, signal = 0;
                while ((read = audio.Read(buffer, 0, buffer.Length)) > 0)
                    for (var s = 0; s < read; s += 2)
                        if (Math.Abs((int)BitConverter.ToInt16(buffer, s)) > 1000) ++signal;
                Check(signal > audio.WaveFormat.SampleRate / 20, "speech level signal in " + file);
            }
            foreach (var file in installed.Clips.Values.SelectMany(takes => takes))
            {
                var original = Measure(file, .70f, false);
                var balanced = Measure(file, .70f, true);
                var standard = Measure(file, config.PlaybackVolume(), config.LevelSpeech);
                var boost = Measure(file, 1.5f, true);
                Check(standard.energy > balanced.energy && standard.energy <= boost.energy, "default boost within slider range");
                Check(original.samples == balanced.samples && balanced.samples == boost.samples, "levels preserve duration");
                Check(boost.energy > balanced.energy, "boost is effective");
                gains.Add(10 * Math.Log10(balanced.energy / original.energy));
            }
            gains.Sort();
            Console.WriteLine($"Leveling at 70% across {gains.Count} recordings, gain in dB: min {gains.First():f2}, median {gains[gains.Count / 2]:f2}, max {gains.Last():f2}");
            Check(gains[gains.Count / 2] > 2, "audible median gain");
            Check(new VoicePack(dir.FullName, "Custom", bundled).Clips.Count == 0, "no Qwen bleed into custom packs");
            var folder = dir.CreateSubdirectory("Qwen");
            foreach (var f in new[] { "stack.wav", "stack_2.wav", "stack_3.wav", "other.wav", "stack_foo.wav", "stack.mp3.exe" })
                File.Copy(Path.Combine(silent, "silent.wav"), Path.Combine(folder.FullName, f));
            var overridden = new VoicePack(dir.FullName, "Qwen", bundled);
            Check(overridden.Clips["stack"].All(c => Path.GetDirectoryName(c) == folder.FullName) && overridden.Clips.ContainsKey("spread"), "local takes replace only their cue");
            var pack = new VoicePack(dir.FullName, "Qwen");
            Check(pack.Clips.Count == 1 && pack.Clips["stack"].Count == 3 && pack.Skipped == 2, "scan approved audio only");
            Check(!VoicePack.ValidName(@"..\other") && !VoicePack.ValidName("C:/"), "folder escape");
            var last = "";
            for (int i = 0; i < 50; i++)
            {
                var next = pack.Pick("stack");
                Check(next != last, "random variations cannot repeat back to back");
                last = next;
            }
            using (var zip = ZipFile.OpenRead(pack.Export()))
                Check(zip.Entries.Count == 3 && zip.Entries.All(e => e.FullName.StartsWith("Qwen/stack") && e.FullName.EndsWith(".wav")), "audio-only archive");
            var extras = folder.CreateSubdirectory("Extras");
            foreach (var n in new[] { "stack_2.mp3", "stack_4.wav", "stack_5.wav", "stack_6.wav", "move_8.wav" })
                File.Copy(Path.Combine(silent, "silent.wav"), Path.Combine(extras.FullName, n));
            var extended = new VoicePack(dir.FullName, "Qwen", bundled);
            Check(extended.Clips["stack"].Count == 6 && extended.Clips["move"].Count == installed.Clips["move"].Count, "extras merge within take limit");
            Check(extended.Clips["move"].Contains(installed.Clips["move"][0]), "first take preserved");
            last = "";
            for (int pass = 0; pass < 12; pass++)
            {
                var cycle = Enumerable.Range(0, 6).Select(_ => extended.Pick("stack")).ToArray();
                Check(cycle.Distinct().Count() == 6 && cycle[0] != last, "six unique takes without a repeat across shuffle boundaries");
                last = cycle[^1];
            }
            var d = new VoiceDirector();
            string? Call(int ms, params string[] ids) => d.Next(ids, ms, _ => true)?.Id;
            Check(Call(0, "clip", "stack") == "stack", "personal first");
            Check(Call(100, "stack") == null && Call(200, "provoke") == "provoke", "edge and emergency");
            Check(Call(300, "clip") == null, "no late joke");
            for (int t = 500; t < 10000; t += 100) Check(Call(t, "provoke") == null, "no repeats on persistent warnings");
            Check(Call(12000, "provoke") == "provoke", "new mechanic after gap");
            Check(d.Next(["shirk"], 14000, _ => false) == null, "silent missing or disabled cue");
            Check(VoiceTriggers.Hint("NOW: ALPHA: CO-TANK MUST PROVOKE",true,true) == null, "no co-tank prompts");
            Check(VoiceTriggers.Hint("NOW: PROVOKE NOW - take the boss",true,true) == "provoke", "personal swap");
            Check(VoiceTriggers.Hint("NOW: SHIRK YOUR CO-TANK",true,false) == null, "duty gate");
            Check(VoiceTriggers.Hint("NOW: HOLD IN YOUR STACK",false,true) == null, "no movement on arrival");
            Check(VoiceTriggers.Hint("Stack!",false,false) == null && VoiceTriggers.Hint("Stack!",true,false) == "stack", "stack safety");
            Check(VoiceTriggers.Hint("NOW: YOUR SPOT IS BLOCKED - AVOID THE DANGER",true,true) == "blocked", "no route when blocked");
            Check(VoiceTriggers.Hint("NOW: WAIT / DODGE — NO CLEAR ROUTE YET", true, true) == "wait-route", "no route");
            Check(VoiceTriggers.Hint("NOW: CANDY DONE - AVOID A SECOND", true, true) == "no-candy", "personal candy stop");
            d.Reset();
            d.SpreadClip(3000);
            Check(d.Next([],3050,_ => true, true) == null && Call(3400) == "clip" && Call(3600) == null, "one joke after the channel clears");
            d.SpreadClip(12500);
            Check(Call(12500,"provoke") == "provoke" && Call(14500) == null, "emergency wins and old joke expires");
            Check(VoiceCue.All.Length == VoiceCue.ById.Count, "unique cues");
            using var output = new VoiceOutput();
            Check(!output.Play(last, 30, 0), "muted");
            Check(output.Play(last, VoiceOutput.PreviewPriority, .2f) && !output.Busy, "test does not reserve a live alert slot");
            Check(output.Play(last, 10, .2f), "reaction starts");
            Check(output.Play(Path.Combine(silent, "silent.mp3"), 100, .2f), "urgent interrupt");
            Check(!output.Play(last, VoiceOutput.PreviewPriority, .2f), "test cannot interrupt a live call");
            Check(!output.Play(last, 5, .2f), "joke cannot interrupt");
            Thread.Sleep(1100);
            Check(output.Error == "", "MP3: " + output.Error);
            Check(output.Play(last, 90, .2f), "WAV starts");
            Thread.Sleep(900);
            Check(output.Error == "", "WAV: " + output.Error);
            Console.WriteLine($"{_count} voice pack checks passed");
        }
        finally { dir.Delete(true); }
    }
}
