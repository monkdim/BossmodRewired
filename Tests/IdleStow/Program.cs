using BossMod;

int checks = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
    ++checks;
}
var policy = new IdleStow();
bool Tick(bool auto = true, bool combat = true, bool drawn = true, float remaining = 1.6f, bool casting = false,
    float locked = 0, bool queued = false, bool weave = false, ulong player = 123, long time = 2000)
    => policy.TryStow(player, time, auto, combat, drawn, remaining, casting, locked, queued, weave);

foreach (var group in new[] { "Standard rotation (xan)|Melee", "Standard rotation (xan)|Tanks", "Standard rotation (xan)|Healers",
    "Standard rotation (xan)|Ranged", "Standard rotation (xan)|Casters", "Standard rotation (Akechi)|Healer",
    "Standard rotation (Akechi)|Tank", "Standard rotation (Akechi)|DPS", "Standard rotation (veyn)", "Standard rotation (xan)" })
    Check(IdleStow.StandardRotation(group), group);
foreach (var group in new[] { "PvP", "AI (xan)", "Utility (xan)", "Movement", "" })
    Check(!IdleStow.StandardRotation(group), group);

foreach (var gap in new[] { -1f, 0, .3f, .84f, .85f, 1.25f, 2.5f, float.NaN, float.PositiveInfinity })
    for (int flags = 0; flags < 128; ++flags)
    {
        bool Flag(int bit) => (flags & (1 << bit)) != 0;
        policy.Reset();
        policy.ActionStarted(123, true, 1000);
        var yes = Tick(Flag(0), Flag(1), Flag(2), gap, Flag(3), Flag(4) ? .2f : 0, Flag(5), Flag(6));
        Check(yes == (flags == 7 && float.IsFinite(gap) && gap >= .85f), "invalid automatic timing");
        Check(!Tick(remaining: gap, auto: Flag(0), combat: Flag(1), drawn: Flag(2), casting: Flag(3), locked: Flag(4) ? .2f : 0, queued: Flag(5), weave: Flag(6)), "no duplicate state requests");
    }
policy.Reset();
Check(!Tick(), "no stow from selecting a preset without using a GCD");
policy.ActionStarted(123, true, 1000);
Check(!Tick(casting: true) && !Tick(locked: .05f) && !Tick(weave: true), "cast, lock and planned weave win");
policy.ActionStarted(123, false, 1500);
Check(!Tick(queued: true) && Tick(), "one stow after the final weave");
Check(policy.HoldAutoStart, "automatic restart held");
for (int i = 0; i < 120; i++)
    Check(!Tick(drawn: i < 10, time: 2000 + i * 16) && policy.HoldAutoStart, "hold through state lag and queue window");
Check(!Tick(remaining: 0) && policy.HoldAutoStart, "no redraw when cooldown ends");
policy.ActionStarted(123, false, 4100);
Check(!policy.HoldAutoStart && !Tick(time: 4200), "next real action releases the hold without rearming");
policy.ActionStarted(123, true, 5000);
Check(Tick(time: 5900), "next GCD gets a fresh opportunity");
policy.Reset();
policy.Request();
Check(Tick(auto: false, combat: false, remaining: 0), "one-shot outside combat");
policy.Request();
Check(!Tick(auto: false, combat: false, remaining: 0, drawn: false) && policy.HoldAutoStart, "macro cannot draw");
policy.Reset();
policy.Request();
Check(!Tick(auto: false, casting: true) && !Tick(auto: false), "failed manual request isn't replayed");
policy.ActionStarted(123, true, 10);
Check(!Tick(player: 456) && !policy.HasState, "no stale requests across character changes");
policy.ActionStarted(123, true, 10);
Check(!Tick(time: 20000), "stale GCD discarded");
Console.WriteLine($"{checks} idle stow checks passed.");
