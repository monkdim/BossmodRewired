// Beta behavior is exercised against the production DLL in Tests/M12Readability.
namespace BossMod;
static class M12Readability { public static bool Enabled => false; }
static class ReadabilityCompatibility
{
    public static void SetGuidance(this TextHints hints, string now, string? next, bool risk = false, int priority = 0) => throw new InvalidOperationException("Legacy test unexpectedly entered beta path");
}
