namespace BossMod.Dawntrail.Savage.M12S2Lindwurm;

sealed class ManaSphere(BossModule module) : BossComponent(module)
{
    public enum Shape { BlueSphere, GreenDonut, PurpleBowtie, OrangeBowtie }
    public sealed class Sphere(Actor actor, Shape shape, WPos origin)
    {
        public Actor Actor = actor;
        public Shape Shape = shape;
        public WPos Origin = origin;
        public int Side = origin.X < 100f ? 0 : 1;
        public int BaseOrder;
        public bool Popped;
        public bool Absorbed;
        public int Order => BaseOrder + (Popped ? 1 : 0);
    }

    public readonly List<Sphere> Spheres = [];
    public readonly List<Sphere> AllSpheres = [];
    private readonly Dictionary<ulong, uint> _initialMutation = [];
    private readonly HashSet<ulong> _pops = [];
    public readonly Dictionary<ulong, int> PlayerContacts = [];
    public bool SwapDone;
    public bool HaveDebuff;
    public bool LayoutReady { get; private set; }
    public bool PopReliable { get; private set; } = true;
    public int CloseSide { get; private set; } = -1;
    public int PopSide => CloseSide < 0 ? -1 : 1 - CloseSide;
    private readonly HashSet<Shape> _closeShapes = [];
    public static WPos HolePos(int side) => new(side == 0 ? 90 : 110, 100);
    public uint InitialMutation(Actor actor) => _initialMutation.GetValueOrDefault(actor.InstanceID);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.ManaSphereSpawn:
                if (AllSpheres.Any(s => s.Actor.InstanceID == caster.InstanceID))
                    return;
                Shape? shape = caster.OID switch
                {
                    (uint)OID.ManaSphereBlueSphere => Shape.BlueSphere,
                    (uint)OID.ManaSphereGreenDonut => Shape.GreenDonut,
                    (uint)OID.ManaSpherePurpleBowtie => Shape.PurpleBowtie,
                    (uint)OID.ManaSphereOrangeBowtie => Shape.OrangeBowtie,
                    _ => null
                };
                if (shape == null)
                    return;
                var sphere = new Sphere(caster, shape.Value, spell.TargetXZ);
                AllSpheres.Add(sphere);
                Spheres.Add(sphere);
                if (AllSpheres.Count == 8)
                    SortSpheres();
                break;
            case (uint)AID.BlackHoleAbsorb:
                var absorbed = Spheres.Find(s => s.Actor.InstanceID == caster.InstanceID);
                if (absorbed != null)
                {
                    absorbed.Absorbed = true;
                    Spheres.Remove(absorbed);
                }
                break;
            case (uint)AID.BloodyBurst:
                ObservePop(spell);
                break;
        }
    }

    private void ObservePop(ActorCastEvent spell)
    {
        if (spell.GlobalSequence != 0 && !_pops.Add(spell.GlobalSequence))
            return;
        foreach (var hit in spell.Targets)
            if (WorldState.Actors.Find(hit.ID) is { Type: ActorType.Player })
                PlayerContacts[hit.ID] = PlayerContacts.GetValueOrDefault(hit.ID) + 1;
        // Bloody Burst is the damage to players, not a five-yalm delay aura around them.
        // Recorded contacts can be over 3y away in another client's delayed position sample. Resolve one
        // unambiguous contact, not every nearby orb (which can belong to a different wave).
        var target = WorldState.Actors.Find(spell.MainTargetID);
        if (target == null)
            foreach (var hit in spell.Targets)
                if (WorldState.Actors.Find(hit.ID) is { Type: ActorType.Player } player)
                {
                    target = player;
                    break;
                }
        if (target == null)
        {
            PopReliable = false;
            return;
        }
        var nearby = Spheres.Select(s => (Sphere: s, Distance: (s.Actor.Position - target.Position).Length()))
            .OrderBy(s => s.Distance).ToArray();
        if (nearby.Length == 0 || nearby[0].Distance > 4f || nearby.Length > 1 && nearby[1].Distance - nearby[0].Distance < 0.5f)
        {
            PopReliable = false;
            return;
        }
        // Contact pauses an orb once. An orb already naturally in the second wave can
        // therefore reach a third wave; repeated damage from the same paused orb is not
        // another delay. Keep natural travel order separate from contact state.
        nearby[0].Sphere.Popped = true;
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        if (Raid.FindSlot(actor.InstanceID) is not (>= 0 and < 8))
            return;
        if (status.ID is (uint)SID.MutationA or (uint)SID.MutationB)
        {
            HaveDebuff = true;
            if (_initialMutation.TryGetValue(actor.InstanceID, out var initial))
                SwapDone |= initial != status.ID;
            else
                _initialMutation[actor.InstanceID] = status.ID;
        }
        else if (status.ID == (uint)SID.MutatingCells)
            SwapDone = true;
    }

    private void SortSpheres()
    {
        var close = AllSpheres.Where(s => s.Origin.InCircle(HolePos(s.Side), 8f)).ToArray();
        LayoutReady = close.Length == 2 && close[0].Side == close[1].Side
            && AllSpheres.Where(s => s.Side == 0).Select(s => s.Shape).Distinct().Count() == 4
            && AllSpheres.Where(s => s.Side == 1).Select(s => s.Shape).Distinct().Count() == 4;
        if (!LayoutReady)
            return;
        CloseSide = close[0].Side;
        foreach (var s in close)
            _closeShapes.Add(s.Shape);
        foreach (var s in AllSpheres)
            s.BaseOrder = s.Side == CloseSide && !close.Contains(s) ? 1 : 0;
    }

    public Sphere? PopTarget(Actor actor)
    {
        if (!LayoutReady || InitialMutation(actor) != (uint)SID.MutationB)
            return null;
        // Selected WTFDIG strategy: tank north, other beta players south.
        return AllSpheres.Where(s => s.Side == PopSide && _closeShapes.Contains(s.Shape))
            .OrderBy(s => actor.Role == Role.Tank ? s.Origin.Z : -s.Origin.Z).FirstOrDefault();
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var sphere in Spheres)
        {
            AOEShape shape = sphere.Shape switch
            {
                Shape.BlueSphere => new AOEShapeCircle(1.2f),
                Shape.GreenDonut => new AOEShapeDonut(0.6f, 1.2f),
                Shape.PurpleBowtie => new AOEShapeCone(1.2f, 30f.Degrees()),
                _ => new AOEShapeCone(1.2f, 30f.Degrees(), 90f.Degrees())
            };
            var color = sphere.Shape switch { Shape.BlueSphere => 0xE0F4E414u, Shape.GreenDonut => 0xE0B7EA3Cu, Shape.PurpleBowtie => 0xE0FF9DCFu, _ => 0xE03A90F6u };
            shape.Draw(Arena, sphere.Actor.Position, default, color);
            if (shape is AOEShapeCone)
                shape.Draw(Arena, sphere.Actor.Position, 180f.Degrees(), color);
        }
    }
}

