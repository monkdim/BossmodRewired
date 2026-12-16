// This legacy harness verifies the beta-OFF path. Tests/M12Readability loads the
// actual production assembly for beta behavior, safety checks and replay coverage.
namespace BossMod;
interface IM12PersonalGuide { WPos? PersonalDestination(int slot, Actor actor); }
static class M12Readability
{
    public static bool Enabled => false;
    public static bool Clear(BossModule m, int slot, Actor a, WPos p) => m.Bounds.Contains(p-m.Center);
    public static bool DirectRouteClear(BossModule m, int slot, Actor a, WPos p) => Clear(m,slot,a,p);
    public static void Draw(BossModule m, int slot, Actor a, WPos? p, string label = "YOUR SPOT", bool hold = true, bool prominent = false, bool blocked = false) { if (p is {} point) m.Arena.ZoneCircleOutline(point, .8f, Colors.Safe); }
    public static void Show(BossModule m, int slot, Actor a, TextHints h, string now, string? next = null, WPos? destination = null) => throw new InvalidOperationException("Legacy test unexpectedly entered beta path");
}
partial class WorldState { public DateTime CurrentTime => Now; }
partial class Arena
{
    public void DestinationPointer(WPos point, string label, uint color) => throw new InvalidOperationException("Legacy test unexpectedly drew a beta pointer");
}
static class ReadabilityCompatibility
{
    public static void SetGuidance(this TextHints hints, string now, string? next, bool risk = false, int priority = 0) => throw new InvalidOperationException("Legacy test unexpectedly entered beta path");
    public static bool InCircleCone(this WPos p, WPos origin, float radius, Angle angle, Angle halfAngle)
    {
        var delta = p - origin; var dir = angle.ToDirection(); var length = MathF.Sqrt(delta.X * delta.X + delta.Z * delta.Z);
        return length <= radius && length > 0 && (delta.X * dir.X + delta.Z * dir.Z) / length >= MathF.Cos(halfAngle.Rad);
    }
}
