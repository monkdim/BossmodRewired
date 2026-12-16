using System.Runtime.Loader;
using System.Text.Json;
using BossMod;
using Slot = BossMod.PartyRolesConfig.Assignment;

AssemblyLoadContext.Default.Resolving += (ctx, n) =>
{
    var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher", "addon", "Hooks", "dev", n.Name + ".dll");
    return File.Exists(p) ? ctx.LoadFromAssemblyPath(p) : null;
};
if (args.Length != 1) throw new ArgumentException("Supply the local game sqpack directory.");
Service.Config.Initialize();
using var game = Service.LuminaGameData = new Lumina.GameData(args[0]);
var count = 0;
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    ++count;
}
Class[] jobs = [Class.PLD, Class.WAR, Class.WHM, Class.SGE, Class.MNK, Class.SAM, Class.SMN, Class.DNC];
WorldState Party(Class[] classes, int offset = 0)
{
    var ws = new WorldState(TimeSpan.TicksPerSecond, "role fixture");
    for (var i = 0; i < classes.Length; ++i)
    {
        var id = (ulong)(offset + i + 1);
        ws.Execute(new ActorState.OpCreate(id, 0, i, 0, "", 0, ActorType.Player, classes[i], 100, default, .5f, default, true, false, 0, 0, 0));
        ws.Execute(new PartyState.OpModify(i, new(id, id, false)));
    }
    return ws;
}

var cfg = Service.Config.Get<PartyRolesConfig>();
Check(!cfg.AlwaysAssignEightPlayerDuties, "opt in");
for (int i = 0; i < 8; i++)
{
    var classes = jobs.ToArray();
    (classes[i], classes[0]) = (classes[0], classes[i]);
    var party = Party(classes).Party;
    foreach (var slot in Enum.GetValues<Slot>())
    {
        var settings = new PartyRolesConfig { PreferredAutoAssignedRole = slot };
        Check(settings.TryAssignFullParty(party), "valid party");
        Check(settings.SlotsPerAssignment(party).Length == 8, "unique slots");
        var family = (int slot) => slot < 2 ? 0 : slot < 4 ? 1 : 2;
        if (slot != Slot.Unassigned && family((int)slot) == family(i))
            Check(settings[1] == slot, "local preference " + slot);
        else Check(family((int)settings[1]) == family(i), "invalid preference ignored");
    }
}
foreach (var dps in new Class[][] { [Class.SMN, Class.DNC, Class.BLM, Class.RDM], [Class.MNK, Class.DRG, Class.NIN, Class.SAM] })
{
    var p = Party([.. jobs[..4], .. dps]).Party;
    Check(cfg.TryAssignFullParty(p) && cfg.AssignmentsPerSlot(p).Length == 8, "DPS flexibility");
}
Check(!cfg.TryAssignFullParty(Party(jobs[..7]).Party), "partial roster");
Check(!cfg.TryAssignFullParty(Party([Class.SMN, .. jobs[1..]]).Party), "missing tank");
cfg.Assignments.Clear();
cfg.AlwaysAssignEightPlayerDuties = true;
cfg.PreferredAutoAssignedRole = Slot.OT;
var world = Party(jobs);
Check(cfg.TryAssignFullParty(world.Party) && cfg[1] == Slot.OT, "original group");
var expected = cfg.AssignmentsPerSlot(world.Party);
for (int i = 1; i <= 11; i++) cfg.TryAssignFullParty(Party(jobs, 10*i).Party);
var opts = Serialization.BuildSerializationOptions();
using var stream = new MemoryStream();
using (var writer = new Utf8JsonWriter(stream)) cfg.Serialize(writer, opts);
var restored = new PartyRolesConfig();
restored.Deserialize(JsonDocument.Parse(stream.ToArray()).RootElement, opts);
Check(restored.AlwaysAssignEightPlayerDuties && restored.PreferredAutoAssignedRole == Slot.OT, "settings survive restart");
restored.Assignments.Clear();
Check(restored.TryAssignFullParty(world.Party) && restored.AssignmentsPerSlot(world.Party).SequenceEqual(expected), "restore returning group");
restored.TryAssignFullParty(Party(jobs, 140).Party);
Check(restored.RecentPartyLayouts.Count == 12, "bounded history");
var key = StaticSyncProtocol.NewKey();
var plan = new StaticPlan(StaticSyncProtocol.Version, StaticSyncProtocol.Build,
    Enumerable.Range(0,8).Select(i => new StaticRole(StaticSyncProtocol.PlayerKey(key, (ulong)i + 1), i)).ToArray(), StaticSettings.Capture(Service.Config));
Check(StaticSettings.Apply(Service.Config, plan, world.Party, key), "apply leader");
Check(!cfg.TryAssignFullParty(world.Party) && cfg[1] == Slot.MT, "leader wins");
StaticSettings.Restore(Service.Config);
Check(cfg[1] == Slot.OT, "leave static");
{
    cfg.AutoAssignOnDutyEnter = false;
    cfg.Assignments.Clear();
    using var manager = new PartyRolesManager(world);
    world.Execute(new WorldState.OpZoneChange(882, 700));
    manager.Update();
    Check(cfg.Assignments.Count == 0, "exclude alliance");
    world.Execute(new WorldState.OpZoneChange(1043, 15));
    manager.Update();
    Check(cfg.Assignments.Count == 0, "exclude four-player duty");
    world.Execute(new PartyState.OpModify(7, default));
    world.Execute(new WorldState.OpZoneChange(1327, 1075));
    manager.Update();
    Check(cfg.Assignments.Count == 0, "wait for last player");
    world.Execute(new PartyState.OpModify(7, new(8, 8, false)));
    manager.Update();
    Check(cfg[1] == Slot.OT && cfg.AssignmentsPerSlot(world.Party).Length == 8, "high-end auto assignment");
    world.Execute(new ActorState.OpCombat(2, true));
    cfg.PreferredAutoAssignedRole = Slot.MT;
    manager.Update();
    Check(cfg[1] == Slot.OT, "no changes during pull");
    world.Execute(new ActorState.OpCombat(2, false));
    manager.Update();
    Check(cfg[1] == Slot.MT && cfg[2] == Slot.OT, "apply after pull");
    (cfg.Assignments[3], cfg.Assignments[4]) = (cfg[4], cfg[3]);
    var manual = cfg[3];
    manager.Update();
    Check(cfg[3] == manual, "manual change sticks");
    world.Execute(new PartyState.OpModify(7, new(9, 8, false)));
    manager.Update();
    Check(cfg.AssignmentsPerSlot(world.Party).Length == 8 && cfg[9] != Slot.Unassigned, "replace one player");
}
Console.WriteLine($"{count} role checks passed");
