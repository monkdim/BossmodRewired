using System.Runtime.Loader;
using System.Text.Json;
using BossMod;
using BossMod.Components;
AssemblyLoadContext.Default.Resolving += (context, name) => {
    foreach (var folder in new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher", "addon", "Hooks", "dev"), Path.GetFullPath("BossMod/bin/Release"), AppContext.BaseDirectory }) {
        var path = Path.Combine(folder, name.Name + ".dll");
        if (File.Exists(path)) return context.LoadFromAssemblyPath(path);
    }
    return null;
};
if(args[0]=="--december")DecemberChecks.Go(args[1..]);else if(args[0]=="--four-checks")FourChecks.Go(args[1..]);else if(args[0]=="--four-probe")FourProbe.Go(args[1..]);else if(args[0]=="--probe")Probe.Go(args[1..]);else if(args[0]=="--checks")Checks.Go(args[1..]);else Run.Go(args);
static class Run {
    sealed class Stats {
        public string Name { get; set; } = "";
        public int Loads { get; set; }
        public int ActiveFrames { get; set; }
        public int AOESamples { get; set; }
        public int HintSamples { get; set; }
        public HashSet<string> Components { get; set; } = [];
        public HashSet<uint> Casts { get; set; } = [];
        public HashSet<uint> Events { get; set; } = [];
        public Dictionary<string,int> Hints { get; set; } = [];
        public List<string> Errors { get; set; } = [];
        public HashSet<string> LiveClientOnly { get; set; } = [];
    }
    public static void Go(string[] args) {
        try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal; } catch { }
        Service.Config.Initialize();
        Service.LuminaGameData = new Lumina.GameData(args[3]);
        var selected = JsonDocument.Parse(File.ReadAllText(args[2])).RootElement.EnumerateArray().Select(x=>x.GetProperty("module").GetString()!).ToHashSet();
        var replay = ReplayParserLog.ReadOperations(args[0]);
        var player = new ReplayPlayer(replay); var ws = player.WorldState;
        var modules = new Dictionary<ulong,BossModule>(); var stats = new Dictionary<string,Stats>();
        var snapshots = new Dictionary<(ulong,uint),(DateTime at,string module,bool simple,GenericAOEs.AOEInstance[] aoes)>();
        var predictions = new List<object>(); var failures = new List<string>(); var next = DateTime.MinValue;var hitChecks=0;var hitDiagnostics=new List<object>();
        Stats S(BossModule m) => stats[m.GetType().FullName!];
        void Snapshot(Actor caster) {
            if(caster.CastInfo is not {} cast) return;
            foreach(var m in modules.Values) {
                if(m.StateMachine.ActiveState == null) continue;
                var pc=m.Raid[0] ?? m.PrimaryActor;
                var components=m.Components.OfType<GenericAOEs>().Where(c=>c.WatchedAction==cast.Action.ID).ToArray();
                var aoes=components.SelectMany(c=>c.ActiveAOEs(0,pc).ToArray()).ToArray();
                // A proximity circle marks the severe-damage region; damage outside it is expected.
                if(aoes.Length>0) snapshots[(caster.InstanceID,cast.Action.ID)]=(ws.CurrentTime,m.GetType().FullName!,components.All(c=>c is SimpleAOEs and not ProximityAOEs),aoes);
            }
        }
        using var casts=ws.Actors.CastStarted.Subscribe(caster=>{foreach(var m in modules.Values) if(m.StateMachine.ActiveState!=null) S(m).Casts.Add(caster.CastInfo!.Action.ID);});
        using var finish=ws.Actors.CastFinished.Subscribe(Snapshot);
        using var events=ws.Actors.CastEvent.Subscribe((caster,spell)=>{
            foreach(var m in modules.Values) if(m.StateMachine.ActiveState!=null) S(m).Events.Add(spell.Action.ID);
            Snapshot(caster);
            if(!snapshots.TryGetValue((caster.InstanceID,spell.Action.ID),out var snap)||(ws.CurrentTime-snap.at).TotalSeconds>1) return;
            float Error(GenericAOEs.AOEInstance a) => Math.Min(Math.Min((a.Origin-caster.Position).LengthSq(),(a.Origin-spell.TargetXZ).LengthSq()),ws.Actors.Find(spell.MainTargetID) is {} target?(a.Origin-target.Position).LengthSq():float.MaxValue);
            var closest=snap.aoes.OrderByDescending(a => a.ActorID == caster.InstanceID).ThenBy(Error).First();
            if(snap.simple) foreach(var hit in spell.Targets) {
                if(ws.Actors.Find(hit.ID) is not {Type:ActorType.Player} target)continue;
                var damage=false;foreach(var effect in hit.Effects.AsSpan())if(effect.Type is ActionEffectType.Damage or ActionEffectType.BlockedDamage or ActionEffectType.ParriedDamage)damage=true;
                if(!damage)continue;++hitChecks;
                var margin=snap.aoes.Min(a=>a.Shape.Distance(a.Origin,a.Rotation).Distance(target.Position));
                if(margin>1.5f)hitDiagnostics.Add(new{module=snap.module,action=spell.Action.ID,at=ws.CurrentTime,margin,shape=closest.Shape.ToString()});
            }
            // Event locations are independent of the predicted origins. Positional tolerances are
            // diagnostic only: captures can contain stale actor positions and zero target locations.
            predictions.Add(new{module=snap.module,action=spell.Action.ID,at=ws.CurrentTime,simple=snap.simple,originError=Math.Sqrt(Error(closest)),timingError=(ws.CurrentTime-closest.Activation).TotalSeconds,shape=closest.Shape.ToString()});
        });
        var frames=0;
        try {
            while(player.TickForward()) {
                ++frames;
                // Like the in-game manager, retain an active multi-phase module after its first
                // boss disappears. Its state machine decides when the encounter is finished.
                foreach(var (id,m) in modules.ToArray()) if((ws.Actors.Find(id)==null && m.StateMachine.ActiveState==null)||m.CheckReset()) {m.Dispose();modules.Remove(id);}
                foreach(var actor in ws.Actors) {
                    if(modules.ContainsKey(actor.InstanceID))continue;
                    var info=BossModuleRegistry.FindByOID(actor.OID);
                    if(info==null||!selected.Contains(info.ModuleType.FullName!))continue;
                    var name=info.ModuleType.FullName!;
                    if(!stats.ContainsKey(name))stats[name]=new(){Name=name};
                    var m=info.ModuleFactory(ws,actor);modules[actor.InstanceID]=m;++S(m).Loads;
                    m.Error.Subscribe((_,c,message)=>S(m).Errors.Add($"{ws.CurrentTime:O} {c?.GetType().Name}: {message}"));
                }
                foreach(var m in modules.Values) {
                    m.Update(); if(m.StateMachine.ActiveState==null)continue;
                    ++S(m).ActiveFrames;
                }
                if(ws.CurrentTime<next)continue;next=ws.CurrentTime.AddSeconds(.5);
                foreach(var m in modules.Values) {
                    if(m.StateMachine.ActiveState==null)continue;
                    var s=S(m);
                    if(!float.IsFinite(m.Center.X)||!float.IsFinite(m.Center.Z))failures.Add($"{s.Name}: invalid arena");
                    foreach(var c in m.Components) {
                        s.Components.Add(c.GetType().Name);
                        var global = new BossComponent.GlobalHints();
                        c.AddGlobalHints(m.Raid[0] ?? m.PrimaryActor, global);
                        s.HintSamples += global.Count;
                        foreach (var hint in global) s.Hints[hint] = s.Hints.GetValueOrDefault(hint) + 1;
                        foreach(var (slot,actor) in m.Raid.WithSlot()) {
                            // Thin Ice reads live movement input, which a saved replay cannot reproduce.
                            if(c is ThinIce){s.LiveClientOnly.Add(c.GetType().Name);continue;}
                            var hints=new BossComponent.TextHints();c.AddHints(slot,actor,hints);s.HintSamples+=hints.Count;
                            foreach(var hint in hints) s.Hints[hint.Item1]=s.Hints.GetValueOrDefault(hint.Item1)+1;
                            if(c is not GenericAOEs aoe)continue;
                            foreach(var a in aoe.ActiveAOEs(slot,actor)) {
                                ++s.AOESamples;
                                if(!float.IsFinite(a.Origin.X)||!float.IsFinite(a.Origin.Z)||!float.IsFinite(a.Rotation.Rad))failures.Add($"{s.Name}/{c.GetType().Name}: invalid AOE");
                            }
                        }
                    }
                }
                foreach(var actor in ws.Actors) Snapshot(actor);
            }
        } catch(Exception ex){ failures.Add(ex.ToString()); }
        foreach(var m in modules.Values)m.Dispose();
        File.WriteAllText(args[1],JsonSerializer.Serialize(new{frames,operations=replay.Ops.Count,modules=stats.Values,predictions,hitChecks,hitDiagnostics,failures}));
        Console.WriteLine($"{frames} frames; {stats.Count} modules; {predictions.Count} resolved predictions; {failures.Count} failures");
        if(failures.Count>0)Environment.ExitCode=1;
    }
}
