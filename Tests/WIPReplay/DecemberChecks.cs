using BossMod;
using BossMod.Endwalker.Ultimate.DSW2;
using System.Text.Json;

// These checks drive the production components without a live game or a connected group.
static class DecemberChecks
{
    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static BossModule Create(WorldState ws, string name)
    {
        var info = BossModuleRegistry.RegisteredModules.Values.Single(m => m.ModuleType.Name == name);
        var boss = new Actor(0xFADE, info.PrimaryActorOID, 0, 0, "", 0, ActorType.Enemy, Class.None, 100, new(100, 0, 100, 0));
        return info.ModuleFactory(ws, boss);
    }

    private static BossComponent Component(BossModule module, string name)
        => (BossComponent)Activator.CreateInstance(module.GetType().Assembly.GetType(module.GetType().Namespace + "." + name)!, module)!;

    public static void Go(string[] args)
    {
        Service.Config.Initialize();
        Service.LuminaGameData = new Lumina.GameData(args[0]);
        switch (args[1])
        {
            case "assignments": Assignments(); break;
            case "doom": Doom(args[2]); break;
            case "geometry": Geometry(args[2], args[3]); break;
            default: throw new ArgumentException("Expected assignments, doom or geometry");
        }
    }

    private static void Assignments()
    {
        var ws = new WorldState(TimeSpan.TicksPerSecond, "fixture");
        ws.Frame.Timestamp = new(2026, 12, 15);
        using (var angra = Create(ws, "A31AngraMainyu"))
        {
            var brands = (BossMod.Components.GenericAOEs)Component(angra, "Brands");
            var pc = new Actor(42, 0, 0, 0, "", 0, ActorType.Player, Class.WAR, 100, new(100, 0, 100, 0));
            brands.OnCastStarted(angra.PrimaryActor, new ActorCastInfo { Action = new(ActionType.Spell, 3272), TotalTime = 2.5f });
            Require(brands.ActiveAOEs(0, pc).Length == 0, "No brand on the first cast");
            foreach (uint id in new uint[] { 636, 637 })
            {
                pc.Statuses[0] = new(id, 0, DateTime.MaxValue, 0);
                var zones = brands.ActiveAOEs(0, pc);
                Require(zones.Length == 1 && zones[0].Check(new(100, 110)) == (id == 636)
                    && zones[0].Check(new(100, 90)) == (id == 637), "Avoid the previous brand");
            }
            ws.Frame.Timestamp = ws.CurrentTime.AddSeconds(5);
            brands.Update();
            Require(brands.ActiveAOEs(0, pc).Length == 0, "Brand hint expired");
        }
        var roles = Service.Config.Get<PartyRolesConfig>().Assignments;
        var config = Service.Config.Get<DSW2Config>();
        Require(!config.P6WrothNaurAssignments, "Wroth must be opt-in");
        for (var i = 0; i < 8; ++i)
        {
            var id = (ulong)(i + 1);
            ws.Execute(new ActorState.OpCreate(id, 0, i, 0, "", 0, ActorType.Player, Class.WHM, 100, new(100, 0, 100, 0), 0.5f, default, true, true, 0, 0, 0));
            ws.Execute(new PartyState.OpModify(i, new(id, id, false)));
            roles[id] = (PartyRolesConfig.Assignment)i;
        }
        using var module = Create(ws, "DSW2");
        var party = Enumerable.Range(0, 8).Select(i => module.Raid[i]!).ToArray();
        var cases = 0;
        config.P6WrothNaurAssignments = true;
        for (var mask = 0; mask < 256; ++mask)
        {
            var spreads = Enumerable.Range(0, 8).Where(i => (mask & (1 << i)) != 0).ToArray();
            if (spreads.Length != 4)
                continue;
            var rest = Enumerable.Range(0, 8).Except(spreads).ToArray();
            foreach (var a in rest)
            foreach (var b in rest.Where(i => i > a))
            {
                var component = Component(module, "P6WrothAssignments");
                var slot = component.GetType().GetMethod("Slot")!.CreateDelegate<Func<Actor, int>>(component);
                var spread = new ActorStatus(2758, 0, ws.FutureTime(10), 0);
                var stack = new ActorStatus(2759, 0, ws.FutureTime(10), 0);
                foreach (var i in spreads)
                    component.OnStatusGain(party[i], ref spread);
                component.OnStatusGain(party[a], ref stack);
                component.Update();
                Require(party.All(p => slot(p) < 0), "Partial debuffs must not produce spots");
                component.OnStatusGain(party[b], ref stack);
                component.Update();
                Require(spreads.Select(i => slot(party[i])).Order().SequenceEqual(new[] { 0, 1, 2, 3 }), "Unique spread spots");
                Require(slot(party[a]) != slot(party[b]) && rest.Count(i => slot(party[i]) == 4) == 2 && rest.Count(i => slot(party[i]) == 5) == 2, "One partner per stack");
                if (cases == 0)
                {
                    var marked = party[spreads.First(i => slot(party[i]) != 0)];
                    ws.Execute(new WaymarkState.OpSignChange(Sign.Attack1, marked.InstanceID));
                    component.Update();
                    Require(slot(marked) == 0 && spreads.Select(i => slot(party[i])).Distinct().Count() == 4, "Respect a new spread sign without duplicating a slot");
                    ws.Execute(new WaymarkState.OpSignChange(Sign.Attack1, 0));
                    foreach (var i in spreads)
                        party[i].Statuses[0] = spread;
                    party[a].Statuses[0] = stack;
                    party[b].Statuses[0] = stack;
                    var partner = rest.Single(i => i != a && i != b && slot(party[i]) == slot(party[a]));
                    var other = rest.Single(i => i != a && i != b && i != partner);
                    ws.Execute(new ActorState.OpDead(party[partner].InstanceID, true));
                    ws.Execute(new ActorState.OpDead(party[b].InstanceID, true));
                    component.Update();
                    Require(slot(party[other]) == slot(party[a]), "Re-pair the surviving partner with the surviving stack");
                    ws.Execute(new ActorState.OpDead(party[partner].InstanceID, false));
                    ws.Execute(new ActorState.OpDead(party[b].InstanceID, false));
                    foreach (var pc in party)
                        pc.Statuses[0] = default;
                    roles.Remove(8);
                    component.Update();
                    Require(party.All(p => slot(p) < 0), "Missing roles must clear stale spots");
                    roles[8] = PartyRolesConfig.Assignment.R2;
                }
                ++cases;
            }
        }
        Require(cases == 420, "All Wroth distributions");
        Console.WriteLine($"{cases} Wroth distributions passed");
    }

