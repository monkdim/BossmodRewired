namespace BossMod.Dawntrail.Ultimate.FRU;

// One event-driven source for the personal overlay and AI constraints, so E/W puddles cannot
// receive the old N/S movement at the same time. Assignments stay fixed after both icons arrive.
sealed class P2NaurLightRampant(BossModule module) : BossComponent(module)
{
    private readonly FRUConfig _config = Service.Config.Get<FRUConfig>();
    private readonly List<int> _puddles = [];
    private readonly int[] _drops = new int[8];
    private readonly int[] _sides = new int[8];
    private readonly DateTime[] _lastDrop = new DateTime[8];
    private readonly List<(WPos pos, DateTime expires)> _oldPuddles = [];
    private int[] _towers = Enumerable.Repeat(-2, 8).ToArray();
    private bool _towersDone;
    private bool _stackDone;
    private readonly int[] _orbTurn = new int[8];

    public override void Update()
    {
        _oldPuddles.RemoveAll(p => p.expires <= WorldState.CurrentTime);
        if (_config.NaurP1P2 && _puddles.Count == 2 && _towers[0] == -2)
        {
            var order = Enumerable.Repeat(-1, 8).ToArray();
            foreach (var (slot, priority) in _config.P2LightRampantAssignment.Resolve(Raid))
                if (slot is >= 0 and < 8)
                    order[slot] = priority;
            _towers = FRUNaur.LightRampantTowers(order, _puddles[0], _puddles[1]);
            if (_towers[0] != -2)
                foreach (var slot in _puddles)
                    _sides[slot] = FRUNaur.PuddleSide(order[slot], order[_puddles.First(i => i != slot)]);
        }
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        var slot = Raid.FindSlot(actor.InstanceID);
        if (iconID == (uint)IconID.LuminousHammer && slot >= 0 && !_puddles.Contains(slot))
            _puddles.Add(slot);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.LuminousHammer)
        {
            var slot = Raid.FindSlot(spell.MainTargetID);
            if (slot >= 0 && _puddles.Contains(slot) && _drops[slot] < 5 && WorldState.CurrentTime > _lastDrop[slot] && Raid[slot] is { } target)
            {
                ++_drops[slot];
                _lastDrop[slot] = WorldState.FutureTime(0.5d);
                _oldPuddles.Add((target.Position, WorldState.FutureTime(12d)));
            }
        }
        else if (spell.Action.ID == (uint)AID.BrightHunger)
            _towersDone = true;
        else if (spell.Action.ID == (uint)AID.PowerfulLight)
            _stackDone = true;
    }

    private bool North(int slot) => _towers[slot] >= 0 ? _towers[slot] < 3 : _sides[slot] < 0;
    private WPos TowerPosition(int index) => Arena.Center + 16f * (240f - index * 60f).Degrees().ToDirection();

    public (WPos? spot, string text) Guidance(int slot, Actor actor)
    {
        if (!_config.NaurP1P2 || actor.IsDead)
            return (null, "");
        if (_towers[slot] == -2)
            return (null, "Light Rampant: waiting for both puddles / valid role assignments");
        if (_towers[slot] == -1 && _drops[slot] < 5)
        {
            var (x, z) = FRUNaur.PuddleSpot(_sides[slot], _drops[slot]);
            var dest = Arena.Center + new WDir(x, z);
            var text = $"Puddle {_drops[slot] + 1}/5: {(_drops[slot] < 3 ? "move inward" : "turn LEFT toward " + (North(slot) ? "NORTH" : "SOUTH"))}";
            return Clear(dest) ? (dest, text) : (null, text + " — dodge the actual puddles; route blocked");
        }
        if (!_towersDone && _towers[slot] >= 0)
            return (Clear(TowerPosition(_towers[slot])) ? TowerPosition(_towers[slot]) : null, $"Soak {FRUNaur.TowerName(_towers[slot])} tower — then regroup {(North(slot) ? "NORTH" : "SOUTH")}");

        var north = North(slot);
        var orbs = Module.FindComponent<P2HolyLightBurst>();
        if (orbs == null || orbs.Casters.Count == 0)
        {
            if (_stackDone)
                return (null, "Orbs clear � check your Lightsteeped stacks for the central tower");
            var dest = Arena.Center + new WDir(0, north ? -18f : 18f);
            return (Clear(dest) ? dest : null, $"Join {(north ? "NORTH" : "SOUTH")} group — move together");
        }
        var fast = orbs.ActiveCasters.ToArray().Any(c => north ? c.Origin.Z < Arena.Center.Z - 15 : c.Origin.Z > Arena.Center.Z + 15);
        var initial = Math.Max(_orbTurn[slot], fast ? 45 : 0);
        // After the stack, advance clockwise into the cleared orb. Only advertise a point
        // outside the actual imminent circles and persistent puddles, never a guessed green spot.
        for (var turn = initial; turn <= (_stackDone ? 150 : initial); turn += 5)
        {
            var dest = Arena.Center + 18f * ((north ? 180 : 0) - turn).Degrees().ToDirection();
            if (Clear(dest) && !orbs.ActiveCasters.ToArray().Any(c => dest.InCircle(c.Origin, 12f)))
            {
                _orbTurn[slot] = turn;
                return (dest, _stackDone ? "Rotate CLOCKWISE into the cleared orb" : $"{(fast ? "Fast" : "Slow")} group: rotate CLOCKWISE and stack together");
            }
        }
        return (null, "Dodge the orbs together — waiting for a clear spot");
    }

    private bool Clear(WPos pos) => !_oldPuddles.Any(p => pos.InCircle(p.pos, 6.2f))
        && !Module.Enemies((uint)OID.SinboundHolyVoidzone).Any(p => p.EventState != 7 && pos.InCircle(p.Position, 6.2f));

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var text = Guidance(slot, actor).text;
        if (text.Length != 0)
            hints.Add(text, false);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Guidance(pcSlot, pc).spot is { } dest)
        {
            Arena.ZoneCircleOutline(dest, 0.7f, Colors.Safe);
            // Destination indicator only; no path line through uncleared puddles.
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Guidance(slot, actor).spot is { } dest)
            hints.AddForbiddenZone(new SDInvertedCircle(dest, 0.7f), DateTime.MaxValue);
    }
}
