namespace BossMod.Dawntrail.Ultimate.FRU;

sealed class P3UltimateRelativityDarkFireUnholyDarkness(BossModule module) : Components.UniformStackSpread(module, 6f, 8f, 5)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { } // handled by main component

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        switch (status.ID)
        {
            case (uint)SID.SpellInWaitingUnholyDarkness:
                if ((status.ExpireAt - WorldState.CurrentTime).TotalSeconds < 10d)
                    AddStack(actor, status.ExpireAt);
                break;
            case (uint)SID.SpellInWaitingDarkFire:
                if ((status.ExpireAt - WorldState.CurrentTime).TotalSeconds < 10d)
                    AddSpread(actor, status.ExpireAt);
                break;
        }
    }
}

sealed class P3UltimateRelativitySinboundMeltdownBait(BossModule module) : Components.GenericBaitAway(module, (uint)AID.UltimateRelativitySinboundMeltdownAOEFirst)
{
    private readonly P3UltimateRelativity? _rel = module.FindComponent<P3UltimateRelativity>();

    private readonly AOEShapeRect _shape = new(60f, 2.5f);

    public override void Update()
    {
        CurrentBaits.Clear();
        if (_rel != null)
        {
            for (var i = NumCasts; i < _rel.LaserRotations.Count; ++i)
            {
                var closest = Raid.WithoutSlot(false, true, true).Closest(_rel.LaserRotations[i].origin.Position);
                if (closest != null)
                {
                    CurrentBaits.Add(new(_rel.LaserRotations[i].origin, closest, _shape, _rel.LaserRotations[i].activation));
                }
            }
        }
    }

    // TODO: hints for proper baiting?..
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (CurrentBaits.Count == 0)
            return;

        var shouldBait = (_rel?.States[slot].LaserOrder ?? 0) == CurrentOrder;
        var baitIndex = CurrentBaits.FindIndex(b => b.Target == actor);
        var isBaiting = baitIndex >= 0;
        if (isBaiting != shouldBait)
        {
            hints.Add(shouldBait ? "Bait laser!" : "GTFO from hourglass!");
        }

        if (ActiveBaitsNotOn(actor).Any(b => IsClippedBy(actor, ref b)))
            hints.Add("GTFO from baited aoe!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { } // handled by main component

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (CurrentBaits.Count == 0)
        {
            return;
        }
        var baits = CollectionsMarshal.AsSpan(ActiveBaitsOn(pc));
        var len = baits.Length;
        for (var j = 0; j < len; ++j)
        {
            ref var bait = ref baits[j];
            var pos = bait.Source.Position;
            if (pos.AlmostEqual(AssignedHourglass(pcSlot), 1f) && _rel != null)
            {
                // draw extra rotation hints for correctly baited hourglass
                // note: we don't want to draw 'short' edges of the rectangle (farther one is far outside arena bounds anyway, and closer one messes visualization up too much
                // we are calculating the intersection with the arena border so we don't draw ugly long lines
                var rot = _rel.LaserRotationAt(pos);
                var halfWidth = _shape.HalfWidth;
                var offset = pos - Arena.Center;
                var rotB = bait.Rotation;
                var color = Colors.Danger;

                for (var i = 0; i < 10; ++i)
                {
                    var dir = (rotB + i * rot).ToDirection();
                    var side = halfWidth * dir.OrthoR();

                    var startP = pos + side;
                    var startM = pos - side;

                    var distP = Intersect.RayCircle(offset + side, dir, 20f);
                    var distM = Intersect.RayCircle(offset - side, dir, 20f);

                    var endP = startP + dir * distP;
                    var endM = startM + dir * distM;

                    Arena.AddLine(startP, endP, color);
                    Arena.AddLine(startM, endM, color);
                }
            }
            else
            {
                // just draw default hint
                bait.Shape.Outline(Arena, bait.Source.Position, bait.Rotation);
            }
        }
    }

    private int CurrentOrder => NumCasts switch
    {
        < 3 => 1,
        < 6 => 2,
        < 8 => 3,
        _ => 0
    };

    private WPos AssignedHourglass(int slot) => Arena.Center + 9.5f * (_rel?.States[slot].AssignedDir ?? default);
}

