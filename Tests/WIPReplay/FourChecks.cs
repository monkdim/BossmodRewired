using System.Text.Json;
using BossMod;
using BossMod.Components;

static class FourChecks
{
    static int count;
    static void Check(bool ok, string why) { if (!ok) throw new Exception(why); ++count; }
    static WPos Pos(JsonElement p) => new(p[0].GetSingle(), p[1].GetSingle());
    static Actor Actor(ulong id, uint oid, WPos p) => new(id, oid, 0, 0, "", 0, ActorType.Player, Class.WHM, 100, new(p.X, 0, p.Z, 0));
    static BossModule Module(string suffix)
    {
        var info = BossModuleRegistry.RegisteredModules.Values.Single(x => x.ModuleType.FullName!.EndsWith(suffix));
        var ws = new WorldState(TimeSpan.TicksPerSecond, "fixture");
        ws.Frame.Timestamp = new(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);
        return info.ModuleFactory(ws, Actor(10000, info.PrimaryActorOID, default));
    }
    static BossComponent Component(BossModule m, string name) => (BossComponent)Activator.CreateInstance(m.GetType().Assembly.GetType(m.GetType().Namespace + "." + name)!, m)!;
    static ActorCastEvent Event(uint action, WPos p) => new(new(ActionType.Spell, action), 0, 0, 0, new(p.X, 0, p.Z), 0, 0, default);
    public static void Go(string[] args)
    {
        Service.Config.Initialize(); Service.LuminaGameData = new Lumina.GameData(args[0]);
        using var doc = JsonDocument.Parse(File.ReadAllText(args[1]));
        var fixture = doc.RootElement;
        var towerHits = 0;
        foreach (var seq in fixture.GetProperty("towers").EnumerateArray())
        {
            using var m = Module("A34CloudofDarkness.A34CloudofDarkness");
            var c = (GenericTowers)Component(m, "ParticleBeamTowers");
            foreach (var e in seq.GetProperty("events").EnumerateArray())
            {
                m.WorldState.Frame.Timestamp = e.GetProperty("at").GetDateTime();
                var a = e.GetProperty("a"); var actor = Actor(a.GetProperty("id").GetUInt64(), a.GetProperty("oid").GetUInt32(), Pos(a.GetProperty("p")));
                switch (e.GetProperty("kind").GetString())
                {
                    case "spawn": c.OnActorCreated(actor); c.OnActorCreated(actor); Check(c.Towers.Count(t => t.ActorID == actor.InstanceID) == 1, "Tower actor is not duplicated"); break;
                    case "despawn": c.OnActorDestroyed(actor); Check(!c.Towers.Any(t => t.ActorID == actor.InstanceID), "Despawn clears tower"); break;
                    case "event":
                        var tower = c.Towers.Single(t => t.Position.AlmostEqual(actor.Position, 1f));
                        Check(Math.Abs((tower.Activation - m.WorldState.CurrentTime).TotalSeconds) < .25, "Tower warned approximately 9.85s before independently recorded impact");
                        Check(tower.Shape is AOEShapeCircle { Radius: 5 } && tower.MinSoakers == 1 && tower.MaxSoakers == 24, "Tower geometry and alliance occupancy");
                        c.OnEventCast(actor, Event(e.GetProperty("action").GetUInt32(), default));
                        Check(!c.Towers.Any(t => t.Position.AlmostEqual(actor.Position, 1f)), "Successful and failed tower resolution clear without main target/location");
                        ++towerHits; break;
                }
            }
            Check(c.Towers.Count == 0, "Captured tower sequence leaves no stale markers");
        }
        Check(towerHits == 99, "All 98 soaked and one failed tower checked");
        using (var m = Module("A34CloudofDarkness.A34CloudofDarkness"))
        {
            var c = (GenericTowers)Component(m, "ParticleBeamTowers");
            var pc = Actor(2, 0, new(10, 10));
            var other = Actor(3, 0, new(0, 0));
            m.WorldState.Execute(new ActorState.OpCreate(other.InstanceID, 0, 0, 0, "", 0, ActorType.Player, Class.WHM, 100, other.PosRot, .5f, new(100, 100, 0, 0, 0), true, false, 0, 0, 0));
            m.WorldState.Execute(new PartyState.OpModify(8, new(0, other.InstanceID, false)));
            c.OnActorCreated(Actor(4, 0x1e974e, new(0, 0)));
            c.OnActorCreated(Actor(5, 0x1e974e, new(20, 0)));
            Check(c.ActiveTowers(0, pc).ToArray().Single().Position == new WPos(20, 0), "An alliance soaker covers a tower; other players see the empty one");
            pc.PosRot.X = 0; pc.PosRot.Z = 0;
            Check(c.ActiveTowers(0, pc).Length == 2, "Own soaked tower remains visible alongside an empty tower");
            var hints = new BossComponent.TextHints(); c.AddHints(0, pc, hints);
            Check(hints.Count == 1 && !hints[0].Item2, "Sharing a covered tower does not produce a false too-many-soakers warning");
            c.OnActorDestroyed(Actor(5, 0x1e974e, new(20, 0)));
            pc.PosRot.X = 10; pc.PosRot.Z = 10; hints.Clear(); c.AddHints(0, pc, hints);
            Check(hints.Count == 0 && c.ActiveTowers(0, pc).IsEmpty, "No unnecessary soak instruction when every tower is covered");
            m.WorldState.Actors.Find(other.InstanceID)!.IsDead = true;
            Check(c.ActiveTowers(0, pc).Length == 1, "Dead soaker does not hide an uncovered tower");
        }
        foreach (var seq in fixture.GetProperty("pads").EnumerateArray())
        {
            using var m = Module("A31AngraMainyu.A31AngraMainyu"); var c = Component(m, "DoomPads");
            var active = c.GetType().GetProperty("ActivePad")!; var safeSpot = c.GetType().GetMethod("SafeSpot")!;
            var actors = new Dictionary<ulong, Actor>(); Actor? expected = null; var pc = Actor(20000, 0, m.Center);
            foreach (var e in seq.GetProperty("events").EnumerateArray())
            {
                m.WorldState.Frame.Timestamp = e.GetProperty("at").GetDateTime();
                var a = e.GetProperty("a"); var id = a.GetProperty("id").GetUInt64();
                if (!actors.TryGetValue(id, out var actor)) actors[id] = actor = Actor(id, a.GetProperty("oid").GetUInt32(), Pos(a.GetProperty("p")));
                var v = e.GetProperty("value");
                switch (e.GetProperty("kind").GetString())
                {
                    case "estate":
                        c.OnActorEState(actor, v.GetUInt16());
                        if (v.GetInt32() == 4) expected = actor; else if (expected == actor) expected = null; break;
                    case "eanim":
                        c.OnActorEAnim(actor, (v[0].GetUInt32() << 16) | v[1].GetUInt32());
                        if (expected == actor && v[0].GetInt32() == 1 && v[1].GetInt32() == 16) expected = null; break;
                    case "despawn": c.OnActorDestroyed(actor); if (expected == actor) expected = null; break;
                }
                Check(ReferenceEquals(active.GetValue(c), expected), "Marker follows observed pad switch, including reversed same-frame event ordering");
                pc.Statuses[0] = default;
                Check(safeSpot.Invoke(c, [pc]) == null, "Players without Doom receive no pad marker");
                pc.Statuses[0] = new(210, 0, DateTime.MaxValue, 0);
                Check(Equals(safeSpot.Invoke(c, [pc]), expected?.Position), "Doom victim gets the currently lit pad");
            }
            m.WorldState.Frame.Timestamp = m.WorldState.FutureTime(6); c.Update();
            Check(active.GetValue(c) == null, "Missing subsequent events cannot leave an old green pad");
        }
        foreach (var e in fixture.GetProperty("blades").EnumerateArray())
        {
            using var m = Module("A12Thanatos.A12Thanatos"); var c = (GenericAOEs)Component(m, "CrepusculeBlade");
            var origin = Pos(e.GetProperty("origin")); m.PrimaryActor.PosRot = new(origin.X, 0, origin.Z, e.GetProperty("rotation").GetSingle());
            var cast = new ActorCastInfo { Action = new(ActionType.Spell, 762), Rotation = new(e.GetProperty("castRotation").GetSingle()), Location = new(e.GetProperty("castPosition")[0].GetSingle(), 0, e.GetProperty("castPosition")[1].GetSingle()), TotalTime = 3 };
            m.PrimaryActor.CastInfo = cast; c.OnCastStarted(m.PrimaryActor, cast);
            var aoe = c.ActiveAOEs(0, m.PrimaryActor).ToArray().Single();
            foreach (var hit in e.GetProperty("hits").EnumerateArray()) Check(aoe.Check(Pos(hit)), "Every recorded cleave victim falls inside predicted cone");
            Check(!aoe.Check(origin - m.PrimaryActor.Rotation.ToDirection() * 5f), "Behind Thanatos is outside the cleave");
            c.OnCastFinished(m.PrimaryActor, cast); Check(c.ActiveAOEs(0, m.PrimaryActor).IsEmpty, "Cleave clears on cast finish or interruption");
        }
        foreach (var seq in fixture.GetProperty("roulette").EnumerateArray())
        {
            using var m = Module("A31AngraMainyu.A31AngraMainyu"); var c = Component(m, "Roulette");
            foreach (var e in seq.GetProperty("events").EnumerateArray())
            {
                m.WorldState.Frame.Timestamp = e.GetProperty("at").GetDateTime(); var a = e.GetProperty("a");
                var actor = Actor(a.GetProperty("id").GetUInt64(), a.GetProperty("oid").GetUInt32(), Pos(a.GetProperty("p")));
                if (e.GetProperty("kind").GetString() == "estate") c.OnActorEState(actor, e.GetProperty("value").GetUInt16());
                else
                {
                    var hints = new BossComponent.GlobalHints(); c.AddGlobalHints(m.PrimaryActor, hints);
                    Check(hints.Any(h => h.Contains("Roulette stopped")), "Roulette warning is present before each recorded Death");
                    c.OnEventCast(actor, Event(3279, default)); hints.Clear(); c.AddGlobalHints(m.PrimaryActor, hints);
                    Check(hints.Count == 0, "Roulette warning clears at resolution");
                }
            }
        }
        using (var m = Module("PharosSiriusHard.Progenitor"))
        {
            Check(m.PrimaryActor.OID == 0x1447, "Pharos activates from Progenitrix, before the second boss");
            var second = Actor(2, 0x1448, m.Center); m.Enemies(0x1448).Add(second); m.PrimaryActor.IsDead = true;
            Check(m.GetDefaultTarget(0) == second, "Target selection continues after Progenitrix dies");
        }
        Console.WriteLine($"{count} four-encounter production checks passed");
    }
}
