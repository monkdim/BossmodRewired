using BossMod;
using BossMod.Components;
using System.Collections;

static class Checks
{
    static int count;
    static void Check(bool ok, string message) { ++count; if (!ok) throw new Exception(message); }
    static object? Value(object o, string name) => o.GetType().GetField(name)?.GetValue(o) ?? o.GetType().GetProperty(name)?.GetValue(o);
    static Actor Actor(ulong id, uint oid, WPos p, Class job = Class.WHM) => new(id, oid, 0, 0, "", 0, ActorType.Player, job, 100, new(p.X, 0, p.Z, 0));
    static ActorCastEvent Event(uint action, WPos pos, ulong target = 0, Angle angle = default, uint sequence = 0) => new(new(ActionType.Spell, action), target, 0, 0, new(pos.X, 0, pos.Z), sequence, 0, angle);
    sealed class TestModule(WorldState ws, Actor boss) : BossModule(ws, boss, new(100, 100), new ArenaBoundsSquare(20));
    sealed class Case : IDisposable
    {
        public readonly TestModule Module;
        public readonly BossComponent Mana, Guide, Stack;
        public readonly GenericAOEs Replay;
        public readonly Actor[] Party = new Actor[8];
        public readonly List<Actor> Orbs = [];
        public readonly Dictionary<ulong, (int side, int shape, int order)> Expected = [];
        public Case()
        {
            var ws = new WorldState(TimeSpan.TicksPerSecond, "Superchain checks"); ws.Frame.Timestamp = new(2026, 12, 2);
            Module = new(ws, Actor(10000, 0, new(100, 100)));
            BossComponent Add(string name) { var c = (BossComponent)Activator.CreateInstance(typeof(BossModule).Assembly.GetType("BossMod.Dawntrail.Savage.M12S2Lindwurm." + name)!, Module)!; Module.Components.Add(c); return c; }
            Mana = Add("ManaSphere"); Guide = Add("SuperchainGuidance"); Replay = (GenericAOEs)Add("BloodWakeningReplay"); Stack = Add("Netherworld");
            Class[] jobs = [Class.PLD, Class.DRK, Class.WHM, Class.SCH, Class.SAM, Class.DRG, Class.BRD, Class.PCT];
            for (var i = 0; i < 8; ++i)
            {
                var a = Actor((ulong)i + 1, 0, new(100, 100), jobs[i]);
                ws.Execute(new ActorState.OpCreate(a.InstanceID, 0, 0, 0, "", 0, ActorType.Player, a.Class, 100, a.PosRot, .5f, new(100, 100, 0, 0, 0), true, false, 0, 0, 0));
                ws.Execute(new PartyState.OpModify(i, new((ulong)i + 1, a.InstanceID, false))); Party[i] = ws.Actors.Find(a.InstanceID)!;
            }
        }
        public void Status(int slot, uint id) { var pc = Party[slot]; pc.Statuses[0] = new(id, 0, DateTime.MaxValue, 0); var status = pc.Statuses[0]; Mana.OnStatusGain(pc, ref status); }
        public void Layout(int closeSide, bool waterFirst)
        {
            // Blue/purple together or green/orange together are the two recorded pair patterns.
            for (var side = 0; side < 2; ++side)
                for (var shape = 0; shape < 4; ++shape)
                {
                    var matching = waterFirst ? shape is 0 or 2 : shape is 1 or 3;
                    var near = side == closeSide && matching;
                    var holeX = side == 0 ? 90f : 110f;
                    var p = new WPos(holeX + (shape % 2 == 0 ? -3f : 3f), 100 + (shape < 2 ? -1 : 1) * (near ? 5 : 12));
                    var a = Actor((ulong)(100 + side * 4 + shape), (uint)(19206 + shape), p);
                    // OID enum order is blue, green, purple, orange.
                    Orbs.Add(a); Expected[a.InstanceID] = (side, shape, side == closeSide && !matching ? 1 : 0);
                    Mana.OnEventCast(a, Event(46333, p));
                    Mana.OnEventCast(a, Event(46333, p));
                }
            Check(((IEnumerable)Value(Mana, "AllSpheres")!).Cast<object>().Count() == 8, "Duplicate sphere spawn is ignored");
            Check((bool)Value(Mana, "LayoutReady")!, "Mirrored complete pattern recognized");
        }
        public (WPos? point, string instruction, string stage) Plan(int slot)
        {
            var p = Guide.GetType().GetMethod("GetPlan")!.Invoke(Guide, [slot, Party[slot]])!;
            return (Value(p, "Position") as WPos?, (string?)Value(p, "Instruction") ?? "", (string?)Value(p, "Stage") ?? "");
        }
        public Actor PopActor(int slot) => (Actor)Value(Mana.GetType().GetMethod("PopTarget")!.Invoke(Mana, [Party[slot]])!, "Actor")!;
        public void Pop(Actor orb, uint sequence = 0)
        {
            Party[0].PosRot.X = orb.Position.X; Party[0].PosRot.Z = orb.Position.Z;
            Mana.OnEventCast(Module.PrimaryActor, Event(46334, default, Party[0].InstanceID, sequence: sequence));
        }
        public void Start() => Replay.OnCastStarted(Module.PrimaryActor, new() { Action = new(ActionType.Spell, 46336), TotalTime = 3 });
        public GenericAOEs.AOEInstance[] AOEs() => Replay.ActiveAOEs(0, Party[0]).ToArray();
        public void Resolve(int order)
        {
            foreach (var orb in Orbs.AsEnumerable().Reverse())
            {
                var expected = Expected[orb.InstanceID]; if (expected.order != order) continue;
                var origin = new WPos(expected.side == 0 ? 90 : 110, 100);
                var helper = Actor(20000, 0, origin);
                float[] angles = expected.shape switch { 2 => [180, 0], 3 => [270, 90], _ => [0] };
                foreach (var degrees in angles)
                {
                    var before = AOEs();
                    Check(before.Any(a => a.Origin == origin && (expected.shape switch { 0 => a.Shape is AOEShapeCircle, 1 => a.Shape is AOEShapeDonut, _ => a.Shape is AOEShapeCone && MathF.Abs((a.Rotation - degrees.Degrees()).Normalized().Rad) < .01 })), "Actual expected attack is visible before its resolution, independent of packet order");
                    Replay.OnEventCast(helper, Event((uint)(46337 + expected.shape), origin, angle: degrees.Degrees()));
                }
            }
        }
        public void Dispose() => Module.Dispose();
    }
    public static void Run()
    {
        Service.Config.Initialize();
        IdyllicFirstWave();
        for (var close = 0; close < 2; ++close)
            foreach (var water in new[] { false, true })
                for (var betaParity = 0; betaParity < 2; ++betaParity)
                    foreach (var far in new[] { false, true })
                    {
                        using var c = new Case();
                        Check(c.Plan(0).point == null, "Unknown debuff never invents a personal marker");
                        for (var i = 0; i < 8; ++i) c.Status(i, i % 2 == betaParity ? 4771u : 4769u);
                        c.Layout(close, water);
                        var popActors = new HashSet<Actor>();
                        for (var i = 0; i < 8; ++i)
                        {
                            var p = c.Plan(i);
                            if (i % 2 != betaParity) Check(p.stage == "wait" && p.point == new WPos(100, 100), "Alpha waits mid");
                            else
                            {
                                var orb = c.PopActor(i); popActors.Add(orb);
                                Check(p.stage == "pop" && p.point == orb.Position, "Personal marker follows assigned moving orb");
                                Check((orb.Position.X < 100 ? 0 : 1) != close && (orb.Position.Z < 100) == (i < 2), "Tank north, all other beta players south, on all-far side");
                                orb.PosRot.Z += 1; Check(c.Plan(i).point == orb.Position, "Pop marker tracks live orb movement"); orb.PosRot.Z -= 1;
                            }
                        }
                        Check(popActors.Count == 2, "Party is assigned exactly two pop targets");
                        foreach (var orb in popActors) { c.Pop(orb, 1); c.Pop(orb, 0); var e = c.Expected[orb.InstanceID]; c.Expected[orb.InstanceID] = (e.side, e.shape, 1); }
                        for (var i = 0; i < 8; ++i) c.Status(i, i % 2 == betaParity ? 4769u : 4771u);
                        c.Start();
                        var firstSide = water ? 1 - close : close;
                        for (var wave = 0; wave < 2; ++wave)
                        {
                            for (var i = 0; i < 8; ++i)
                            {
                                var plan = c.Plan(i); var side = wave == 0 ? firstSide : 1 - firstSide;
                                Check(plan.stage == "dodge" && plan.point == new WPos(side == 0 ? 90 : 110, i < 2 ? 96.5f : 103.5f), "All eight roles receive the independently expected first/second pocket");
                                Check(c.AOEs().All(a => !a.Check(plan.point!.Value)), "Dodge pocket is outside every simultaneous attack");
                            }
                            c.Resolve(wave);
                        }
                        Check((bool)Value(c.Replay, "Complete")! && c.AOEs().Length == 0, "All resolved attacks clear");
                        c.Stack.OnCastStarted(c.Module.PrimaryActor, new() { Action = new(ActionType.Spell, far ? 46380u : 46379u), TotalTime = 4.3f });
                        WPos? betaSpot = null, alphaSpot = null;
                        for (var i = 0; i < 8; ++i)
                        {
                            var plan = c.Plan(i); var nowBeta = i % 2 != betaParity;
                            Check(plan.stage == "stack" && plan.instruction.Contains(nowBeta ? "Beta now" : "Alpha now"), "Near/far instructions use swapped live debuff");
                            if (nowBeta) betaSpot = plan.point; else alphaSpot = plan.point;
                            c.Party[i].PosRot.X = plan.point!.Value.X; c.Party[i].PosRot.Z = plan.point.Value.Z;
                        }
                        Check((betaSpot!.Value - alphaSpot!.Value).Length() > 6, "Avoid group is outside stack radius");
                        Check(((betaSpot.Value - c.Module.PrimaryActor.Position).Length() > (alphaSpot.Value - c.Module.PrimaryActor.Position).Length()) == far, "Correct debuff group baits closest/farthest");
                        c.Stack.Update(); var stacks = ((UniformStackSpread)c.Stack).Stacks;
                        Check(stacks.Count == 1 && stacks[0].Target.FindStatus(4771) != null, "Actual stack component targets beta at the suggested positions");
                        c.Party[0].IsDead = true; Check(c.Plan(0).point == null, "No personal marker while dead");
                    }
        using (var c = new Case())
        {
            for (var i = 0; i < 8; ++i) c.Status(i, i % 2 == 0 ? 4771u : 4769u);
            c.Layout(0, true);
            var blue = c.Orbs.Single(a => c.Expected[a.InstanceID] is (1, 0, _));
            var green = c.Orbs.Single(a => c.Expected[a.InstanceID] is (1, 1, _));
            blue.PosRot.X = 110; blue.PosRot.Z = 100; green.PosRot.X = 114.835f; green.PosRot.Z = 100;
            c.Pop(blue); var spheres = ((IEnumerable)Value(c.Mana, "AllSpheres")!).Cast<object>().ToArray();
            Check((bool)Value(spheres.Single(s => ReferenceEquals(Value(s, "Actor"), blue)), "Popped")!, "Contacted orb is delayed");
            Check(!(bool)Value(spheres.Single(s => ReferenceEquals(Value(s, "Actor"), green)), "Popped")!, "Recorded 4.835y bystander is not delayed");
            var delayed = c.Orbs.Single(a => c.Expected[a.InstanceID] is (0, 3, 1));
            c.Pop(delayed); c.Pop(delayed); var delayedSphere = spheres.Single(s => ReferenceEquals(Value(s, "Actor"), delayed));
            Check((int)Value(delayedSphere, "Order")! == 2, "Naturally late orb plus contact creates third wave; repeated contact does not add another");
            var e = c.Expected[blue.InstanceID]; c.Expected[blue.InstanceID] = (e.side, e.shape, 1);
            e = c.Expected[delayed.InstanceID]; c.Expected[delayed.InstanceID] = (e.side, e.shape, 2);
            c.Start(); c.Resolve(0); c.Resolve(1);
            Check((bool)Value(c.Replay, "SecondWaveResolved")! && !(bool)Value(c.Replay, "Complete")!, "Normal two-wave state can advance without clearing late hazards");
            c.Module.WorldState.Frame.Timestamp = c.Module.WorldState.FutureTime(30);
            Check(c.AOEs().Length == 2, "Late cones survive elapsed time until actual attack"); c.Resolve(2);
            Check((bool)Value(c.Replay, "Complete")!, "Late attacks clear individually on actual resolution");
        }
        using (var c = new Case())
        {
            c.Status(0, 4771);
            c.Stack.OnCastStarted(c.Module.PrimaryActor, new() { Action = new(ActionType.Spell, 46379), TotalTime = 4.3f });
            Check(c.Plan(0).point == null && c.Plan(0).stage == "uncertain", "Missing orb sequence cannot invent a safe final stack marker");
        }
        using (var c = new Case())
        {
            c.Status(0, 4771); c.Layout(1, true);
            c.Mana.OnEventCast(c.Module.PrimaryActor, Event(46334, default, 999999));
            Check(c.Plan(0).point == null && c.Plan(0).stage == "uncertain", "Unknown pop suppresses green guidance");
        }
        using (var c = new Case())
        {
            c.Status(0, 4771); c.Layout(0, true);
            var target = c.PopActor(0);
            c.Mana.OnEventCast(target, Event(46335, default));
            Check(c.Plan(0).point == null && c.Plan(0).stage == "missed", "Absorbed target is never chased");
            c.Status(0, 4769); c.Start();
            Check(c.Plan(0).point == null && c.Plan(0).stage == "uncertain", "Unpopped water/donut overlap produces no invented safe pocket");
        }
        using (var c = new Case())
        {
            c.Status(0, 4771); c.Layout(0, true);
            var targets = c.Orbs.Where(a => c.Expected[a.InstanceID] is (1, 0 or 2, _)).ToArray();
            c.Pop(targets[0], 99); c.Pop(targets[1], 99);
            var spheres = ((IEnumerable)Value(c.Mana, "AllSpheres")!).Cast<object>().ToArray();
            Check(!(bool)Value(spheres.Single(s => ReferenceEquals(Value(s, "Actor"), targets[1])), "Popped")!, "Duplicate damage packet cannot delay a different orb after movement");
            var settings = Service.Config._nodes.Single(n => n.Key.Name == "M12S2LindwurmConfig").Value;
            var enabled = settings.GetType().GetField("SuperchainPersonalGuidance")!;
            enabled.SetValue(settings, false); Check(c.Plan(0).point == null, "Personal guidance opt-out works"); enabled.SetValue(settings, true);
            c.Module.Components.Clear(); Check(c.Plan(0).point == null, "Cleared mechanic leaves no stale marker");
        }
        using (var c = new Case())
        {
            c.Status(0, 4771); c.Layout(0, false);
            foreach (var orb in c.Orbs) orb.PosRot.X = 1000;
            var orange = c.Orbs.Single(a => c.Expected[a.InstanceID] is (1, 3, _));
            var purple = c.Orbs.Single(a => c.Expected[a.InstanceID] is (1, 2, _));
            orange.PosRot.X = 114.43875f; orange.PosRot.Z = 90.41504f;
            purple.PosRot.X = 105.52607f; purple.PosRot.Z = 90.45632f;
            c.Party[0].PosRot.X = 112.41157f; c.Party[0].PosRot.Z = 93.04106f;
            // Same server event 33708, recording 593a26cb: 3.317y vs 2.999y in the other view.
            c.Mana.OnEventCast(c.Module.PrimaryActor, Event(46334, default, c.Party[0].InstanceID));
            var spheres = ((IEnumerable)Value(c.Mana, "AllSpheres")!).Cast<object>().ToArray();
            Check((bool)Value(c.Mana, "PopReliable")! && (bool)Value(spheres.Single(s => ReferenceEquals(Value(s, "Actor"), orange)), "Popped")!, "Cross-client position delay still identifies the uniquely nearest contacted orb");
            Check(!(bool)Value(spheres.Single(s => ReferenceEquals(Value(s, "Actor"), purple)), "Popped")!, "Position tolerance never delays a second orb");
        }
        Console.WriteLine($"{count} production Superchain/Idyllic checks passed");
    }

