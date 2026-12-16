using System.Text.Json;
using P1 = BossMod.Dawntrail.Savage.M12SLindwurm;
using P2 = BossMod.Dawntrail.Savage.M12S2Lindwurm;

namespace BossMod;

// The same event-based analysis runs live and on saved operations. Never infer blame from a death counter.
public sealed class WipeDebrief : IDisposable
{
    public sealed record Person(int Slot, string Job, string Name)
    {
        public string Label(bool names) => names && !string.IsNullOrWhiteSpace(Name) ? $"{Name} ({Job})" : $"P{Slot + 1} {Job}";
    }
    public sealed record Hit(DateTime At, string Action, uint ActionID, int Damage, int Healing, uint HPBefore, uint MaxHP, uint Shield);
    public sealed record Finding(DateTime At, string Fact, Person[] Involved, string Confidence, string Summary, bool IdentifyPlayers);
    public sealed record Death(DateTime At, Person Player, string Cause, Hit[] Timeline, string[] Statuses, Finding[] Findings, string ShortCause);
    public sealed record Pull(DateTime Start, DateTime End, ushort Zone, Death[] Deaths, Finding[] Findings);
    private readonly WorldState _ws;
    private readonly EventSubscriptions _subscriptions;
    private readonly Dictionary<ulong, Queue<Hit>> _history = [];
    private readonly Dictionary<ulong, List<(uint ID, DateTime Lost)>> _lost = [];
    private readonly Dictionary<ulong, int> _contacts = [];
    private readonly HashSet<(uint Sequence, ulong Source, uint Action)> _seen = [];
    private readonly List<Death> _deaths = [];
    private readonly HashSet<ulong> _dead = [];
    private readonly List<Finding> _findings = [];
    private DateTime _start, _quiet;
    private ushort _zone;
    public readonly List<Pull> Pulls = [];
    public readonly Event<Pull> Finished = new();
    public bool Active => _start != default;

