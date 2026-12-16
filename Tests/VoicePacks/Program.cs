using System.Runtime.Loader;
using System.Text.Json;
using BossMod;

AssemblyLoadContext.Default.Resolving += (ctx, n) => { var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher", "addon", "Hooks", "dev", n.Name + ".dll"); return File.Exists(p) ? ctx.LoadFromAssemblyPath(p) : null; };
if (args[0]=="--checks") { Checks.Run(); return; }
Service.Config.Initialize(); Service.LuminaGameData = new Lumina.GameData(args[^1]);
BossModule.WindowConfig.M12SBetaGuidance = true;
var seen = new Dictionary<string,int>();
var spoken = new Dictionary<string,int>();
var shipped = new VoicePack(Path.Combine(AppContext.BaseDirectory, "BundledVoices"), "Sassy");
var clips = 0;
var directors = Enumerable.Range(0,8).Select(_ => new VoiceDirector()).ToArray();
void Count(Dictionary<string,int> counts, string key) => counts[key] = 1 + counts.GetValueOrDefault(key);
var replay = ReplayParserLog.ReadOperations(args[0]); var player = new ReplayPlayer(replay); var ws = player.WorldState;
var modules = new Dictionary<ulong, BossModule>(); var failures = new List<string>(); var diagnostics = new List<string>();
using var sub = ws.Actors.CastEvent.Subscribe((_, e) =>
{
    if (ws.Actors.Find(e.MainTargetID) is { } target && ws.Party.FindSlot(target.InstanceID) is >=0 and <8
        && modules.Values.Any(m => VoiceTriggers.Clipped(m,target,e)))
    {
        ++clips;
        directors[ws.Party.FindSlot(target.InstanceID)].SpreadClip(ws.CurrentTime.Ticks / TimeSpan.TicksPerMillisecond);
    }
});
var next = DateTime.MinValue; var rosterKey = ""; var samples = 0;
while (player.TickForward())
{
    var roster = ws.Party.WithSlot(true).Where(p => p.Item1 < 8).OrderBy(p => p.Item2.Class).ThenBy(p => p.Item1).ToArray();
    var key = string.Join(';', roster.Select(p => $"{p.Item1}:{p.Item2.InstanceID}:{p.Item2.Class}"));
    if (key != rosterKey)
    {
        rosterKey = key; var cfg = Service.Config.Get<PartyRolesConfig>(); cfg.Assignments.Clear();
        foreach (var group in roster.GroupBy(p => p.Item2.Role))
        {
            var first = group.Key switch { Role.Tank => 0, Role.Healer => 2, Role.Melee => 4, Role.Ranged => 6, _ => -1 };
            if (first < 0 || group.Count() != 2) continue;
            foreach (var (slot, _) in group) cfg.Assignments[ws.Party.Members[slot].ContentId] = (PartyRolesConfig.Assignment)first++;
        }
    }
    foreach (var (id, m) in modules.ToArray()) if (ws.Actors.Find(id) == null && m.StateMachine.ActiveState == null || m.CheckReset()) { m.Dispose(); modules.Remove(id); }
    foreach (var actor in ws.Actors)
    {
        if (modules.ContainsKey(actor.InstanceID)) continue;
        var info = BossModuleRegistry.FindByOID(actor.OID);
        if (info == null || info.ModuleType.Namespace?.StartsWith("BossMod.Dawntrail.Savage.M12S") != true) continue;
        var module = info.ModuleFactory(ws, actor); modules[actor.InstanceID] = module;
        module.Error.Subscribe((_, c, error) => diagnostics.Add($"{ws.CurrentTime:O} {c?.GetType().Name}: {error}"));
    }
    foreach (var m in modules.Values) m.Update();
    if (ws.CurrentTime < next) continue; next = ws.FutureTime(.5);
    foreach (var m in modules.Values.Where(m => m.StateMachine.ActiveState != null))
        foreach (var (slot, actor) in m.Raid.WithSlot().Where(p => p.Item1 < 8))
        {
        if (actor.IsDead || !actor.InCombat) continue;
        var hints = m.CalculateHintsForRaidMember(slot,actor);
        var calls = VoiceTriggers.Current(m,actor,hints,ws.CurrentZone==1327).ToArray();
        ++samples;
        foreach(var id in calls) Count(seen,id);
        if (directors[slot].Next(calls,ws.CurrentTime.Ticks/TimeSpan.TicksPerMillisecond,c=>shipped.Clips.ContainsKey(c.Id)) is { } cue)
        {
            if (cue.Id is "provoke" or "shirk" && actor.Role != Role.Tank) failures.Add("Tank swap called on non-tank");
            Count(spoken,cue.Id);
        }
    }
}
foreach(var m in modules.Values) m.Dispose();
File.WriteAllText(args[1],JsonSerializer.Serialize(new { samples, clips, seen, spoken, failures, errors = diagnostics.Count }));
Console.WriteLine($"{samples} samples, {clips} clips, {spoken.Count} cue types, {failures.Count} failures, {diagnostics.Count} module diagnostics");
if (failures.Count > 0 || samples == 0 || spoken.Count == 0) Environment.ExitCode=1;
