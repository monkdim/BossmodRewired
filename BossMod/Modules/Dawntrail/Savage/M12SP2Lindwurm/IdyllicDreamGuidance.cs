namespace BossMod.Dawntrail.Savage.M12S2Lindwurm;

sealed class IdyllicDreamGuidance(BossModule module) : BossComponent(module), IM12PersonalGuide
{
    public enum Step { Tethers, StoredAttacks, Platforms, CloneSequence, Towers, Elements, PortalSetup, Reenactment1, PortalDodge, Reenactment2, FinalDodge, Done }
    public readonly record struct Plan(WPos? Position, string Instruction, string Stage, WPos? Blocked = null, bool? StackEast = null);
    public Step Stage;
    private static readonly WPos Center = new(100, 100);
    private bool Enabled => Service.Config.Get<M12S2LindwurmConfig>().IdyllicPersonalGuidance;
    private IdyllicDreamStaging? Staging => Module.FindComponent<IdyllicDreamStaging>();

    public static bool EastGroup(Replication3Role role) => (int)role % 4 < 2;
    public static WPos DefamationSpot(bool east) => new(east ? 113.5f : 86.5f, 86.5f);
    public static WPos StackSpot(bool east) => new(east ? 108 : 92, 100);
    public static WPos PlatformSpot(PartyRolesConfig.Assignment role)
    {
        var west = (int)role % 2 == 0;
        var support = role <= PartyRolesConfig.Assignment.H2;
        var close = role is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT or PartyRolesConfig.Assignment.M1 or PartyRolesConfig.Assignment.M2;
        return new(west ? (close ? 89.5f : 82.5f) : (close ? 110.5f : 117.5f), 100 + (support == west ? -3.5f : 3.5f));
    }

    private PartyRolesConfig.Assignment PartyRole(int slot)
    {
        var roles = Service.Config.Get<PartyRolesConfig>().SlotsPerAssignment(Raid);
        if (roles.Length != 8)
            return PartyRolesConfig.Assignment.Unassigned;
        var index = Array.IndexOf(roles, slot);
        return index < 0 ? PartyRolesConfig.Assignment.Unassigned : (PartyRolesConfig.Assignment)index;
    }