    public WipeDebrief(WorldState ws)
    {
        _ws = ws;
        _subscriptions = new(ws.Actors.CastEvent.Subscribe(OnAction), ws.Actors.IsDeadChanged.Subscribe(OnDead),
            ws.Actors.StatusLose.Subscribe((a, i) =>
            {
                if (ws.Party.FindSlot(a.InstanceID) is < 0 or >= 8) return;
                if (!_lost.TryGetValue(a.InstanceID, out var list)) _lost[a.InstanceID] = list = [];
                list.RemoveAll(s => (ws.CurrentTime - s.Lost).TotalSeconds > 1);
                list.Add((a.Statuses[i].ID, ws.CurrentTime));
            }), ws.CurrentZoneChanged.Subscribe(_ => Finish()));
    }
    private Person PersonFor(Actor a) => new(_ws.Party.FindSlot(a.InstanceID), a.Class.ToString(), a.Name);
    private Actor[] Party() => _ws.Party.WithSlot(true).Where(p => p.Item1 < 8).Select(p => p.Item2).ToArray();
    private bool InParty(Actor a) => _ws.Party.FindSlot(a.InstanceID) is >= 0 and < 8;
    private void Begin()
    {
        if (Active) return;
        _start = _ws.CurrentTime; _zone = _ws.CurrentZone; _quiet = default;
        _deaths.Clear(); _dead.Clear(); _findings.Clear(); _history.Clear(); _lost.Clear(); _contacts.Clear(); _seen.Clear();
    }
    public void Update()
    {
        var fighting = Party().Any(a => a.InCombat && !a.IsDead);
        if (fighting) { Begin(); _quiet = default; }
        else if (Active)
        {
            if (_quiet == default) _quiet = _ws.CurrentTime;
            if ((_ws.CurrentTime - _quiet).TotalSeconds >= 3) Finish();
        }
    }
    public void Finish()
    {
        if (!Active) return;
        var pull = new Pull(_start, _ws.CurrentTime, _zone, _deaths.ToArray(), _findings.ToArray());
        _start = _quiet = default;
        Pulls.Add(pull);
        if (Pulls.Count > 100) Pulls.RemoveAt(0);
        Finished.Fire(pull);
    }
    private uint[] Statuses(Actor a) => a.Statuses.Where(s => s.ID != 0).Select(s => s.ID)
        .Concat(_lost.GetValueOrDefault(a.InstanceID)?.Where(s => (_ws.CurrentTime - s.Lost).TotalSeconds <= .75).Select(s => s.ID) ?? []).Distinct().ToArray();
    private static string StatusName(uint id) => Service.LuminaRow<Lumina.Excel.Sheets.Status>(id)?.Name.ToString() is { Length: > 0 } name ? $"{name} [{id}]" : $"Status {id}";
    private void OnAction(Actor caster, ActorCastEvent spell)
    {
        var party = Party();
        if (!Active && party.Any(a => a.InCombat && !a.IsDead)) Begin();
        if (!Active) return;
        if (spell.GlobalSequence != 0 && !_seen.Add((spell.GlobalSequence, caster.InstanceID, spell.Action.ID))) return;
        var name = spell.Action.Name();
        if (string.IsNullOrWhiteSpace(name))
            name = spell.Action.ID == (uint)P2.AID.AutoAttack ? "Auto-attack" : $"Action #{spell.Action.ID}";
        foreach (var target in spell.Targets)
        {
            var effects = target.Effects;
            foreach (var effect in effects.ValidEffects())
            {
                var victim = _ws.Actors.Find(effect.AtSource ? caster.InstanceID : target.ID);
                if (victim == null || !InParty(victim)) continue;
                var damage = effect.Type is ActionEffectType.Damage or ActionEffectType.BlockedDamage or ActionEffectType.ParriedDamage ? effect.DamageHealValue : 0;
                var healing = effect.Type == ActionEffectType.Heal ? effect.DamageHealValue : 0;
                if (damage == 0 && healing == 0) continue;
                if (!_history.TryGetValue(victim.InstanceID, out var history)) _history[victim.InstanceID] = history = new();
                while (history.Count > 0 && (_ws.CurrentTime - history.Peek().At).TotalSeconds > 12 || history.Count >= 64) history.Dequeue();
                history.Enqueue(new(_ws.CurrentTime, name, spell.Action.ID, damage, healing, victim.HPMP.CurHP, victim.HPMP.MaxHP, victim.HPMP.Shield));
            }
        }
        if (_zone != 1327) return;
        var hit = party.Where(p => spell.Targets.Any(t => t.ID == p.InstanceID)).ToArray();
        if (spell.Action.ID == (uint)P1.AID.FourthWallFusion0 && hit.Length < 4)
        {
            var eligible = party.Where(p => !Statuses(p).Contains((uint)P1.SID.BurstingGrotesquerie) && !Statuses(p).Contains((uint)P1.SID.DirectedGrotesquerie)).ToArray();
            // An incomplete party, an empty hit list or conflicting eligibility cannot identify a missing player.
            var missing = party.Length == 8 && eligible.Length == 4 && hit.Length > 0 && hit.All(p => eligible.Contains(p))
                ? eligible.Except(hit).ToArray() : [];
            var canIdentify = missing.Length > 0 && missing.All(p => !p.IsDead);
            var shortFact = canIdentify ? $"missed the Fourth Wall stack ({hit.Length}/4)" : $"Fourth Wall stack short ({hit.Length}/4)";
            if (missing.Any(p => p.IsDead))
                shortFact += " · player already dead";
            AddFinding($"Fourth Wall Fusion hit {hit.Length}/4 required players."
                + (missing.Length > 0 ? " Expected participants not hit" + (missing.Any(p => p.IsDead) ? " (includes players already dead)" : "") + ":" : " Exact missing assignments could not be verified."),
                missing.Length > 0 ? missing : hit, "Recorded stack hit count; assignment inference only when exactly four eligible players are known",
                shortFact, canIdentify);
        }
        if (spell.Action.ID == (uint)P2.AID.BloodyBurst)
            foreach (var actor in hit)
            {
                var count = _contacts[actor.InstanceID] = _contacts.GetValueOrDefault(actor.InstanceID) + 1;
                if (count > 1) AddFinding($"Received candy explosion #{count}; repeated contact during Blood Mana.", [actor], "Observed action hits", $"took candy #{count}", true);
            }
        if (spell.Action.ID == (uint)P2.AID.UnmitigatedImpact)
            AddFinding("Tower failure raidwide (Unmitigated Impact). Missing soaker identities were not established.", hit, "Observed failure action", "Heavy Slam tower missed", false);
        // Mutating Cells starts a fresh Blood Mana sequence, not a new entire pull.
        if (spell.Action.ID == (uint)P2.AID.MutatingCells) _contacts.Clear();
    }
    private void AddFinding(string fact, Actor[] actors, string confidence, string summary, bool identifyPlayers)
    {
        if (_findings.Count < 512) _findings.Add(new(_ws.CurrentTime, fact, actors.Select(PersonFor).ToArray(), confidence, summary, identifyPlayers));
    }
    private void OnDead(Actor actor)
    {
        if (!actor.IsDead)
        {
            _dead.Remove(actor.InstanceID);
            _history.Remove(actor.InstanceID); // Never attribute a new death to a hit before the raise.
            return;
        }
        if (!Active || !InParty(actor) || _deaths.Count >= 512 || !_dead.Add(actor.InstanceID)) return;
        var history = _history.GetValueOrDefault(actor.InstanceID)?.Where(h => (_ws.CurrentTime - h.At).TotalSeconds <= 12).TakeLast(16).ToArray() ?? [];
        var last = history.LastOrDefault(h => h.Damage > 0);
        var likely = last != null && last.HPBefore > 0 && last.Damage >= last.HPBefore && !history.Any(h => h.At > last.At && h.Healing > 0);
        var shortCause = "Unknown cause";
        var cause = last != null && (_ws.CurrentTime - last.At).TotalSeconds <= 2
            ? $"{(likely ? "Likely killing hit" : "Last recorded damage; exact killing cause unconfirmed")}: {last.Action} for {last.Damage:N0}; last recorded HP before the hit {last.HPBefore:N0}/{last.MaxHP:N0}. Death followed {(_ws.CurrentTime - last.At).TotalSeconds:f2}s later."
            : "Cause unresolved: no direct damage hit was recorded within two seconds. Check floor falls, damage-over-time, instant-death mechanics or missing events.";
        if (last != null && (_ws.CurrentTime - last.At).TotalSeconds <= 2)
        {
            var cluster = history.Where(h => h.Damage > 0 && (last.At - h.At).TotalSeconds is >= 0 and <= .2).ToArray();
            // A hit just before death is useful context but not necessarily lethal.
            var actions = string.Join(" + ", cluster.GroupBy(h => h.Action)
                .Select(g => g.Count() > 1 ? $"{g.Key} ×{g.Count()}" : g.Key));
            shortCause = likely ? actions : $"{actions} (last hit)";
            if (cluster.Length > 1)
                cause += $" {cluster.Length} damage hits landed within 0.2s ({cluster.Sum(h => (long)h.Damage):N0} total recorded damage): {string.Join(", ", cluster.GroupBy(h => h.Action).Select(g => $"{g.Key} x{g.Count()}"))}.";
        }
        var findings = _findings.Where(f => (_ws.CurrentTime - f.At).TotalSeconds is >= 0 and <= 5 && (f.Involved.Any(p => p.Slot == _ws.Party.FindSlot(actor.InstanceID)) || last?.ActionID == (uint)P1.AID.FourthWallFusion0 && f.Fact.StartsWith("Fourth Wall Fusion"))).ToArray();
        _deaths.Add(new(_ws.CurrentTime, PersonFor(actor), cause, history, Statuses(actor).Select(StatusName).ToArray(), findings, shortCause));
    }
    public static object Export(Pull p, bool names) => new
    {
        start = p.Start, end = p.End, zone = p.Zone,
        deaths = p.Deaths.Select(d => new { at = d.At, player = d.Player.Label(names), job = d.Player.Job, cause = d.Cause,
            timeline = d.Timeline, statuses = d.Statuses, findings = d.Findings.Select(f => ExportFinding(f, names)) }),
        findings = p.Findings.Select(f => ExportFinding(f, names))
    };
    private static object ExportFinding(Finding f, bool names) => new { at = f.At, fact = f.Fact, players = f.Involved.Select(p => p.Label(names)), confidence = f.Confidence };
    public static string Json(IEnumerable<Pull> pulls, bool names = false) => JsonSerializer.Serialize(pulls.Select(p => Export(p, names)), new JsonSerializerOptions { WriteIndented = true });
    private static string Clock(TimeSpan time) => $"{(int)time.TotalMinutes}:{time.Seconds:00}";

