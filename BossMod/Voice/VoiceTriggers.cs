using P1 = BossMod.Dawntrail.Savage.M12SLindwurm;

namespace BossMod;

// Use the local player's active instruction only. No next-step text, role guesses or raw countdown parsing.
public static class VoiceTriggers
{
    public static string? Hint(string text, bool risk, bool m12)
    {
        if (text.StartsWith("NOW: ", StringComparison.Ordinal)) text = text[5..];
        if (text.StartsWith("HOLD", StringComparison.OrdinalIgnoreCase)) return null;
        switch (text)
        {
            case "Stack!" or "Not enough in stack!" when risk: return "stack";
            case "Spread!": return "spread";
            case "Move!" when risk: return "move";
            case "Don't move!": return "freeze";
            case "Stop everything!": return "stop";
            case "Turn away from gaze!" when risk: return "away";
            case "Face the eye!" when risk: return "look";
            case "GTFO from aoe!" or "GTFO from chasing aoe!" or "GTFO from cleave!" or "GTFO from protean!" when risk: return "dodge";
            case "Bait away from raid!" or "GTFO from raid!" when risk: return "bait";
            case "GTFO from spreads!" or "GTFO from baited aoe!" or "GTFO from forbidden stacks!" or "GTFO from other stacks!" or "GTFO from stack!" when risk: return "avoid";
            case "GTFO from tank!" or "GTFO from tankbuster!" or "GTFO from baited AOE!" or "GTFO from charge!" or "GTFO from other charges!" when risk: return "avoid";
            case "Hit by tankbuster" when risk: return "buster";
            case "Soak the tower!" when risk: return "tower";
            case "GTFO from tower!" when risk: return "leave-tower";
            case "About to be knocked into danger!" when risk: return "knockback";
        }
        if (!m12) return null;
        bool Is(string prefix) => text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        if (Is("PROVOKE NOW")) return "provoke";
        if (Is("SHIRK YOUR CO-TANK")) return "shirk";
        if (Is("YOUR SPOT IS BLOCKED") || Is("YOUR ASSIGNED SPOT IS BLOCKED") || Is("BLOCKED:") || Is("DODGE FIRST")) return "blocked";
        if (Is("CANDY DONE") || Is("CANDY TAKEN") || Is("YOUR CANDY IS DONE")) return "no-candy";
        if (Is("POP YOUR MARKED ORB") || Is("Beta: pop the ")) return "candy";
        if (Is("WAIT AT CENTER - LEAVE ORBS") || Is("Alpha: wait mid")) return "leave-orbs";
        if (Is("SPREAD INSIDE THE CONE")) return "inside";
        if (Is("SPREAD OUTSIDE THE CONE")) return "outside";
        if (Is("MOVE APART") || Is("Break chains!")) return "chain";
        if (Is("GROUP FOR YOUR CHAIN")) return "chain-pair";
        if (Is("POINT YOUR ") && text.Contains("CONE AWAY", StringComparison.OrdinalIgnoreCase) || Is("DOOM: aim the line")) return "cone-away";
        if (Is("You are closest to the wrong orb")) return "wrong-orb";
        if (Is("TAKE YOUR INITIAL BAIT SPOT")) return "rep1";
        if (Is("JOIN YOUR FIRE PAIR") || Is("Fire: join your assigned pair")) return "fire-pair";
        if (Is("TAKE YOUR DARK SPREAD") || Is("Dark: spread at your green circle")) return "dark-spread";
        if (Is("Take no tether")) return "no-tether";
        if (text.Contains("tether", StringComparison.OrdinalIgnoreCase))
        {
            if (Is("Take the ") || Is("Grab the ")) return "tether";
            if (Is("Keep ")) return "keep-tether";
        }
        if (Is("FACE YOUR RED LINE") || Is("Aim your red facing line")) return "face";
        if (Is("SEPARATE") || Is("No clear cone direction")) return "separate";
        if (Is("FOLLOW THE GREEN ROUTE TO YOUR STACK") || Is("MOVE: follow the green route") && text.Contains("stack", StringComparison.OrdinalIgnoreCase)) return "route";
        if (Is("WAIT / DODGE") || Is("WAIT / ADJUST")) return "wait-route";
        if (Is("Cleanse ")) return "cleanse";
        if (Is("STOP MOVING") && text.Contains("PYRETIC", StringComparison.OrdinalIgnoreCase) || Is("FIRE: stop")) return "pyretic";
        if (Is("YOUR PLATFORM") && text.Contains("EAST")) return "east";
        if (Is("YOUR PLATFORM") && text.Contains("WEST")) return "west";
        if (Is("JOIN EAST STACK")) return "east-stack";
        if (Is("JOIN WEST STACK")) return "west-stack";
        if (Is("YOUR DEFAMATION") || Is("Defamation: spread") || Is("No tether: spread east")) return "defam";
        if (Is("TAKE YOUR CONE-BAIT POSITION")) return "cone-bait";
        // These are active personal assignments, including the non-beta wording.
        // Never infer a stack from a future step or a tower from a swap warning.
        if (Is("YOUR TANK STACK") || Is("YOUR PARTY STACK")) return "stack";
        if (Is("Bait away!")) return "bait";
        if (risk && Is("Get out of the snake coil!")) return "dodge";
        if (risk && Is("Move clear of another player's orb bait")) return "avoid";
        if (risk && Is("Wrong tower!")) return "leave-tower";
        if (risk && Is("Go to opposite tower!")) return "tower";
        if ((Is("SOAK YOUR ") || risk && Is("Go to ")) &&
            (text.Contains(" wind tower", StringComparison.OrdinalIgnoreCase) || text.Contains(" dark tower", StringComparison.OrdinalIgnoreCase)
            || text.Contains(" earth tower", StringComparison.OrdinalIgnoreCase) || text.Contains(" fire tower", StringComparison.OrdinalIgnoreCase))) return "tower";
        if (Is("JOIN YOUR FOUR-PERSON STACK") || Is("JOIN YOUR MARKED STACK")) return "stack";
        if (Is("SPREAD ") || Is("TAKE YOUR SEPARATE SAFE SPOT")) return "spread";
        if (Is("SOAK YOUR TOWER") || Is("TAKE YOUR OPPOSITE TOWER")) return "tower";
        if (Is("AIM YOUR TANKBUSTER") || Is("TAKE YOUR TANKBUSTER")) return "buster";
        if (Is("DODGE AT YOUR GREEN CIRCLE") && risk) return "dodge";
        return null;
    }