    public Plan GetPlan(int slot, Actor actor)
    {
        if (!Enabled || actor.IsDead || slot is < 0 or >= 8 || Stage == Step.Done)
            return default;
        var staging = Staging;
        var playerClone = staging?.PlayersBySlot[slot];
        var wurm = staging?.WurmsBySlot[slot];
        var role = PartyRole(slot);
        var stored = Module.FindComponent<IdyllicDreamPowerGusherSnakingKick>();
        var split = Module.FindComponent<IdyllicDreamArena>()?.State == 1;

        if (Stage <= Step.StoredAttacks && staging?.WurmsAssigned != true)
        {
            if (playerClone?.WantedRole is not { } wanted)
                return new(null, "Idyllic: wait for your player-clone tether", "identify");
            var name = wanted < Replication3Role.Defam1 ? "STACK" : "DEFAMATION";
            var quadrant = ((int)wanted % 4) switch { 0 => "NE", 1 => "SE", 2 => "SW", _ => "NW" };
            var target = staging!.WurmClones.FirstOrDefault(w => w.Shape != null && w.AssignedRole == wanted);
            if (target == null)
                return new(null, $"Your clone: {playerClone.Clock} — take the {quadrant} {name} tether when it appears", "identify");
            var destination = target.Actor.Position;
            if (target.Target != null && target.Target != actor)
                destination = WPos.Lerp(target.Actor.Position, target.Target.Position, 0.3f);
            return Checked(destination, $"{(target.Target == actor ? "Keep" : "Grab")} the {quadrant} {name} tether — then dodge the stored attacks", "tether", slot, actor);
        }

        // The first circle resolves before the cones. Keep the dodge instruction until all are gone.
        if ((Stage is Step.StoredAttacks or Step.Platforms) && stored is { Visible: true, WatchTeleport: false })
            return StoredDodge(slot, actor, role, "Stored attacks");
        if (Stage is Step.Tethers or Step.StoredAttacks or Step.Platforms || Stage == Step.CloneSequence && split)
            return Platform(slot, actor, role, Stage == Step.CloneSequence ? "Stay on your platform until it rejoins" : "Move to your platform; hold your spread position");

        if (Stage == Step.CloneSequence)
            return Clones(slot, actor, wurm);
        if (Stage == Step.Towers)
        {
            var towers = Module.FindComponent<IdyllicDreamElementalMeteor>();
            var assigned = towers?.GetAssignedTower(slot) ?? -1;
            if (towers != null && assigned >= 0 && assigned < towers.Towers.Count && assigned < towers.Meteors.Count)
            {
                var tower = towers.Towers[assigned];
                if (!tower.ForbiddenSoakers[slot])
                {
                    var element = towers.Meteors[assigned].Element;
                    var point = tower.Position;
                    var detail = "this includes your light-vulnerability swap";
                    if (element == Element.Wind)
                    {
                        var direction = (new WPos(point.X < 100 ? 114 : 86, 100) - point).Normalized();
                        point += direction * 1.2f;
                        if (!Arena.InBounds(point + direction * 23.5f))
                            return new(null, "WIND tower: no validated landing on the other platform", "uncertain");
                        detail = "stand on the green circle to be knocked onto the other platform";
                    }
                    else if (element == Element.Dark)
                    {
                        point += new WDir(0, point.Z < 100 ? -1.2f : 1.2f);
                        detail = "stand on the outer edge to aim the laser away from your party";
                    }
                    return Checked(point, $"Soak your {element} tower — {detail}", "tower", slot, actor);
                }
                return new(null, "Your assigned tower conflicts with your debuff — check the tower swap", "uncertain");
            }
            return Platform(slot, actor, role, "Return to your true light-party platform; wait for your tower assignment");
        }
        if (Stage == Step.Elements)
        {
            var soak = Module.FindComponent<IdyllicDreamSharedState>()?.GetTowerSoak(slot);
            if (actor.FindStatus((uint)SID.HotBlooded) != null)
                return new(Clear(actor.Position, slot, actor) ? actor.Position : null, "FIRE: stop moving until Pyretic ends", "hold");
            if (soak is { element: Element.Wind, towerIndex: >= 0 } wind && (actor.Position.X < 100) == (wind.position.X < 100))
                return new(null, "WIND: let the knockback carry you across, then move to the inner edge", "element");
            if (Module.FindComponent<LindwurmsPortent>()?.PersonalPosition(slot) is { } point)
                return Checked(point, $"{soak?.element}: take your near/far cone position — hold for the bait", "portent", slot, actor);
            if (soak is { towerIndex: >= 0 } memory)
            {
                var text = memory.element switch
                {
                    Element.Wind => "WIND: stay in your tower for the knockback to the other platform",
                    Element.Dark => "DOOM: aim the line away from the party; wait for your cone position",
                    Element.Earth => "EARTH: move out of the delayed puddle, then take your cone position",
                    _ => "FIRE: stop for Pyretic, then take your cone position"
                };
                if (memory.element == Element.Wind)
                {
                    if ((actor.Position.X < 100) == (memory.position.X < 100))
                        return new(null, "WIND: let the knockback carry you across, then move to the inner edge", "element");
                    return Checked(new(actor.Position.X < 100 ? 91 : 109, 100), "WIND: stay on your new platform, at the inner edge for the cone bait", "element", slot, actor);
                }
                return new(null, text, "element");
            }
            return new(null, "Resolve your tower effect; waiting for a recorded tower assignment", "identify");
        }
        if (Stage is Step.Reenactment1 or Step.Reenactment2)
        {
            if (split)
                return new(null, "Wait for the platforms to rejoin, then move to your clone stack", "wait-platform");
            return Reenactment(slot, actor, Stage == Step.Reenactment1 ? 1 : 2);
        }
        if (Stage is Step.PortalDodge or Step.FinalDodge)
            return StoredDodge(slot, actor, PartyRolesConfig.Assignment.Unassigned, Stage == Step.FinalDodge ? "Final stored attack" : "Dodge on the safe platform");
        return new(null, "Watch which clone enters the portal — keep your current platform until the replay instruction", "portal-memory");
    }

