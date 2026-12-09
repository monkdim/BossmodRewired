namespace BossMod.Dawntrail.Savage.M12SLindwurm;

sealed class GrotesquerieCurtainCall(BossModule module) : Components.UniformStackSpread(module, default, 6f), IM12PersonalGuide
{
    public WPos? PersonalDestination(int slot, Actor actor)
    {
        if (slot is < 0 or >= 8 || actor.IsDead) return null;
        if (_hasBondsAlpha[slot] && !_hasUnbreakableAlpha[slot] && (_chainActivationTime - WorldState.CurrentTime).TotalSeconds is > 0 and <= ChainGroupUpWindow) return Module.Center;
        if (!_hasUnbreakableAlpha[slot]) return null;
        var partners = Raid.WithSlot().ToArray().Where(p => p.Item1 < 8 && p.Item1 != slot && _hasUnbreakableAlpha[p.Item1] && p.Item2.Class.IsSupport() != actor.Class.IsSupport()).ToArray();
        if (partners.Length != 1) return null;
        var delta = actor.Position - partners[0].Item2.Position;
        if (delta.LengthSq() < 0.01f) return null;
        var point = Arena.ClampToBounds(partners[0].Item2.Position + delta.Normalized() * (ChainBreakDistance + 1f));
        return point.InCircle(partners[0].Item2.Position, ChainBreakDistance) ? null : point;
    }
    private const float ChainBreakDistance = 20f;
    private const float ChainGroupUpWindow = 4f;

    private readonly bool[] _hasBondsAlpha = new bool[8];
    private readonly bool[] _hasUnbreakableAlpha = new bool[8];
    private DateTime _chainActivationTime;

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        var slot = Raid.FindSlot(actor.InstanceID);
        if (slot < 0 || slot >= 8)
            return;

        if (status.ID == (uint)SID.BurstingGrotesquerie)
        {
            AddSpread(actor, status.ExpireAt);
        }
        else if (status.ID == (uint)SID.BondsOfFleshAlpha)
        {
            _hasBondsAlpha[slot] = true;
            // Set chain activation time when first bond is detected
            if (_chainActivationTime == default)
                _chainActivationTime = status.ExpireAt;
        }
        else if (status.ID == (uint)SID.UnbreakableFlesh0)
        {
            _hasUnbreakableAlpha[slot] = true;
        }
    }

    public override void OnStatusLose(Actor actor, ref ActorStatus status)
    {
        var slot = Raid.FindSlot(actor.InstanceID);
        if (slot < 0 || slot >= 8)
            return;

        if (status.ID == (uint)SID.BurstingGrotesquerie)
        {
            Spreads.RemoveAll(s => s.Target == actor);
        }
        else if (status.ID == (uint)SID.BondsOfFleshAlpha)
        {
            _hasBondsAlpha[slot] = false;
            // Reset chain activation time when all bonds are gone
            var anyBondsRemaining = false;
            for (var i = 0; i < 8; ++i)
            {
                if (i != slot && _hasBondsAlpha[i])
                {
                    anyBondsRemaining = true;
                    break;
                }
            }
            if (!anyBondsRemaining)
                _chainActivationTime = default;
        }
        else if (status.ID == (uint)SID.UnbreakableFlesh0)
        {
            _hasUnbreakableAlpha[slot] = false;
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (M12Readability.Enabled)
        { M12Readability.Draw(Module, pcSlot, pc, PersonalDestination(pcSlot, pc), _hasUnbreakableAlpha[pcSlot] ? "BREAK YOUR CHAIN" : "GROUP HERE"); return; }

        // Draw center grouping indicator before chains activate
        if (_chainActivationTime != default && !_hasUnbreakableAlpha[pcSlot])
        {
            var timeUntilChains = (_chainActivationTime - WorldState.CurrentTime).TotalSeconds;
            if (timeUntilChains > 0 && timeUntilChains <= ChainGroupUpWindow)
            {
                Arena.ZoneCircleOutline(Module.Center, 2f, Colors.Safe);
            }
        }

        if (_hasUnbreakableAlpha[pcSlot])
        {
            DrawChainBreakIndicator(pcSlot, pc);
        }
    }

    private void DrawChainBreakIndicator(int pcSlot, Actor pc)
    {
        var isSupport = pc.Class.IsSupport();

        for (var i = 0; i < 8; ++i)
        {
            if (i == pcSlot || !_hasUnbreakableAlpha[i])
                continue;

            var partner = Raid[i];
            if (partner == null)
                continue;

            var partnerIsSupport = partner.Class.IsSupport();
            if (isSupport == partnerIsSupport)
                continue;

            Arena.AddLine(pc.Position, partner.Position, Colors.Danger);
            var dirToPartner = (partner.Position - pc.Position).Normalized();
            var breakPos = pc.Position - dirToPartner * ChainBreakDistance;
            breakPos = Arena.ClampToBounds(breakPos);

            var isInPosition = pc.Position.InCircle(breakPos, 2f);
            Arena.ZoneCircleOutline(breakPos, 1f, isInPosition ? Colors.Danger : Colors.Safe);
            break;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (M12Readability.Enabled)
        {
            if (_hasUnbreakableAlpha[slot]) M12Readability.Show(Module, slot, actor, hints, "MOVE APART — BREAK YOUR CHAIN", "Then resolve your cone/spread", PersonalDestination(slot, actor), priority: 40, hold: false);
            else if (PersonalDestination(slot, actor) is { } point) M12Readability.Show(Module, slot, actor, hints, "GROUP FOR YOUR CHAIN", "Move apart when the chain appears", point, _chainActivationTime);
            return;
        }

        if (_hasUnbreakableAlpha[slot])
            hints.Add("Break chains!", false);
    }
}