    public static IEnumerable<string> Current(BossModule module, Actor player, BossComponent.TextHints hints, bool m12)
    {
        foreach (var (text, risk) in hints)
            if (Hint(text, risk, m12) is { } id) yield return id;
        foreach (var comp in module.Components)
        {
            if (comp is Components.RaidwideInstant raid && raid.Activation > module.WorldState.CurrentTime) yield return "raidwide";
            if (comp is Components.SingleTargetInstant { Hint: "Tankbuster" } pending
                && pending.Targets.Any(t => t.target.InstanceID == player.InstanceID && t.activation > module.WorldState.CurrentTime))
                yield return "buster";
            if (comp is Components.CastHint { Active: true } cast)
            {
                if (cast is Components.RaidwideCast)
                    yield return "raidwide";
                if (cast is Components.SingleTargetCast && cast.Casters.Any(c => c.CastInfo?.TargetID == player.InstanceID))
                    yield return "buster";
            }
        }
    }

    // Require our own confirmed spread target and actual party damage. Stacks, proximity alone
    // and other players' spreads never qualify. An overlap does not establish who moved.
    public static bool Clipped(BossModule module, Actor player, ActorCastEvent spell)
    {
        var id = spell.Action.ID;
        if (spell.MainTargetID != player.InstanceID || id == 0 || spell.Action.Type != ActionType.Spell) return false;
        var spread = module.WorldState.CurrentZone == 1327 && id is (uint)P1.AID.DramaticLysis0 or (uint)P1.AID.DramaticLysis4;
        if (!spread && !module.Components.Any(c => c is Components.CastStackSpread cs && cs.SpreadAction == id
                || c is Components.IconStackSpread icon && icon.SpreadAction == id)) return false;
        foreach (var target in spell.Targets)
        {
            if (target.ID == player.InstanceID || module.Raid.FindSlot(target.ID) is < 0 or >= 8) continue;
            var effects = target.Effects;
            foreach (var effect in effects.ValidEffects())
                if (!effect.AtSource && effect.Type is (ActionEffectType.Damage or ActionEffectType.BlockedDamage or ActionEffectType.ParriedDamage) && effect.DamageHealValue > 0)
                    return true;
        }
        return false;
    }
}

public sealed class VoiceDirector
{
    private readonly Dictionary<string, long> _seen = [], _played = [];
    private long _last;
    private int _priority;
    private long _clipUntil;
    public void SpreadClip(long now) => _clipUntil = now + 1800;
    public void Reset() { _clipUntil = 0; _seen.Clear(); _played.Clear(); _last = 0; _priority = 0; }

    // Edge-triggered. A disappearing hint must stay gone before it can re-arm.
    public VoiceCue? Next(IEnumerable<string> ids, long now, Func<VoiceCue, bool> enabled, bool busy = false)
    {
        VoiceCue? best = null;
        var fresh = false;
        foreach (var id in ids)
        {
            if (!VoiceCue.ById.TryGetValue(id, out var cue) || !enabled(cue)) continue;
            var entered = !_seen.TryGetValue(id, out var t) || now - t >= 900;
            _seen[id] = now;
            if (best == null || cue.Priority > best.Priority) { best = cue; fresh = entered; }
        }
        // Give the just-resolved spread time to clear. Never queue a reaction past its window.
        if (_clipUntil > now && best == null && !busy && (_priority == 0 || now - _last >= 850) && enabled(VoiceCue.ById["clip"]))
        {
            _clipUntil = 0;
            best = VoiceCue.ById["clip"];
            fresh = true;
        }
        if (best == null || !fresh || _played.TryGetValue(best.Id, out var prev) && now - prev < (best.Group == VoiceGroup.Reaction ? 8000 : 2500)) return null;
        if (_priority > 0 && now - _last < 850 && best.Priority <= _priority && best.Priority < 90) return null;
        _played[best.Id] = _last = now;
        _priority = best.Priority;
        return best;
    }
}
