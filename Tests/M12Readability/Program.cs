using System.Runtime.Loader;
using System.Text.Json;
using System.Reflection;
using BossMod;
using BossMod.Components;
using BossMod.Dawntrail.Savage.M12S2Lindwurm;
using P1 = BossMod.Dawntrail.Savage.M12SLindwurm;

AssemblyLoadContext.Default.Resolving += (ctx, n) => { var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher", "addon", "Hooks", "dev", n.Name + ".dll"); return File.Exists(p) ? ctx.LoadFromAssemblyPath(p) : null; };
if (args[0] == "--transport") { await Transport.Run(args); return; }
Service.Config.Initialize(); Service.LuminaGameData = new Lumina.GameData(args[^1]);
if (args[0] == "--live-transport") { await Transport.Live(); return; }
if (args[0] == "--rep1-events")
{
    var log = ReplayParserLog.ReadOperations(args[1]); var playback = new ReplayPlayer(log); var world = playback.WorldState; var events = new List<object>();
    using var observed = world.Actors.CastEvent.Subscribe((caster, spell) =>
    {
        if (spell.Action.ID is 46302 or 46304)
            events.Add(new { at = world.CurrentTime, source = caster.InstanceID, action = spell.Action.ID, sequence = spell.GlobalSequence, target = spell.MainTargetID,
                hits = spell.Targets.Where(t => world.Party.FindSlot(t.ID) is >= 0 and < 8).Select(t => new { slot = world.Party.FindSlot(t.ID), hp = world.Actors.Find(t.ID)?.HPMP.CurHP, position = world.Actors.Find(t.ID) is { } a ? new[] { a.Position.X, a.Position.Z } : null }).ToArray() });
    });
    while (playback.TickForward()) { }
    File.WriteAllText(args[2], JsonSerializer.Serialize(events, new JsonSerializerOptions { WriteIndented = true })); return;
}
if (args[0] == "--checks") Tests.Run(); else if (args[0] is "--debrief" or "--debrief-local") { var r = ReplayParserLog.ReadOperations(args[1]); var pulls = WipeDebrief.Analyze(r); File.WriteAllText(args[2], WipeDebrief.Json(pulls, args[0] == "--debrief-local")); File.WriteAllText(args[2] + ".txt", WipeDebrief.Text(pulls, args[0] == "--debrief-local")); Console.WriteLine($"{pulls.Count} pulls, {pulls.Sum(p => p.Deaths.Length)} deaths, {pulls.Sum(p => p.Findings.Length)} mechanic findings"); } else Replay.Run(args);

static class Tests
{
    static int checks;
    public static void Check(bool condition, string why) { ++checks; if (!condition) throw new Exception(why); }
    public static Actor Actor(ulong id, WPos p, Class job = Class.PLD) => new(id, 0, 0, 0, "", 0, ActorType.Player, job, 100, new(p.X, 0, p.Z, 0));
    public static WorldState World(int first = 0)
    {
        var ws = new WorldState(TimeSpan.TicksPerSecond, "test"); ws.Frame.Timestamp = new(2026, 12, 8);
        Class[] jobs = [Class.PLD, Class.GNB, Class.WHM, Class.SGE, Class.MNK, Class.SAM, Class.DNC, Class.SMN];
        for (var slot = 0; slot < 8; ++slot)
        {
            var i = (slot + first) % 8; var a = Actor((ulong)i + 1, new(85 + i * 4, 110), jobs[i]);
            ws.Execute(new ActorState.OpCreate(a.InstanceID, 0, 0, 0, "", 0, ActorType.Player, a.Class, 100, a.PosRot, .5f, new(100, 100, 0, 0, 0), true, false, 0, 0, 0));
            ws.Execute(new PartyState.OpModify(slot, new((ulong)i + 101, a.InstanceID, false)));
        }
        return ws;
    }
    sealed class M(WorldState ws) : BossModule(ws, Actor(10000, new(100, 100)), new(100, 100), new ArenaBoundsSquare(20));
    sealed class Guide(BossModule m) : BossComponent(m), IM12PersonalGuide { public WPos Point = new(110, 100); public WPos? PersonalDestination(int slot, Actor actor) => Point; }
    sealed class Hazard(BossModule m) : GenericAOEs(m) { public AOEInstance[] Shapes = []; public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor) => Shapes; }
    public static void Run()
    {
        var config = BossModule.WindowConfig;
        using (var resource = typeof(BossModule).Assembly.GetManifestResourceStream("BossMod.Shaders.Compiled.world_overlay_ps.cso"))
        {
            using var bytes = new MemoryStream(); resource!.CopyTo(bytes);
            Check(bytes.ToArray().SequenceEqual(File.ReadAllBytes("BossMod/Framework/Shaders/Compiled/world_overlay_ps.cso")), "Plugin embeds the rebuilt opacity shader");
        }
        Check(!config.M12SBetaGuidance && config.WorldOverlayOpacity == 100, "Beta is opt-in; opacity preserves original appearance");
        Check(!Service.Config.Get<StaticSyncConfig>().Enabled && !Service.Config.Get<StaticSyncConfig>().GroupView, "Static membership and local group labels are separate opt-ins");
        foreach (var (input, expected) in new (float, float)[] { (-20, 0), (0, 0), (50, .5f), (100, 1), (200, 1), (float.NaN, 1) })
        { config.WorldOverlayOpacity = input; Check(config.WorldOverlayOpacityFactor == expected, "Opacity bounds and invalid value handling"); }
        config.WorldOverlayOpacity = 100;
        BossComponent.TextHints hints = []; hints.Add("Immediate hazard", true); hints.SetGuidance("STACK", "Spread next", false, 10); hints.SetGuidance("PYRETIC", "Move after expiry", true, 100); hints.SetGuidance("Low priority", null, false, 1);
        Check(hints.GuidanceNow == "NOW: PYRETIC" && hints.GuidanceNext == "Move after expiry" && hints.Any(h => h.Item1 == "Immediate hazard") && !hints.Any(h => h.Item1 == "NOW: STACK"), "One dominant current action retains urgent independent warnings");
        using (var m = new M(World()))
        {
            var pc = m.Raid[0]!; pc.PosRot.X = 90; pc.PosRot.Z = 100;
            var guide = new Guide(m); var danger = new Hazard(m); m.Components.Add(guide); m.Components.Add(danger);
            config.M12SBetaGuidance = true;
            Check(M12Readability.DirectRouteClear(m, 0, pc, guide.Point), "Clear corridor permits a direct route");
            danger.Shapes = [new(new AOEShapeCircle(4), new(100, 100))];
            Check(M12Readability.Clear(m, 0, pc, guide.Point) && !M12Readability.DirectRouteClear(m, 0, pc, guide.Point), "Safe endpoint must not imply safe path through a hazard");
            Check(M12Readability.Relevant(m, 0, pc, new AOEShapeCircle(1), new(100, 100), default, 0), "Keep route hazards");
            Check(!M12Readability.Relevant(m, 0, pc, new AOEShapeCircle(1), new(100, 119), default, 0), "Hide distant unrelated hazards only with a destination");
            Check(M12Readability.Relevant(m, 0, pc, new AOEShapeCircle(1), new(100, 119), default, pc.InstanceID), "Never hide own targeted mechanic");
            danger.Shapes = [new(new AOEShapeCircle(4), guide.Point)]; hints = [];
            M12Readability.Show(m, 0, pc, hints, "STACK", destination: guide.Point);
            Check(hints.GuidanceNow!.Contains("BLOCKED"), "Covered destination becomes a dodge instruction");
            Check(M12Readability.DestinationColor(true) == Colors.Safe, "Correct arrival stays green");
            config.M12SBetaGuidance = false;
            Check(M12Readability.Relevant(m, 0, pc, new AOEShapeCircle(1), new(100, 119), default, 0), "Live opt-out restores full visuals");
            Check(M12Readability.DestinationColor(true) == Colors.Danger, "Legacy destination presentation is preserved when beta is off");
            Curtain(m);
        }
        Settings();
        LocalMarkers();
        DebriefChecks.Run();
        SuperchainTankChecks.Run();
        Console.WriteLine($"{checks} production beta/static checks passed");
    }
    static void LocalMarkers()
    {
        var ws = World(); using var module = new M(ws); using var service = new StaticSyncService(ws);
        module.Components.Add(new Guide(module));
        var config = Service.Config.Get<StaticSyncConfig>(); var roles = Service.Config.Get<PartyRolesConfig>();
        for (var i = 0; i < 8; ++i) roles.Assignments[(ulong)i + 101] = (PartyRolesConfig.Assignment)i;
        Check(service.GroupMarkers(module, 0).Count == 0, "Group labels start disabled");
        config.GroupView = true;
        var markers = service.GroupMarkers(module, 0);
        Check(markers.Count == 8 && markers.Count(m => m.IsLocal) == 1, "One plugin user sees all eight configured roles without a server");
        var groups = StaticSyncService.GroupDestinations(markers.AsEnumerable().Reverse());
        Check(groups.Count == 1 && groups[0].Count == 8 && groups[0][0].IsLocal, "Shared stack labels combine and keep your exact destination primary");
        var distinct = markers.Select((m, i) => m with { Destination = new(85 + i * 4, 110) });
        Check(StaticSyncService.GroupDestinations(distinct).Count == 8, "Distinct spread spots keep their own labels");
        var hazard = new Hazard(module) { Shapes = [new(new AOEShapeCircle(3), new(110, 100))] }; module.Components.Add(hazard);
        Check(service.GroupMarkers(module, 0).Count == 8 && service.GroupMarkers(module, 0).All(m => m.Blocked), "Covered assigned spots remain visible and explicitly blocked");
        module.Components.Remove(hazard);
        roles.Assignments.Remove(101);
        Check(service.GroupMarkers(module, 0).Count == 0, "Incomplete roles do not produce guessed group labels");
        roles.Assignments[101] = PartyRolesConfig.Assignment.MT; config.Enabled = true;
        Check(service.GroupMarkers(module, 0).Count == 0, "Shared view waits for a validated synchronized plan");
        config.Enabled = config.GroupView = false;
    }
    static void Curtain(M module)
    {
        var type = typeof(BossModule).Assembly.GetType("BossMod.Dawntrail.Savage.M12SLindwurm.RavenousReach1")!;
        var cone = (SimpleAOEs)Activator.CreateInstance(type, module)!;
        cone.OnEventCast(module.PrimaryActor, new(new(ActionType.Spell, (uint)P1.AID.GrotesquerieCurtainCall), 0, 0, 0, default, 0, 0, default));
        cone.Casters.Add(new(new AOEShapeCone(35, 60.Degrees()), new(100, 100)));
        var enter = module.Raid[0]!; var avoid = module.Raid[1]!;
        enter.Statuses[0] = new((uint)P1.SID.RottingFlesh, 0, DateTime.MaxValue, 0);
        foreach (var beta in new[] { false, true })
        {
            BossModule.WindowConfig.M12SBetaGuidance = beta;
            Check(!cone.ActiveAOEs(0, enter)[0].Risky, "Rotting Flesh viewer enters cone");
            Check(cone.ActiveAOEs(1, avoid)[0].Risky, "Next viewer still avoids cone: no cross-player state leak");
            Check(!cone.ActiveAOEs(0, enter)[0].Risky, "Reverse viewing order remains correct");
        }
        BossModule.WindowConfig.M12SBetaGuidance = false;
    }
    static void Settings()
    {
        var key = StaticSyncProtocol.NewKey();
        var original = Service.Config.Get<M12S2LindwurmConfig>();
        var settings = StaticSettings.Capture(Service.Config);
        Check(!settings.Keys.Any(k => k.Contains("Opacity") || k.Contains("AI") || k.Contains("Key") || k.Contains("PersonalFocus")), "Shared settings exclude personal visuals, credentials and AI");
        var roles = Enumerable.Range(0, 8).Select(i => new StaticRole(StaticSyncProtocol.PlayerKey(key, (ulong)i + 101), i)).ToArray();
        var plan = new StaticPlan(1, StaticSyncProtocol.Build, roles, settings);
        Check(StaticSyncProtocol.Valid(plan), "Current-version plan validates");
        for (var member = 0; member < 5; ++member)
        {
            var root = new ConfigRoot(); root.Initialize(); var own = root.Get<M12S2LindwurmConfig>(); own.Rep2Strategy = Replication2Strategy.DN;
            var ws = World(member); root.Get<BossModuleConfig>().WorldOverlayOpacity = 37;
            root.Get<PartyRolesConfig>().Assignments[999] = PartyRolesConfig.Assignment.MT;
            Check(StaticSettings.Apply(root, plan, ws.Party, key), "Five participants can each apply a full eight-person roster");
            Check(own.Rep2Strategy == Replication2Strategy.BananaCodex, "Leader mechanics override member's own strategy");
            for (var slot = 0; slot < 8; ++slot) Check((int)root.Get<PartyRolesConfig>()[ws.Party.Members[slot].ContentId] == (slot + member) % 8, "Role mapping uses identity, not client-specific party order");
            Check(root.Get<BossModuleConfig>().WorldOverlayOpacity == 37, "Opacity stays local");
            using var stream = new MemoryStream(); using (var writer = new Utf8JsonWriter(stream)) own.Serialize(writer, Serialization.BuildSerializationOptions());
            var saved = JsonDocument.Parse(stream.ToArray()).RootElement.GetProperty(nameof(own.Rep2Strategy));
            var savedStrategy = saved.Deserialize<Replication2Strategy>(Serialization.BuildSerializationOptions());
            Check(savedStrategy == Replication2Strategy.DN, "Saving during sync preserves original local strategy");
            StaticSettings.Restore(root);
            Check(own.Rep2Strategy == Replication2Strategy.DN && root.Get<PartyRolesConfig>().Assignments.ContainsKey(999), "Leaving restores local mechanics and original role roster");
            Check(!StaticSettings.Apply(root, plan with { Build = "different" }, ws.Party, key), "Reject incompatible plugin builds");
            Check(!StaticSettings.Apply(root, plan with { Roles = roles[..5] }, ws.Party, key), "Five connected clients must not truncate the eight-player assignment roster");
            Check(!StaticSettings.Apply(root, plan with { Roles = [roles[0], roles[0]] }, ws.Party, key), "Reject duplicate player/role assignments");
            var malicious = new Dictionary<string, JsonElement>(settings) { ["BossMod.BossModuleConfig/AllowAutomaticActions"] = JsonSerializer.SerializeToElement(true) };
            Check(!StaticSettings.Apply(root, plan with { Settings = malicious }, ws.Party, key), "Remote plan cannot control automation");
            var malformed = new Dictionary<string, JsonElement>(settings);
            var groupKey = malformed.Keys.First(k => k.EndsWith("/P1BoundOfFaithAssignment"));
            malformed[groupKey] = JsonSerializer.SerializeToElement(new { Assignments = (int[]?)null });
            Check(!StaticSettings.Apply(root, plan with { Settings = malformed }, ws.Party, key), "Malformed shared assignment is rejected without crashing the plugin");
            malformed[groupKey] = JsonSerializer.SerializeToElement(new { Assignments = Enumerable.Range(64, 8).ToArray() });
            Check(!StaticSettings.Apply(root, plan with { Settings = malformed }, ws.Party, key), "Out-of-range assignments cannot pass bit-mask validation by wrapping");
        }
        Check(StaticSyncProtocol.PlayerKey(key, 101) != StaticSyncProtocol.PlayerKey(StaticSyncProtocol.NewKey(), 101), "Identity fingerprints are scoped to a private static");
    }
}

