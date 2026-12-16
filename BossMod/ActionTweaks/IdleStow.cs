namespace BossMod;

// This can only request passive mode. The game owns drawing on the next action.
// A request means a player action actually started, not just a proposed or queued button.
internal sealed class IdleStow
{
    public const float MinimumGap = 0.85f;
    public static bool StandardRotation(string category) => category.StartsWith("Standard rotation", StringComparison.OrdinalIgnoreCase);

    private ulong _owner;
    private long _lastGCD;
    private bool _armed;
    public bool HoldAutoStart { get; private set; }
    public bool Pending { get; private set; }
    public bool HasState => _armed || Pending || HoldAutoStart;

    public void Request() => Pending = true;

    public void Reset()
    {
        _owner = 0;
        _armed = Pending = HoldAutoStart = false;
    }

    public void ActionStarted(ulong player, bool gcd, long now)
    {
        if (_owner != player) Reset();
        _owner = player;
        Pending = HoldAutoStart = false;
        // Weaves release the auto-attack hold, but can't rearm an already spent GCD.
        if (gcd)
        {
            _armed = true;
            _lastGCD = now;
        }
    }

    public bool TryStow(ulong player, long now, bool automatic, bool combat, bool drawn, float gcdRemaining,
        bool casting, float animationLock, bool queued, bool weave)
    {
        if (player == 0 || _owner != 0 && _owner != player)
        {
            Reset();
            return false;
        }
        _owner = player;
        var manual = Pending;
        Pending = false; // don't replay a hotbar press later after timing or targets have changed
        if (!automatic || !combat || now - _lastGCD > 10000 || !float.IsFinite(gcdRemaining) || gcdRemaining < MinimumGap)
            _armed = false;
        if (!manual && !_armed) return false;
        if (casting || !float.IsFinite(animationLock) || animationLock > 0 || queued || weave) return false;
        if (gcdRemaining is > 0 and < MinimumGap || !float.IsFinite(gcdRemaining)) return false;
        // If we're already passive, respect that state without sending another request.
        _armed = false;
        HoldAutoStart = true;
        return drawn;
    }
}
