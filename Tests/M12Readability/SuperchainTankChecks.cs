using BossMod;
using P2 = BossMod.Dawntrail.Savage.M12S2Lindwurm;

static class SuperchainTankChecks
{
    sealed class Module(WorldState ws) : BossModule(ws, Tests.Actor(10000, new(100, 100)), new(100, 100), new ArenaBoundsSquare(20));
    public static void Run()
    {
        var ws = Tests.World(); using var m = new Module(ws);
        BossComponent Create(string name) => (BossComponent)Activator.CreateInstance(typeof(P2.M12S2TheLindwurm).Assembly.GetType("BossMod.Dawntrail.Savage.M12S2Lindwurm." + name)!, [m])!;
        var mana = Create("ManaSphere"); var guide = Create("SuperchainGuidance"); m.Components.Add(mana); m.Components.Add(guide);
        var alpha = ws.Party[0]!; var beta = ws.Party[1]!;
        ws.Execute(new ActorState.OpStatus(alpha.InstanceID, 0, new ActorStatus((uint)P2.SID.MutationA, 0, ws.FutureTime(15), 0)));
        ws.Execute(new ActorState.OpStatus(beta.InstanceID, 0, new ActorStatus((uint)P2.SID.MutationB, 0, ws.FutureTime(15), 0)));
        BossModule.WindowConfig.M12SBetaGuidance = true;
        m.PrimaryActor.TargetID = alpha.InstanceID;
        BossComponent.TextHints hints = []; guide.AddHints(1, beta, hints);
        Tests.Check(hints.GuidanceNow!.Contains("PROVOKE NOW"), "Beta tank is told to provoke when alpha tank holds boss");
        m.PrimaryActor.TargetID = beta.InstanceID; hints = []; guide.AddHints(0, alpha, hints);
        Tests.Check(hints.GuidanceNow!.Contains("SHIRK"), "Alpha tank shirks after the boss switches");
        guide.OnEventCast(alpha, new ActorCastEvent(ActionID.MakeSpell((P2.AID)7537), beta.InstanceID, 0, 1, default, 1, 1, default));
        hints = []; guide.AddHints(0, alpha, hints);
        Tests.Check(hints.GuidanceNow?.Contains("SHIRK") != true, "Successful shirk stops repeated shirk instructions");
        var candy = new ActorCastEvent(ActionID.MakeSpell(P2.AID.BloodyBurst), beta.InstanceID, 0, 8, default, 2, 2, default);
        candy.Targets.Add(new(beta.InstanceID, default)); mana.OnEventCast(m.PrimaryActor, candy);
        hints = []; guide.AddHints(1, beta, hints);
        Tests.Check(hints.GuidanceNext?.Contains("do not touch another object") == true, "Candy completion stays visible while later dodge instructions change");
        BossModule.WindowConfig.M12SBetaGuidance = false;
    }
}
