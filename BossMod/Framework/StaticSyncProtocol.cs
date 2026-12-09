using System.Security.Cryptography;
using System.Text.Json;

namespace BossMod;

public sealed record StaticRole(string Player, int Role);
public sealed record StaticPlan(int Protocol, string Build, StaticRole[] Roles, Dictionary<string, JsonElement> Settings);
public sealed record StaticPeer(string Player, bool Owner);
public sealed record StaticEnvelope(string Type, int Protocol = 1, long Revision = 0, StaticPlan? Plan = null, string? Error = null, string? OwnerKey = null, StaticPeer[]? Members = null);

public static class StaticSyncProtocol
{
    public const int Version = 1;
    public const int MaxMessage = 65536;
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static string Build => typeof(StaticSyncProtocol).Assembly.GetName().Version?.ToString() ?? "unknown";
    public static string NewKey(int bytes = 32) => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(bytes));
    public static bool IsHex(string? value, int length) => value != null && value.Length == length && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    // Party order differs between clients. Room-specific fingerprints map roles without transmitting names or raw content IDs.
    public static string PlayerKey(string roomKey, ulong contentID)
        => Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(roomKey), Encoding.UTF8.GetBytes(contentID.ToString(System.Globalization.CultureInfo.InvariantCulture))));
    public static bool Valid(StaticPlan plan)
        => plan.Protocol == Version && plan.Build == Build && plan.Roles is { Length: <= 8 } && plan.Settings is { Count: <= 128 }
        && plan.Roles.All(r => r != null && IsHex(r.Player, 64) && r.Role is >= 0 and < 8)
        && plan.Roles.Select(r => r.Player).Distinct().Count() == plan.Roles.Length
        && plan.Roles.Select(r => r.Role).Distinct().Count() == plan.Roles.Length;
}