    private Plan Platform(int slot, Actor actor, PartyRolesConfig.Assignment role, string instruction)
    {
        if (role == PartyRolesConfig.Assignment.Unassigned)
            return new(null, "Set your MT/OT/H1/H2/M1/M2/R1/R2 party role for your G1/G2 platform marker", "missing-role");
        return Checked(PlatformSpot(role), $"{instruction}: G{((int)role % 2 == 0 ? 1 : 2)} {((int)role % 2 == 0 ? "WEST" : "EAST")} — supports left, DPS right; melee close", "platform", slot, actor);
    }

    private Plan StoredDodge(int slot, Actor actor, PartyRolesConfig.Assignment role, string text)
    {
        if (Module.FindComponent<IdyllicDreamPowerGusherSnakingKick>() is not { Visible: true } stored || stored.ActiveAOEs(slot, actor).Length == 0)
            return new(null, "Waiting for the stored attack pattern", "identify");
        if (Stage <= Step.Platforms && role == PartyRolesConfig.Assignment.Unassigned)
            return new(null, "Set your party role for the G1 west / G2 east cone dodge", "missing-role");
        WPos? best = null; var score = float.MaxValue;
        foreach (var x in new float[] { 86, 88, 90, 110, 112, 114 })
            foreach (var z in new float[] { 88, 90, 92, 96, 100, 104, 108, 110, 112 })
            {
                var point = new WPos(x, z);
                if (role != PartyRolesConfig.Assignment.Unassigned && (x < 100) != ((int)role % 2 == 0) || !Clear(point, slot, actor))
                    continue;
                var distance = (point - actor.Position).LengthSq();
                if (distance < score) { best = point; score = distance; }
            }
        return best is { } p ? new(p, $"{text}: {(p.Z < 100 ? "NORTH" : "SOUTH")} / {(p.X < 100 ? "WEST" : "EAST")} green pocket — hold until the attacks finish", "dodge")
            : new(null, "Stored attacks: no validated pocket yet — follow the live danger zones", "uncertain");
    }

    private Plan Clones(int slot, Actor actor, IdyllicDreamStaging.WurmClone? own)
    {
        if (own == null || Module.FindComponent<IdyllicDreamWurmStackSpread>() is not { } sequence)
            return new(null, "Waiting for your locked clone tether", "identify");
        if (sequence.Stored.Count == 0)
            return new(null, "Clone sequence finished — return to your true light-party platform", "wait-towers");
        var order = sequence.Stored.Min(e => e.Order);
        var active = sequence.Stored.Where(e => e.Order == order).ToArray();
        var east = EastGroup(own.AssignedRole);
        var defams = active.Where(e => e.Shape == CloneShape.Spread).ToArray();
        if (defams.Length > 0)
        {
            if (defams.Any(e => e.Target == actor))
                return Checked(DefamationSpot(east), $"Defamation {order / 2 + 1}: go {(east ? "NORTHEAST" : "NORTHWEST")} to the edge — hold until YOUR hit resolves", "defamation", slot, actor);
            foreach (var z in new float[] { 108, 110, 112, 114, 116, 118 })
            {
                var point = new WPos(100, z);
                if (Clear(point, slot, actor))
                    return new(point, $"Avoid defamations: wait SOUTH — next join the {(east ? "EAST" : "WEST")} stack", "avoid-defamation");
            }
            // Keep the usual center lane first. When occupied, search the near edge of the
            // same southern pocket on the player's assigned stack side before crossing over.
            if (M12Readability.Enabled)
                for (var x = 1; x <= 5; ++x)
                    for (var z = 108; z <= 118; ++z)
                        for (var side = 1; side >= -1; side -= 2)
                        {
                            var point = new WPos(100 + (east ? x : -x) * side, z);
                            if (Clear(point, slot, actor) && M12Readability.Clear(Module, slot, actor, point))
                                return new(point, $"Avoid defamations: wait SOUTH — next join the {(east ? "EAST" : "WEST")} stack", "avoid-defamation");
                        }
            return new(null, "Defamations overlap the south pocket — move clear of the marked players", "uncertain");
        }
        var target = active.FirstOrDefault(e => e.Shape == CloneShape.Stack && Staging!.WurmClones.Any(w => w.Actor == e.Source && EastGroup(w.AssignedRole) == east)).Target;
        if (target == null || target.IsDead)
            return new(null, $"{(east ? "EAST" : "WEST")} stack target missing — check the live stack", "uncertain");
        var spot = target == actor ? StackSpot(east) : target.Position;
        // The carrier often starts south of center or even in the opposite half.
        // Keep tracking the real stack, but do not infer its assignment from the carrier's X.

        return Checked(spot, $"Stack {order / 2 + 1}: {(target == actor ? "bring your stack" : "join the stack")} {(east ? "EAST (2)" : "WEST (4)")} — stay until the hit", "stack", slot, actor) with { StackEast = east };
    }