    public static string Summary(Pull pull, bool names = false)
    {
        var text = new StringBuilder();
        text.Append($"Wipe debrief · {Clock(pull.End - pull.Start)} · {pull.Deaths.Length} {(pull.Deaths.Length == 1 ? "death" : "deaths")}");
        // First death first. Keep repeat deaths in order, even when the same mechanic killed someone twice.
        foreach (var group in pull.Deaths.OrderBy(d => d.At).GroupBy(d => d.Player.Slot))
        {
            text.AppendLine();
            text.Append(group.First().Player.Label(names)).Append(" · ");
            text.AppendJoin(", ", group.Select(d => $"{Clock(d.At - pull.Start)} {d.ShortCause}"));
        }
        if (pull.Findings.Length > 0)
        {
            text.AppendLine();
            foreach (var f in pull.Findings)
            {
                text.AppendLine().Append(Clock(f.At - pull.Start)).Append(' ');
                if (f.IdentifyPlayers)
                    text.AppendJoin(" & ", f.Involved.Select(p => p.Label(names))).Append(' ');
                text.Append(f.Summary);
            }
        }
        return text.ToString();
    }

    public static string Text(IEnumerable<Pull> pulls, bool names = false)
        => string.Join("\n\n", pulls.Select((p, i) => $"Pull {i + 1} · {p.Start:HH:mm:ss}\n{Summary(p, names)}"));