    private static void Doom(string path)
    {
        var player = new ReplayPlayer(ReplayParserLog.ReadOperations(path));
        var ws = player.WorldState;
        using var module = Create(ws, "M12S2TheLindwurm");
        var doom = Component(module, "IdyllicDreamDoom");
        var gains = 0;
        var losses = 0;
        var prompts = 0;
        var mask = doom.GetType().GetField("_doomSlots", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        void Observe(Actor actor, int index, bool gained)
        {
            var status = actor.Statuses[index];
            var slot = ws.Party.FindSlot(actor.InstanceID);
            if (status.ID != 3364 || slot < 0)
                return;
            if (gained)
            {
                doom.OnStatusGain(actor, ref status);
                ++gains;
            }
            else
            {
                doom.OnStatusLose(actor, ref status);
                ++losses;
            }
            Require(((BitMask)mask.GetValue(doom)!)[slot] == gained, "Doom slot did not follow status");
            if (!gained || actor.PendingDispels.Count != 0)
                return;
            foreach (var (i, pc) in ws.Party.WithSlot())
            {
                var hints = new BossComponent.TextHints();
                doom.AddHints(i, pc, hints);
                var cleanse = hints.Any(h => h.Item1.StartsWith("Cleanse "));
                Require(cleanse == pc.Class.CanEsuna(), "Cleanse instruction shown to incorrect job");
                if (cleanse)
                    ++prompts;
            }
        }
        using var gain = ws.Actors.StatusGain.Subscribe((a, i) => Observe(a, i, true));
        using var lose = ws.Actors.StatusLose.Subscribe((a, i) => Observe(a, i, false));
        while (player.TickForward()) { }
        Require(gains > 0 && losses > 0 && prompts > 0 && ((BitMask)mask.GetValue(doom)!).None(), "Doom lifecycle was not exercised");
        Console.WriteLine($"Doom gains {gains}, removals {losses}, healer prompts {prompts}");
    }

    private static void Geometry(string path, string output)
    {
        var player = new ReplayPlayer(ReplayParserLog.ReadOperations(path));
        var ws = player.WorldState;
        var rows = new List<object>();
        using var starts = ws.Actors.CastStarted.Subscribe(caster =>
        {
            if (caster.CastInfo is not { } cast || cast.Action.ID is not (26621 or 26622 or 30717 or 30958 or 30959 or 30968))
                return;
            var origin = cast.LocXZ;
            var offset = origin - caster.Position;
            rows.Add(new { id = cast.Action.ID, x = caster.Position.X, z = caster.Position.Z, ox = origin.X, oz = origin.Z,
                along = offset.Dot(cast.Rotation.ToDirection()), rotation = cast.Rotation.Deg });
        });
        using var sub = ws.Actors.CastEvent.Subscribe((caster, spell) =>
        {
            if (spell.Action.ID is not (1875 or 3346 or 1790 or 10332 or 11446 or 11447 or 10812 or 11445 or 10813 or 10324))
                return;
            foreach (var hit in spell.Targets)
            {
                if (ws.Actors.Find(hit.ID) is not { Type: ActorType.Player } target)
                    continue;
                var offset = target.Position - caster.Position;
                var angle = Math.Abs((Angle.FromDirection(offset) - spell.Rotation).Normalized().Deg);
                rows.Add(new { id = spell.Action.ID, source = caster.OID, r = caster.HitboxRadius, angle, distance = offset.Length() });
            }
        });
        while (player.TickForward()) { }
        File.WriteAllText(output, JsonSerializer.Serialize(rows));
    }
}
