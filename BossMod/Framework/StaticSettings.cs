using System.Text.Json;
using BossMod.Dawntrail.Savage.M12S2Lindwurm;
using BossMod.Dawntrail.Ultimate.FRU;
using BossMod.Shadowbringers.Ultimate.TEA;

namespace BossMod;

public static class StaticSettings
{
    // Explicit allowlist: a remote leader can never enable AI, upload data, change opacity, or overwrite credentials.
    private static readonly Dictionary<Type, string[]> Allowed = new()
    {
        [typeof(M12S2LindwurmConfig)] = ["Rep1Strategy", "Rep2Strategy", "Rep3Roles", "IdyllicDreamAdjustToMistakes"],
        [typeof(FRUConfig)] = ["P1FixedTethers", "NaurDarkestDanceOT", "NaurSomberDanceOT", "NaurAkhMornSolo", "NaurAkhMornFirstSoloOT",
            "P1BoundOfFaithAssignment", "P1FallOfFaithAssignment", "P1FallOfFaithEW", "P1ExplosionsAssignment", "P1ExplosionsPriorityFill", "P1ExplosionsTankbusterCheese",
            "P2DiamondDustCardinals", "P2DiamondDustSupportsCCW", "P2DiamondDustDDCCW", "P2DiamondDustKnockbacks", "P2LightRampantAssignment",
            "P3UltimateRelativityAssignment", "P3ApocalypseAssignments", "P3ApocalypseUptime", "P3ApocalypseStaticSpreads", "P4NaurDarklit", "P4DarklitDragonsongAssignments", "P4CrystallizeTimeAssignments"],
        [typeof(TEAConfig)] = ["P1DollAssignments", "P2IntermissionHints", "P2NisiPairs"]
    };
    public static Dictionary<string, JsonElement> Capture(ConfigRoot root)
    {
        var result = new Dictionary<string, JsonElement>();
        var options = Serialization.BuildSerializationOptions();
        foreach (var (type, names) in Allowed)
            foreach (var name in names)
            {
                var field = GeneratedConfigMetadata.Get(type).FieldsByName[name];
                result[type.FullName + "/" + name] = JsonSerializer.SerializeToElement(field.Getter(root._nodes[type]), field.FieldType, options);
            }
        return result;
    }
    internal static List<(ConfigNode Node, ConfigFieldMetadata Field, object Value)>? Decode(ConfigRoot root, Dictionary<string, JsonElement> settings)
    {
        if (settings.Count != Allowed.Sum(kv => kv.Value.Length)) return null;
        var result = new List<(ConfigNode, ConfigFieldMetadata, object)>();
        try
        {
            foreach (var (type, names) in Allowed)
                foreach (var name in names)
                {
                    if (!settings.TryGetValue(type.FullName + "/" + name, out var json)) return null;
                    var field = GeneratedConfigMetadata.Get(type).FieldsByName[name];
                    var value = json.Deserialize(field.FieldType, Serialization.BuildSerializationOptions());
                    if (value == null || field.FieldType.IsEnum && !Enum.IsDefined(field.FieldType, value)) return null;
                    if (value is GroupAssignment group && (group.Assignments is not { Length: 8 } || group.Assignments.Any(a => a is < 0 or >= 8) || !group.Validate())) return null;
                    if (value is Replication3Role[] roles && (roles.Length != 8 || roles.Distinct().Count() != 8 || roles.Any(r => !Enum.IsDefined(r)))) return null;
                    result.Add((root._nodes[type], field, value));
                }
        }
        catch (Exception e) when (e is JsonException or ArgumentException or IndexOutOfRangeException) { return null; }
        return result;
    }
    public static bool MatchesParty(StaticPlan plan, PartyState party, string memberKey)
    {
        var ids = party.Members.Take(8).Where(m => m.IsValid()).Select(m => m.ContentId).ToArray();
        return ids.Length > 0 && ids.All(id => id != 0) && ids.Length == plan.Roles.Length
            && ids.All(id => plan.Roles.Any(r => r.Player == StaticSyncProtocol.PlayerKey(memberKey, id)));
    }
    public static bool Apply(ConfigRoot root, StaticPlan plan, PartyState party, string memberKey)
    {
        if (!StaticSyncProtocol.Valid(plan) || !MatchesParty(plan, party, memberKey) || Decode(root, plan.Settings) is not { } decoded) return false;
        var assignments = new Dictionary<ulong, PartyRolesConfig.Assignment>();
        foreach (var m in party.Members.Take(8).Where(m => m.IsValid()))
            assignments[m.ContentId] = (PartyRolesConfig.Assignment)plan.Roles.Single(r => r.Player == StaticSyncProtocol.PlayerKey(memberKey, m.ContentId)).Role;
        foreach (var (node, field, value) in decoded) node.SetStaticOverride(field, value);
        var roles = root.Get<PartyRolesConfig>();
        roles.SetStaticOverride(GeneratedConfigMetadata.Get(roles).FieldsByName[nameof(PartyRolesConfig.Assignments)], assignments);
        return true;
    }
    public static void Restore(ConfigRoot root)
    {
        foreach (var node in root._nodes.Values) node.ClearStaticOverrides();
    }
}