    public static string Details(IEnumerable<Pull> pulls, bool names = false)
    {
        var text = new StringBuilder();
        foreach (var pull in pulls)
        {
            text.AppendLine(Summary(pull, names));
            text.AppendLine($"Pull details · {pull.Start:yyyy-MM-dd HH:mm:ss} · zone {pull.Zone}");
            foreach (var finding in pull.Findings)
                text.AppendLine($"  +{(finding.At - pull.Start).TotalSeconds:f1}s {finding.Fact} {(finding.IdentifyPlayers ? string.Join(", ", finding.Involved.Select(p => p.Label(names))) : "")} [{finding.Confidence}]");
            foreach (var death in pull.Deaths)
            {
                text.AppendLine($"  +{(death.At - pull.Start).TotalSeconds:f1}s {death.Player.Label(names)}: {death.Cause}");
                text.AppendLine("    Statuses: " + string.Join(", ", death.Statuses));
                foreach (var hit in death.Timeline)
                    text.AppendLine($"    { (hit.At - death.At).TotalSeconds:f2}s {hit.Action}: damage {hit.Damage}, healing {hit.Healing}, recorded HP {hit.HPBefore}/{hit.MaxHP}, shield {hit.Shield} HP");
            }
        }
        return text.ToString();
    }
    public static List<Pull> Analyze(Replay replay)
    {
        var player = new ReplayPlayer(replay); using var analyzer = new WipeDebrief(player.WorldState);
        List<Pull> all = []; using var finished = analyzer.Finished.Subscribe(all.Add);
        while (player.TickForward()) analyzer.Update();
        analyzer.Finish(); return all;
    }
    public void Dispose() => _subscriptions.Dispose();
}