static class Replay
{
    public static void Run(string[] args)
    {
        try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal; } catch { }
        var replay = ReplayParserLog.ReadOperations(args[0]); var player = new ReplayPlayer(replay); var ws = player.WorldState;
        var modules = new Dictionary<ulong, BossModule>(); var failures = new List<string>(); var diagnostics = new List<string>();
        var counts = new Dictionary<string, int>(); var candidates = new Dictionary<string, int>(); var covered = new Dictionary<string, int>();
        var initialPatterns = new Dictionary<string, object>();
        var initialAvailability = new Dictionary<string, int>();
        var next = DateTime.MinValue; var rosterKey = ""; var samples = 0; var safeRoutes = 0; var suppressedRoutes = 0;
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
                    // Explicit test fixture roles, not a claim about the uploader's actual assignments.
                    BossModule.WindowConfig.M12SBetaGuidance = false;
                    var before = m.CalculateHintsForRaidMember(slot, actor).ToArray();
                    BossModule.WindowConfig.M12SBetaGuidance = true;
                    var hints = m.CalculateHintsForRaidMember(slot, actor); ++samples;
                    if (hints.Count(h => h.Item1.StartsWith("NOW: ")) > 1) failures.Add("Multiple primary actions");
                    foreach (var component in m.Components)
                    {
                        var personal = new BossComponent.TextHints(); component.AddHints(slot, actor, personal);
                        if (personal.GuidanceNow != null) counts[component.GetType().Name] = counts.GetValueOrDefault(component.GetType().Name) + 1;
                        if (component is IM12PersonalGuide guide && !actor.IsDead && guide.PersonalDestination(slot, actor) is { } candidate)
                        {
                            var name = component.GetType().Name;
                            if (name == "Replication1Guidance")
                            {
                                var type = component.GetType();
                                var sourceComponent = m.Components.FirstOrDefault(c => c.GetType().Name == "MightyMagicTopTierSlamFirstBait");
                                var sourceCount = sourceComponent == null ? 0 : ((Array)sourceComponent.GetType().GetProperty("BaitSources")!.GetValue(sourceComponent)!).Length;
                                var wingComponent = m.Components.FirstOrDefault(c => c.GetType().Name == "WingedScourge") as GenericAOEs;
                                var coneCount = wingComponent == null ? 0 : wingComponent.ActiveAOEs(slot, actor).Length;
                                var availability = $"{sourceCount} sources, {coneCount} cones";
                                initialAvailability[availability] = initialAvailability.GetValueOrDefault(availability) + 1;
                                if (sourceCount == 2 && coneCount == 4)
                                {
                                    var snapKey = $"raw:{m.PrimaryActor.InstanceID}:{sourceCount}:{coneCount}:{ws.CurrentTime:HH:mm:ss}";
                                    if (slot == 0 && !initialPatterns.ContainsKey(snapKey))
                                    {
                                        var src = ((System.Collections.IEnumerable)sourceComponent!.GetType().GetProperty("BaitSources")!.GetValue(sourceComponent)!).Cast<object>().Select(o => new { position = (WPos)o.GetType().GetProperty("Position")!.GetValue(o)!, stack = (bool)o.GetType().GetProperty("Stack")!.GetValue(o)! }).ToArray();
                                        var a = (PartyRolesConfig.Assignment[])type.GetField("_assignments", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(component)!;
                                        initialPatterns[snapKey] = new { raw = true, at = ws.CurrentTime, preferred = a.Select(r => (WPos)type.GetMethod("InitialPosition", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(component, [r])!).Select(p => new[] {p.X,p.Z}), sources = src.Select(s => new { position = new[] {s.position.X,s.position.Z}, s.stack }), cones = wingComponent!.ActiveAOEs(slot, actor).ToArray().Select(c => new { origin = new[] {c.Origin.X,c.Origin.Z}, rotation = c.Rotation.Rad }) };
                                    }
                                }
                                var pattern = (string)type.GetField("_initialPattern", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(component)!;
                                if (pattern.Length > 0 && !initialPatterns.ContainsKey(pattern))
                                {
                                    var adjusted = (WPos[]?)type.GetField("_initialAdjusted", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(component);
                                    var assignments = (PartyRolesConfig.Assignment[])type.GetField("_assignments", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(component)!;
                                    var preferred = assignments.Select(a => (WPos)type.GetMethod("InitialPosition", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(component, [a])!).ToArray();
                                    var bait = m.Components.FirstOrDefault(c => c.GetType().Name == "MightyMagicTopTierSlamFirstBait");
                                    var sources = ((System.Collections.IEnumerable)bait!.GetType().GetProperty("BaitSources")!.GetValue(bait)!).Cast<object>().Select(o => new { position = (WPos)o.GetType().GetProperty("Position")!.GetValue(o)!, stack = (bool)o.GetType().GetProperty("Stack")!.GetValue(o)! }).ToArray();
                                    var cones = ((GenericAOEs)m.Components.First(c => c.GetType().Name == "WingedScourge")).ActiveAOEs(slot, actor).ToArray();
                                    object Point(WPos p) => new[] { p.X, p.Z };
                                    initialPatterns[pattern] = new { at = ws.CurrentTime, preferred = preferred.Select(Point), adjusted = adjusted?.Select(Point), sources = sources.Select(s => new { position = Point(s.position), s.stack }), cones = cones.Select(c => new { origin = Point(c.Origin), rotation = c.Rotation.Rad }) };
                                    if (adjusted != null)
                                    {
                                        float Distance(WPos a, WPos b) => (a - b).Length();
                                        int Group(WPos p) => (p.X >= m.Center.X ? 1 : 0) + (p.Z >= m.Center.Z ? 2 : 0);
                                        foreach (var c in Enumerable.Range(0, sources.Length))
                                        {
                                            var expected = Enumerable.Range(0,8).OrderBy(i => MathF.Round(Distance(preferred[i],sources[c].position),1)).ThenBy(i => preferred[i].X).ThenBy(i => preferred[i].Z).Take(sources[c].stack ? 1 : 2).ToArray();
                                            var actual = Enumerable.Range(0,8).OrderBy(i => Distance(adjusted[i],sources[c].position)).Take(sources[c].stack ? 1 : 2).ToArray();
                                            if (!expected.Order().SequenceEqual(actual.Order())) failures.Add("Rep1 adjustment changes the intended bait targets");
                                            foreach (var i in actual)
                                            {
                                                var nearby = Enumerable.Range(0,8).Where(j => Distance(adjusted[i],adjusted[j])<=5).ToArray();
                                                if (sources[c].stack ? nearby.Length != 2 || nearby.Any(j => Group(preferred[j]) != Group(preferred[i])) : nearby.Length != 1) failures.Add("Rep1 adjusted stack/spread formation is incompatible");
                                            }
                                        }
                                        for (var i = 0; i < 8; ++i)
                                            if (!m.Arena.InBounds(adjusted[i]) || cones.Any(c => c.Check(adjusted[i]))) failures.Add("Rep1 adjusted position intersects recorded cone or arena edge");
                                    }
                                }
                            }
                            candidates[name] = candidates.GetValueOrDefault(name) + 1;
                            if (!M12Readability.Clear(m, slot, actor, candidate)) covered[name] = covered.GetValueOrDefault(name) + 1;
                        }
                    }
                    if (M12Readability.Destination(m, slot, actor) is { } point && M12Readability.Clear(m, slot, actor, point))
                    {
                        if (!m.Arena.InBounds(point)) failures.Add("Marker outside arena");
                        if (M12Readability.DirectRouteClear(m, slot, actor, point))
                        {
                            ++safeRoutes;
                            foreach (var c in m.Components.OfType<GenericAOEs>())
                                foreach (var a in c.ActiveAOEs(slot, actor))
                                    if (a.Risky && Enumerable.Range(0, 101).Any(i => a.Check(WPos.Lerp(actor.Position, point, i / 100f)))) failures.Add("Green line intersects a live hazard");
                        }
                        else ++suppressedRoutes;
                    }
                    BossModule.WindowConfig.M12SBetaGuidance = false;
                    if (!before.SequenceEqual(m.CalculateHintsForRaidMember(slot, actor))) failures.Add("Turning beta off did not restore original hints");
                }
        }
        foreach (var module in modules.Values) module.Dispose();
        File.WriteAllText(args[1], JsonSerializer.Serialize(new { samples, safeRoutes, suppressedRoutes, counts, candidates, covered, initialAvailability, initialPatterns, failures, diagnostics }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{samples} player samples; {safeRoutes} verified routes; {suppressedRoutes} unsafe shortcuts suppressed; {failures.Count} failures");
        if (failures.Count > 0) Environment.ExitCode = 1;
    }
}

static class Transport
{
    public static async Task Live()
    {
        var room = StaticSyncProtocol.NewKey(16); var owner = StaticSyncProtocol.NewKey(); var member = StaticSyncProtocol.NewKey();
        if (!await StaticSyncClient.Create(room, owner, member)) throw new Exception("Could not create live test room");
        var clients = Enumerable.Range(0, 5).Select(i => new StaticSyncClient(room, i == 0 ? owner : member)).ToArray();
        async Task<StaticEnvelope> Wait(StaticSyncClient client, long revision)
        {
            var until = DateTime.UtcNow.AddSeconds(30);
            while (DateTime.UtcNow < until)
            {
                while (client.TryRead(out var message)) if (message is { Type: "snapshot" } && message.Revision == revision) return message;
                await Task.Delay(20);
            }
            throw new Exception("Live static snapshot timed out");
        }
        try
        {
            await Task.WhenAll(clients.Select(c => Wait(c, 0)));
            var roles = Enumerable.Range(0, 8).Select(i => new StaticRole(StaticSyncProtocol.PlayerKey(member, (ulong)i + 101), i)).ToArray();
            var plan = new StaticPlan(1, StaticSyncProtocol.Build, roles, StaticSettings.Capture(Service.Config));
            clients[0].Send(new { type = "publish", revision = 0, plan });
            var snapshots = await Task.WhenAll(clients.Select(c => Wait(c, 1)));
            for (var i = 0; i < 5; ++i)
            {
                var root = new ConfigRoot(); root.Initialize();
                if (!StaticSettings.Apply(root, snapshots[i].Plan!, Tests.World(i).Party, member)) throw new Exception("Live shared settings failed validation");
                StaticSettings.Restore(root);
            }
            foreach (var c in clients) c.Dispose();
            using var rejoined = new StaticSyncClient(room, member);
            if ((await Wait(rejoined, 1)).Plan!.Roles.Length != 8) throw new Exception("Live reconnect lost roles");
            Console.WriteLine("Live Cloudflare relay: five production clients applied all eight roles and mechanic settings; reconnect restored the persisted plan. Synthetic identities only.");
        }
        finally { foreach (var c in clients) c.Dispose(); }
    }
    public static async Task Run(string[] args)
    {
        var clients = Enumerable.Range(0, 5).Select(_ => new StaticSyncClient(args[2], args[3], new Uri(args[1]))).ToArray();
        try
        {
            async Task<StaticEnvelope> Snapshot(StaticSyncClient client)
            {
                var until = DateTime.UtcNow.AddSeconds(15);
                while (DateTime.UtcNow < until)
                {
                    while (client.TryRead(out var message)) if (message is { Type: "snapshot", Plan: not null }) return message;
                    await Task.Delay(20);
                }
                throw new Exception("Production WebSocket client failed to receive the room snapshot");
            }
            var snapshots = await Task.WhenAll(clients.Select(Snapshot));
            if (snapshots.Any(s => s.Plan!.Roles.Length != 8 || s.Revision != snapshots[0].Revision)) throw new Exception("Five production clients disagree about eight-person plan");
            Console.WriteLine("CLIENTS READY");
            var resumed = await Task.WhenAll(clients.Select(Snapshot));
            if (resumed.Any(s => s.Revision != snapshots[0].Revision)) throw new Exception("Automatic reconnect lost the current plan");
            foreach (var client in clients) client.Dispose();
            await Task.Delay(100);
            using var reconnect = new StaticSyncClient(args[2], args[3], new Uri(args[1]));
            if ((await Snapshot(reconnect)).Revision != snapshots[0].Revision) throw new Exception("Reconnected client did not restore current revision");
            Console.WriteLine("Five production C# WebSocket clients received eight roles; all automatically reconnected after a forced drop and restored the current plan.");
        }
        finally { foreach (var client in clients) client.Dispose(); }
    }
}