sealed class P3UltimateRelativitySinboundMeltdownAOE(BossModule module) : Components.GenericAOEs(module)
{
    private readonly P3UltimateRelativity? _rel = module.FindComponent<P3UltimateRelativity>();
    private readonly List<AOEInstance> _aoes = [];

    private readonly AOEShapeRect _shape = new(50f, 2.5f);

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor) => CollectionsMarshal.AsSpan(_aoes);

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { } // handled by main component

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.UltimateRelativitySinboundMeltdownAOEFirst:
                var rot = _rel?.LaserRotationAt(caster.Position) ?? default;
                for (var i = 1; i < 10; ++i)
                    _aoes.Add(new(_shape, caster.Position, spell.Rotation + i * rot, WorldState.FutureTime(i + 1d)));
                break;
            case (uint)AID.UltimateRelativitySinboundMeltdownAOERest:
                ++NumCasts;
                var count = _aoes.RemoveAll(aoe => aoe.Origin.AlmostEqual(caster.Position, 1) && aoe.Rotation.AlmostEqual(spell.Rotation, 0.1f));
                if (count != 1)
                    ReportError($"Unexpected aoe at {caster.Position} -> {spell.Rotation}");
                break;
        }
    }
}

sealed class P3UltimateRelativityDarkBlizzard(BossModule module) : Components.GenericAOEs(module, (uint)AID.UltimateRelativityDarkBlizzard)
{
    private readonly List<Actor> _sources = [];
    private DateTime _activation;

    private readonly AOEShapeDonut _shape = new(3f, 12f); // TODO: verify inner radius

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var count = _sources.Count;
        if (count == 0)
            return [];
        var aoes = new AOEInstance[count];
        for (var i = 0; i < count; ++i)
        {
            aoes[i] = new(_shape, _sources[i].Position, default, _activation);
        }
        return aoes;
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { } // handled by main component

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        if (status.ID == (uint)SID.SpellInWaitingDarkBlizzard)
        {
            _sources.Add(actor);
            _activation = status.ExpireAt;
        }
    }
}

sealed class P3UltimateRelativityShadoweye(BossModule module) : Components.GenericGaze(module)
{
    private readonly P3UltimateRelativity? _rel = module.FindComponent<P3UltimateRelativity>();
    private readonly List<Eye> _eyes = [with(3)];
    private DateTime _activation;

    public override ReadOnlySpan<Eye> ActiveEyes(int slot, Actor actor)
    {
        var count = _eyes.Count;
        if (count == 0)
        {
            return [];
        }
        var pos = _rel?.States[slot].ReturnPos ?? actor.Position;
        var relevantEyes = new List<Eye>(count);
        var eyes = CollectionsMarshal.AsSpan(_eyes);
        for (var i = 0; i < count; ++i)
        {
            ref readonly var eye = ref eyes[i];
            if (pos != eye.Position)
            {
                relevantEyes.Add(eye);
            }
        }
        return CollectionsMarshal.AsSpan(relevantEyes);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var pos = _rel?.States[pcSlot].ReturnPos ?? pc.Position;
        Arena.Actor(pos, pc.Rotation, Colors.Object);
        Arena.AddLine(pos, pc.Position, Colors.Safe);
        base.DrawArenaForeground(pcSlot, pc);
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        switch (status.ID)
        {
            case (uint)SID.SpellInWaitingShadoweye:
                var slot = Raid.FindSlot(actor.InstanceID);
                if (slot >= 0 && _rel != null)
                {
                    var pos = _rel.States[slot].ReturnPos.Quantized();
                    _eyes.Add(new(pos, _activation, eyeCenter: pos));
                }
                break;
            case (uint)SID.Return:
                _activation = status.ExpireAt;
                return;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.UltimateRelativityShadoweye)
        {
            _eyes.Clear();
        }
    }
}

sealed class P3ShellCrusher(BossModule module) : Components.UniformStackSpread(module, 6f, default, 8, 8, includeDeadTargets: true)
{
    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.ShellCrusher)
        {
            // note: target is random?..
            var target = WorldState.Actors.Find(caster.TargetID);
            if (target != null)
            {
                AddStack(target, Module.CastFinishAt(spell, 0.4d));
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.ShellCrusherAOE)
        {
            Stacks.Clear();
        }
    }
}