    private Plan Reenactment(int slot, Actor actor, int wave)
    {
        var towers = Module.FindComponent<IdyllicDreamHeavySlamPlayer>();
        if (towers == null || towers.Towers.Count == 0)
            return new(null, $"Reenactment {wave}: waiting for the replayed clone stacks", "identify");
        // DN uses the clockwise stack for tanks and the counterclockwise one for the party.
        // Move both groups toward the gap between the two stacks, inside their five-yalm radius.
        var candidates = towers.Towers.Where(t => t.Position.X >= 99 && t.Position.Z <= 112).OrderBy(t => MathF.Atan2(t.Position.X - 100, 100 - t.Position.Z)).ToArray();
        if (candidates.Length != 2)
            return new(null, "Replayed clone layout differs from DN — use the live stack markers", "uncertain");
        var tower = actor.Role == Role.Tank ? candidates[^1] : candidates[0];
        var radial = (tower.Position - Center).Normalized();
        var clockwise = new WDir(-radial.Z, radial.X);
        foreach (var offset in new float[] { 2.5f, 3, 3.5f, 4 })
        {
            var p = tower.Position + clockwise * (actor.Role == Role.Tank ? -offset : offset);
            if (Clear(p, slot, actor) && (p - tower.Position).Length() < 4.5f)
                return new(p, $"Reenactment {wave}: {(actor.Role == Role.Tank ? "TANK stack" : "PARTY stack")} — toward the gap between the clones; stay inside your stack", "reenactment");
        }
        return new(null, "Replayed defamations cover the stack destination — no validated green spot", "uncertain");
    }

    private Plan Checked(WPos point, string text, string stage, int slot, Actor actor)
        => Clear(point, slot, actor) ? new(point, text, stage) : new(null, text + " — destination is currently covered; dodge first", "covered",
            M12Readability.Enabled && Arena.InBounds(point) ? point : null);

    public bool Clear(WPos point, int slot, Actor actor)
    {
        if (!Arena.InBounds(point)) return false;
        foreach (var component in Module.Components)
        {
            if (component is Components.GenericAOEs aoes)
                foreach (ref readonly var aoe in aoes.ActiveAOEs(slot, actor))
                    if (aoe.Risky && aoe.Shape.Distance(aoe.Origin, aoe.Rotation).Distance(point) < 0.5f) return false;
            if (component is IdyllicDreamWurmStackSpread ss)
                foreach (var spread in ss.Spreads)
                    if (spread.Target != actor && !spread.Target.IsDead && point.InCircle(spread.Target.Position, 20.5f)) return false;
        }
        return true;
    }