    static void IdyllicFirstWave()
    {
        using var c = new Case();
        var component = (GenericAOEs)Activator.CreateInstance(typeof(BossModule).Assembly.GetType("BossMod.Dawntrail.Savage.M12S2Lindwurm.IdyllicDreamPowerGusherSnakingKick")!, c.Module)!;
        (WPos p, float degrees, bool cone)[] shapes = [(new(100, 100), 0, false), (new(100, 88), 0, true), (new(100, 88), 180, true), (new(100, 112), 90, true), (new(100, 112), 270, true)];
        foreach (var (p, degrees, cone) in shapes)
            component.OnCastStarted(c.Module.PrimaryActor, new() { Action = new(ActionType.Spell, cone ? 46354u : 46353u), TotalTime = 4.7f, Location = new(p.X, 0, p.Z), Rotation = degrees.Degrees() });
        component.GetType().GetField("Visible")!.SetValue(component, true);
        GenericAOEs.AOEInstance[] AOEs() => component.ActiveAOEs(0, c.Party[0]).ToArray();
        Check(AOEs().Length == 5, "Idyllic preserves all four cones and the circle");
        Check(AOEs().All(a => (a.Activation - c.Module.WorldState.CurrentTime).TotalSeconds is > 34 and < 34.4), "Idyllic first attack is about 34 seconds after the five-second preview begins, not 29 seconds");
        for (var i = 0; i < shapes.Length; ++i)
        {
            var (p, degrees, cone) = shapes[i]; var helper = Actor(500, 0, p); var spell = Event(cone ? 46358u : 48789u, p, angle: degrees.Degrees());
            component.OnEventCast(helper, spell);
            Check(AOEs().Length == shapes.Length - i - 1, "Idyllic first-wave warning clears only for the resolved shape");
            component.OnEventCast(helper, spell);
            Check(AOEs().Length == shapes.Length - i - 1, "Duplicate Idyllic impact cannot clear another warning");
        }
        component.GetType().GetMethod("Reset")!.Invoke(component, null);
        component.GetType().GetField("Visible")!.SetValue(component, true);
        Check(AOEs().Length == 5, "Original Idyllic layout remains available for the later replay");
    }
}