sealed class BloodWakeningReplay(BossModule module) : Components.GenericAOEs(module)
{
    public static readonly AOEShapeCircle Water = new(8);
    public static readonly AOEShapeDonut Aero = new(5, 60);
    public static readonly AOEShapeCone ThunderFire = new(40f, 60f.Degrees());
    private readonly List<(ManaSphere.Sphere Sphere, AOEInstance AOE)> _pending = [];
    private readonly List<AOEInstance> _visible = [];
    private DateTime _firstActivation;
    public bool Started { get; private set; }
    public bool Complete => Started && _pending.Count == 0;
    public bool SecondWaveResolved => Started && !_pending.Any(p => p.Sphere.Order <= 1);

    public static IEnumerable<AOEInstance> Shapes(ManaSphere.Sphere s, DateTime activation = default)
    {
        var origin = ManaSphere.HolePos(s.Side);
        if (s.Shape == ManaSphere.Shape.BlueSphere)
            yield return new(Water, origin, activation: activation);
        else if (s.Shape == ManaSphere.Shape.GreenDonut)
            yield return new(Aero, origin, activation: activation);
        else
        {
            var angle = s.Shape == ManaSphere.Shape.PurpleBowtie ? 0f : 90f;
            yield return new(ThunderFire, origin, angle.Degrees(), activation);
            yield return new(ThunderFire, origin, (angle + 180f).Degrees(), activation);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID != (uint)AID.BloodWakening)
            return;
        _pending.Clear();
        _firstActivation = Module.CastFinishAt(spell, 1.7d);
        Started = true;
        if (Module.FindComponent<ManaSphere>() is { } mana)
            foreach (var sphere in mana.AllSpheres)
                foreach (var aoe in Shapes(sphere))
                    _pending.Add((sphere, aoe));
    }

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        _visible.Clear();
        if (_pending.Count > 0)
        {
            var order = _pending.Min(p => p.Sphere.Order);
            foreach (var (sphere, source) in _pending)
                if (sphere.Order == order)
                {
                    var aoe = source;
                    aoe.Activation = _firstActivation.AddSeconds(5.1d * sphere.Order);
                    _visible.Add(aoe);
                }
        }
        return CollectionsMarshal.AsSpan(_visible);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is not ((uint)AID.LindwurmsWaterIII or (uint)AID.LindwurmsAeroIII or (uint)AID.StraightforwardThunderII or (uint)AID.SidewaysFireII))
            return;
        ++NumCasts;
        var shape = spell.Action.ID switch
        {
            (uint)AID.LindwurmsWaterIII => ManaSphere.Shape.BlueSphere,
            (uint)AID.LindwurmsAeroIII => ManaSphere.Shape.GreenDonut,
            (uint)AID.StraightforwardThunderII => ManaSphere.Shape.PurpleBowtie,
            _ => ManaSphere.Shape.OrangeBowtie
        };
        // Match the actual shape/black hole/direction. Packet order differs between clients.
        var index = _pending.FindIndex(p => p.Sphere.Shape == shape && p.AOE.Origin.AlmostEqual(caster.Position, 1f)
            && (p.AOE.Shape is not AOEShapeCone || MathF.Abs((p.AOE.Rotation - spell.Rotation).Normalized().Rad) < 0.1f));
        if (index >= 0)
            _pending.RemoveAt(index);
    }
}