    public WPos? PersonalDestination(int slot, Actor actor)
    {
        var plan = GetPlan(slot, actor);
        return plan.Position ?? plan.Blocked;
    }
    public bool PersonalDestinationBlocked(int slot, Actor actor) => GetPlan(slot, actor).Blocked != null;
    private void BetaHints(int slot, Actor actor, TextHints hints, Plan plan)
    {
        var east = plan.StackEast ?? (plan.Position?.X > 100);
        var now = plan.Stage switch
        {
            "tether" => plan.Instruction.Split(" — ")[0].ToUpperInvariant(),
            "identify" => plan.Instruction,
            "dodge" => "DODGE AT YOUR GREEN CIRCLE",
            "platform" => $"YOUR PLATFORM — {(east ? "EAST" : "WEST")}",
            "defamation" => $"YOUR DEFAMATION — {(east ? "NORTHEAST" : "NORTHWEST")}",
            "avoid-defamation" => "WAIT SOUTH — AVOID DEFAMATIONS",
            "stack" => $"JOIN {(east ? "EAST" : "WEST")} STACK",
            "tower" => plan.Instruction.Split('—')[0].Trim().ToUpperInvariant(),
            "hold" => "STOP MOVING — PYRETIC",
            "portent" => "TAKE YOUR CONE-BAIT POSITION",
            "wait-towers" => "RETURN TO YOUR LIGHT-PARTY PLATFORM",
            "wait-platform" => "WAIT — PLATFORMS MUST REJOIN",
            "portal-memory" => "WATCH PORTAL — KEEP YOUR PLATFORM",
            "reenactment" => actor.Role == Role.Tank ? "YOUR TANK STACK" : "YOUR PARTY STACK",
            "missing-role" => "SET YOUR PARTY ROLE FOR A PERSONAL SPOT",
            "covered" => "DODGE FIRST — YOUR DESTINATION IS COVERED",
            "uncertain" => plan.Instruction,
            "element" => plan.Instruction,
            _ => "WAIT FOR YOUR ASSIGNMENT"
        };
        var next = plan.Stage switch
        {
            "tether" => "Tether locks, then dodge the stored attacks",
            "dodge" => "Wait for every stored attack to finish",
            "platform" => "Hold your personal spread position",
            "defamation" => "Wait for YOUR hit before rejoining",
            "avoid-defamation" => plan.Instruction.Contains("EAST") ? "Join EAST stack after the defamations" : "Join WEST stack after the defamations",
            "stack" => plan.Instruction.Contains("bring your stack") ? "Bring your stack to the circle" : "Follow the marked player until the hit",
            "covered" => plan.Blocked.HasValue ? "Red marks your destination. Wait for it to clear" : "Move clear of the danger",
            "reenactment" => "Stay until the stack hits",
            "tower" => plan.Instruction.Contains("knocked") ? "Knockback carries you to the other platform" : plan.Instruction.Contains("laser") ? "Aim the laser away from the party" : "Resolve your tower effect",
            "hold" => "Move only after Pyretic expires",
            _ => (string?)null
        };
        DateTime? impact = null;
        if (plan.Stage == "hold") impact = actor.FindStatus((uint)SID.HotBlooded)?.ExpireAt;
        if (plan.Stage == "tower" && Module.FindComponent<IdyllicDreamElementalMeteor>() is { } towers)
        {
            var i = towers.GetAssignedTower(slot);
            if (i >= 0 && i < towers.Towers.Count) impact = towers.Towers[i].Activation;
        }
        if (plan.Stage is "defamation" or "avoid-defamation" or "stack" && Module.FindComponent<IdyllicDreamWurmStackSpread>() is { Stored.Count: > 0 } sequence)
            impact = sequence.Stored.Min(e => e.Activation);
        M12Readability.Show(Module, slot, actor, hints, now, next, plan.Position, impact, priority: plan.Stage == "hold" ? 100 : 20, hold: plan.Stage is not ("hold" or "tether"));
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var plan = GetPlan(slot, actor);
        if (M12Readability.Enabled)
        { if (!string.IsNullOrEmpty(plan.Instruction)) BetaHints(slot, actor, hints, plan); return; }
        if (!string.IsNullOrEmpty(plan.Instruction))
            hints.Add(plan.Instruction, plan.Stage is "uncertain" or "covered" or "missing-role" || plan.Position is { } p && !actor.Position.InCircle(p, 1));
    }
    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (M12Readability.Enabled)
        {
            var plan = GetPlan(pcSlot, pc);
            var label = plan.Stage switch { "tether" => "YOUR TETHER", "stack" => "YOUR STACK", "avoid-defamation" => "WAIT SOUTH", _ => "YOUR SPOT" };
            M12Readability.Draw(Module, pcSlot, pc, plan.Position ?? plan.Blocked, label, plan.Stage != "tether", prominent: true, blocked: plan.Blocked.HasValue);
            return;
        }
        if (GetPlan(pcSlot, pc).Position is { } p)
        {
            Arena.ZoneCircleOutline(p, 0.75f, Colors.Safe);
            Arena.AddLine(pc.Position, p, Colors.Safe);
        }
    }
}
