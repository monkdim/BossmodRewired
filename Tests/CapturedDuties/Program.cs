using System.Runtime.Loader;
using BossMod;
using BossMod.Components;

AssemblyLoadContext.Default.Resolving += (ctx, n) =>
{
    var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher", "addon", "Hooks", "dev", n.Name + ".dll");
    return File.Exists(path) ? ctx.LoadFromAssemblyPath(path) : null;
};
Service.Config.Initialize();
using var data = Service.LuminaGameData = new Lumina.GameData(args[0]);
Dictionary<uint,uint[]> actions = new()
{
    [0x15CB] = [5907], [0x1802] = [6866], [0x17A5] = [6681,6829,6727,6748,6751,6745],
    [0x180E] = [6887,6893,6884], [0x290C] = [15981,15931,15932],
    [0x296B] = [16324,16333,16334,16335,16337,16347],
    [0x298C] = [16631,16630,16627,16621,16629,16633], [0xCC0] = [3070,3069]
};
var expected = actions.Values.SelectMany(a=>a).ToHashSet();
var seen = new HashSet<uint>();
int checks = 0, errors = 0;
void Check(bool ok, string reason)
{
    checks++;
    if (!ok) { Console.WriteLine(reason); errors++; }
}
var sharing = new SetupConfig();
var stats = new InsightsConfig();
Check(stats.Allowed(sharing),"default full sharing");
sharing.ShareFightData = false;
Check(!stats.Allowed(sharing),"master off");
sharing.ShareFightData = true;
sharing.ShareFullReplayEvidence = false;
Check(!stats.Allowed(sharing),"summaries only");
sharing.ShareFullReplayEvidence = true;
sharing.ShareEndpoint = "https://custom.invalid/";
Check(!stats.Allowed(sharing),"custom destination");
sharing.ShareEndpoint = "";
stats.Enabled = false;
Check(!stats.Allowed(sharing),"independent opt-out");
foreach (var path in File.ReadLines(args[1]))
{
    var play = new ReplayPlayer(ReplayParserLog.ReadOperations(path));
    var ws = play.WorldState;
    BossModule? module = null;
    int casts = 0;
    var snapshots = new Dictionary<ulong,GenericAOEs.AOEInstance>();
    IDisposable? starts = null;
    void OnStarted(Actor caster)
    {
        if (caster.CastInfo is not { } cast || !expected.Contains(cast.Action.ID)) return;
        var id = cast.Action.ID;
        casts++;
        Check(module != null && actions[module.PrimaryActor.OID].Contains(id), $"Missed module for {id}");
        if (module == null) return;
        var handled = false;
        foreach (var comp in module.Components)
        {
            if (comp is SimpleAOEs aoe && aoe.WatchedAction == id)
                foreach (var shape in aoe.Casters.Where(a=>a.ActorID==caster.InstanceID))
                {
                    snapshots[caster.InstanceID]=shape;
                    handled = true;
                }
            if (comp is CastHint hint && hint.WatchedAction == id && hint.Casters.Contains(caster))
                handled = true;
        }
        Check(handled,$"Missed cast {id}");
        if (handled) seen.Add(id);
        if (id is 6884 or 16633)
        {
            var baits=module.Components.OfType<GenericBaitAway>().SelectMany(c=>c.CurrentBaits);
            Check(baits.Any(b=>b.Target.InstanceID==cast.TargetID), $"Missing splash {id}");
            foreach (var (_,pc) in ws.Party.WithSlot())
                Check(VoiceTriggers.Current(module,pc,new BossComponent.TextHints(),false).Contains("buster") == (pc.InstanceID==cast.TargetID), $"Wrong buster recipient {id}");
        }
    }
    using var events = ws.Actors.CastEvent.Subscribe((a,e) =>
    {
        if (!expected.Contains(e.Action.ID) || !snapshots.Remove(a.InstanceID,out var shape)) return;
        foreach (var t in e.Targets)
            if (ws.Actors.Find(t.ID) is {Type:ActorType.Player} p)
                foreach (var effect in t.Effects.ValidEffects())
                    if (!effect.AtSource && effect.Type is ActionEffectType.Damage or ActionEffectType.BlockedDamage or ActionEffectType.ParriedDamage)
                        Check(shape.Check(p.Position), $"Missed damage {e.Action.ID}: {p.Position} vs {shape.Origin}");
    });
    using var manager = new BossModuleManager(ws);
    using var loaded = manager.ModuleLoaded.Subscribe(m =>
    {
        if (!actions.ContainsKey(m.PrimaryActor.OID)) return;
        module=m;
        Check(m.Info is { } info && info.Maturity>=BossModuleInfo.Maturity.Contributed && info.GroupID==ws.CurrentCFCID, $"Registration {m.PrimaryActor.OID:X}");
        starts?.Dispose();
        snapshots.Clear();
        // Observe the component state after its own handlers, including on repulls.
        starts=ws.Actors.CastStarted.Subscribe(OnStarted);
        m.Error.Subscribe((_,c,message)=>Check(false,$"{c?.GetType().Name} {message}"));
    });
    while (play.TickForward()) manager.Update();
    Check(casts>0,"No relevant cast");
    Console.WriteLine($"{module?.PrimaryActor.OID:X}: {casts} casts");
    starts?.Dispose();

}
Check(seen.SetEquals(expected),"Missing actions "+string.Join(",",expected.Except(seen)));
Console.WriteLine($"{seen.Count} unique actions, {checks} checks, {errors} errors");
Environment.ExitCode=errors>0?1:0;