sealed class Netherworld(BossModule module) : Components.UniformStackSpread(module, 6, 0, maxStackSize: 4)
{
    private BitMask _forbidden;
    private DateTime _activation;
    private bool _far;

    public int NumCasts;
    public bool StackPending => _activation != default;
    public bool Far => _far;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        bool? far = spell.Action.ID switch
        {
            (uint)AID.NetherworldNear => false,
            (uint)AID.NetherworldFar => true,
            _ => null
        };

        if (far == null)
            return;

        _far = far.Value;
        _activation = Module.CastFinishAt(spell, 1.3d);

        BuildForbiddenMask();
    }

    private void BuildForbiddenMask()
    {
        _forbidden = default;

        var party = Raid.WithSlot(true, true, true);
        var len = party.Length;

        for (var i = 0; i < len; ++i)
        {
            var (slot, actor) = party[i];
            if (actor.FindStatus((uint)SID.MutationA) != null)
                _forbidden.Set(slot);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.WailingWave)
        {
            _activation = default;
            ++NumCasts;
        }
    }

    public override void Update()
    {
        Stacks.Clear();

        if (_activation == default)
            return;

        BuildForbiddenMask();
        var target = _far
            ? Raid.WithoutSlot().Farthest(Module.PrimaryActor.Position)
            : Raid.WithoutSlot().Closest(Module.PrimaryActor.Position);

        if (target != null)
            AddStack(target, _activation, _forbidden);
    }
}
