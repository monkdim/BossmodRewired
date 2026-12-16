using BossMod;
using System.Numerics;

static class DebriefChecks
{
    public static void Run()
    {
        var ws = Tests.World(); ws.CurrentZone = 1327;
        using var report = new WipeDebrief(ws);
        var first = ws.Party[0]!; first.Name = "Private Coaching Name";
        ws.Execute(new ActorState.OpCombat(first.InstanceID, true)); report.Update();
        var boss = Tests.Actor(9999, new(100, 100));
        ws.Execute(new ActorState.OpCreate(boss.InstanceID, 19202, 0, 0, "Boss", 0, ActorType.Enemy, Class.None, 100, boss.PosRot, 5, new(100000, 100000, 0, 0, 0), true, false, 0, 0, 0));
        // A known burst, then death. A second player dies without a hit and must remain unresolved.
        var hit = new ActorCastEvent(ActionID.MakeSpell(BossMod.Dawntrail.Savage.M12S2Lindwurm.AID.BloodyBurst), first.InstanceID, 0, 8, default, 1, 1, default);
        ActionEffects effects = default;
        unsafe { var e = new ActionEffect { Type = ActionEffectType.Damage, Value = 150 }; effects[0] = *(ulong*)&e; }
        hit.Targets.Add(new(first.InstanceID, effects));
        ws.Execute(new ActorState.OpCastEvent(boss.InstanceID, hit));
        ws.Execute(new ActorState.OpCastEvent(boss.InstanceID, hit)); // Duplicate sequence must not invent a second candy.
        ws.Frame.Timestamp = ws.FutureTime(.25);
        ws.Execute(new ActorState.OpDead(first.InstanceID, true));
        ws.Execute(new ActorState.OpDead(first.InstanceID, true));
        ws.Execute(new ActorState.OpDead(ws.Party[1]!.InstanceID, true));
        report.Finish();
        var pull = report.Pulls.Single();
        Tests.Check(pull.Deaths.Length == 2 && pull.Deaths[0].Timeline.Length == 1, "Deaths and damage hits are counted once");
        Tests.Check(pull.Deaths[0].Cause.Contains("Likely killing hit") && pull.Deaths[1].Cause.Contains("unresolved"), "Evidence-based cause is distinguished from an unknown cause");
        Tests.Check(!WipeDebrief.Json([pull]).Contains("Private Coaching Name") && !WipeDebrief.Text([pull]).Contains("Private Coaching Name"), "Shared JSON and report text omit names");
        Tests.Check(WipeDebrief.Json([pull], true).Contains("Private Coaching Name"), "Names are available only on explicit local export");
        Tests.Check(pull.Findings.Length == 0, "Repeated event packets do not invent repeat-contact blame");
        var firstPull = WipeDebrief.Summary(pull);
        Tests.Check(firstPull.Contains("Bloody Burst") && firstPull.Contains("Unknown cause") && !firstPull.Contains("HP") && !firstPull.Contains("Statuses"), "Copy only causes and unknowns by default");
        Tests.Check(!WipeDebrief.Details([pull]).Contains(first.Name) && WipeDebrief.Details([pull], true).Contains("recorded HP"), "Detailed evidence is still available and anonymous by default");
        var repeated = pull with { Deaths = [pull.Deaths[0] with { At = pull.Start.AddSeconds(66), ShortCause = "Heavy Slam" }, pull.Deaths[1] with { At = pull.Start.AddSeconds(2) }, pull.Deaths[0]], End = pull.Start.AddSeconds(68) };
        var lines = WipeDebrief.Summary(repeated, true).Split('\n');
        Tests.Check(lines.Length == 3 && lines[1].Contains("0:00 Bloody Burst, 1:06 Heavy Slam") && lines.Count(l => l.Contains(first.Name)) == 1, "Chronological comma-separated deaths, one line per player");
        Tests.Check(!WipeDebrief.Summary(repeated).Contains(first.Name) && WipeDebrief.Summary(repeated).Contains("P1 "), "Named summary cannot affect later anonymous copies");
        Tests.Check(WipeDebrief.Summary(pull with { Deaths = [] }).EndsWith("0 deaths"), "Empty pull stays short");
        ws.Execute(new ActorState.OpDead(first.InstanceID, false));
        report.Update();
        ws.Execute(new ActorState.OpCastEvent(boss.InstanceID, hit));
        var again = new ActorCastEvent(hit.Action, first.InstanceID, 0, 8, default, 2, 2, default); again.Targets.Add(new(first.InstanceID, effects));
        ws.Execute(new ActorState.OpCastEvent(boss.InstanceID, again));
        ws.Execute(new ActorState.OpDead(first.InstanceID, true));
        ws.Execute(new ActorState.OpDead(first.InstanceID, false));
        ws.Execute(new ActorState.OpDead(first.InstanceID, true));
        ws.Execute(new ActorState.OpDead(first.InstanceID, false));
        report.Finish();
        var candy = report.Pulls.Last();
        Tests.Check(candy.Deaths.Length == 2 && candy.Deaths[1].ShortCause == "Unknown cause", "Previous life cannot supply the next killing hit");
        Tests.Check(WipeDebrief.Summary(candy, true).Contains("Private Coaching Name") && WipeDebrief.Summary(candy).Contains("took candy #2"), "Name the repeat candy recipient only in named mode");
        Tests.Check(report.Pulls.Last().Findings.Single().Fact.Contains("#2"), "Distinct candy hits produce an observed repeat-contact finding");
        report.Update();
        for (var i = 4; i < 8; ++i)
            ws.Execute(new ActorState.OpStatus(ws.Party[i]!.InstanceID, 0, new ActorStatus(4761, 0, ws.FutureTime(1), 0)));
        ws.Party[3]!.Name = "Test Sage";
        var stack = new ActorCastEvent(ActionID.MakeSpell(BossMod.Dawntrail.Savage.M12SLindwurm.AID.FourthWallFusion0), first.InstanceID, 0, 8, default, 3, 3, default);
        foreach (var i in new[] { 0, 1, 2 }) stack.Targets.Add(new(ws.Party[i]!.InstanceID, effects));
        ws.Execute(new ActorState.OpCastEvent(boss.InstanceID, stack));
        ws.Execute(new ActorState.OpDead(first.InstanceID, true)); report.Finish();
        var missedStack = report.Pulls.Last();
        Tests.Check(missedStack.Findings.Single().Involved.Single().Slot == 3, "Four known eligible players allow identifying the missing Sage stack participant");
        Tests.Check(missedStack.Deaths.Single().Findings.Length == 1, "Stack death links back to the observed missing-participant finding");
        Tests.Check(WipeDebrief.Summary(missedStack, true).Contains("Test Sage") && WipeDebrief.Summary(missedStack).Contains("missed the Fourth Wall stack (3/4)") && !WipeDebrief.Summary(missedStack).Contains("Test Sage"), "Clear stack miss with names only when enabled");
        ws.Execute(new ActorState.OpDead(first.InstanceID, false));
        ws.Execute(new ActorState.OpDead(ws.Party[3]!.InstanceID, true));
        report.Update();
        ws.Execute(new ActorState.OpCastEvent(boss.InstanceID, stack));
        report.Finish();
        var shortStack = WipeDebrief.Summary(report.Pulls.Last(), true);
        Tests.Check(shortStack.Contains("already dead") && !shortStack.Contains("Test Sage"), "No blame for an already-dead player");
        ws.Execute(new ActorState.OpDead(ws.Party[3]!.InstanceID, false));
        for (var i = 4; i < 8; ++i) ws.Execute(new ActorState.OpStatus(ws.Party[i]!.InstanceID, 0, default));
        ws.Execute(new ActorState.OpDead(first.InstanceID, false));
        ws.Frame.Timestamp = ws.FutureTime(2); report.Update();
        var uncertain = new ActorCastEvent(stack.Action, first.InstanceID, 0, 8, default, 4, 4, default);
        uncertain.Targets.AddRange(stack.Targets); ws.Execute(new ActorState.OpCastEvent(boss.InstanceID, uncertain)); report.Finish();
        Tests.Check(report.Pulls.Last().Findings.Single().Fact.Contains("could not be verified"), "Missing assignment evidence never invents who should have stacked");
        var unknown = WipeDebrief.Summary(report.Pulls.Last(), true);
        Tests.Check(unknown.Contains("Fourth Wall stack short (3/4)") && !unknown.Contains("Test Sage") && !unknown.Contains(first.Name), "No blame for victims of a short stack when assignment is unknown");
    }
}
