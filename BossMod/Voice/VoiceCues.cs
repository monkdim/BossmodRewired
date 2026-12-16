namespace BossMod;

public enum VoiceGroup { Universal, M12S, Reaction }

public sealed record VoiceCue(string Id, int Priority, VoiceGroup Group, string Trigger, string Sassy, string Serious)
{
    public static readonly VoiceCue[] All =
    [
        new("stack", 74, VoiceGroup.Universal, "Stack", "Get in, loser. We're stacking.", "Stack with the group."),
        new("spread", 76, VoiceGroup.Universal, "Personal spread", "Spread, bitch. I need space.", "Spread out."),
        new("move", 80, VoiceGroup.Universal, "Move or get hit", "Move your ass!", "Move now."),
        new("freeze", 98, VoiceGroup.Universal, "Stop moving", "Freeze, diva.", "Stop moving."),
        new("stop", 99, VoiceGroup.Universal, "Stop everything", "Hands off the keyboard!", "Stop everything."),
        new("away", 92, VoiceGroup.Universal, "Look away", "Look away. He's ugly.", "Look away."),
        new("look", 90, VoiceGroup.Universal, "Face the eye", "Eyes on him, gorgeous.", "Face the eye."),
        new("dodge", 66, VoiceGroup.Universal, "Standing in danger", "Girl, the floor.", "Dodge."),
        new("bait", 77, VoiceGroup.Universal, "Take bait away", "Take that shit outside.", "Bait away."),
        new("avoid", 71, VoiceGroup.Universal, "In another player's hit", "That's their problem. Move.", "Avoid the marked player."),
        new("tower", 78, VoiceGroup.Universal, "Assigned tower", "Clock in. Tower duty.", "Soak your tower."),
        new("leave-tower", 82, VoiceGroup.Universal, "Forbidden tower", "Wrong tower, babe.", "Leave the tower."),
        new("knockback", 86, VoiceGroup.Universal, "Bad knockback landing", "Knockback! Mind the edge.", "Unsafe knockback."),
        new("raidwide", 44, VoiceGroup.Universal, "Raidwide cast", "Raidwide. Thoughts and prayers.", "Raidwide."),
        new("buster", 87, VoiceGroup.Universal, "Tankbuster on you", "Buster on you, big boy.", "Tankbuster on you."),
        new("provoke", 100, VoiceGroup.M12S, "Superchain tank swap", "Provoke, bitch!", "Provoke now."),
        new("shirk", 100, VoiceGroup.M12S, "Give aggro back", "Shirk that shit!", "Shirk now."),
        new("candy", 85, VoiceGroup.M12S, "Pop assigned orb", "Eat your candy, babe.", "Pop your marked orb."),
        new("no-candy", 93, VoiceGroup.M12S, "First candy taken", "One candy, bitch. ONE.", "No second candy."),
        new("leave-orbs", 83, VoiceGroup.M12S, "Leave orbs alone", "No snacks for you.", "Leave the orbs alone."),
        new("blocked", 96, VoiceGroup.M12S, "Assigned spot obstructed", "Red means wait, diva.", "Spot blocked. Dodge first."),
        new("inside", 84, VoiceGroup.M12S, "Curtain Call inside", "Inside the cone, babe.", "Spread inside the cone."),
        new("outside", 84, VoiceGroup.M12S, "Curtain Call outside", "Outside the cone. Boundaries!", "Spread outside the cone."),
        new("chain", 87, VoiceGroup.M12S, "Break your chain", "Break up with him!", "Break the chain."),
        new("chain-pair", 74, VoiceGroup.M12S, "Group for chain", "Find your situationship.", "Group for the chain."),
        new("cone-away", 84, VoiceGroup.M12S, "Aim cone away", "Point it away, bestie.", "Aim away from the party."),
        new("wrong-orb", 89, VoiceGroup.M12S, "Wrong Mortal Slayer orb", "Wrong ball, babe.", "Move off the wrong orb."),
        new("rep1", 77, VoiceGroup.M12S, "Initial clone bait", "Clone bait. Find your spot.", "Take your initial bait."),
        new("fire-pair", 81, VoiceGroup.M12S, "Fire pair", "Fire. Find your man.", "Fire pair together."),
        new("dark-spread", 81, VoiceGroup.M12S, "Dark spread", "Dark. Stay single.", "Dark spread."),
        new("tether", 80, VoiceGroup.M12S, "Take assigned tether", "Grab your leash, babe.", "Take your tether."),
        new("keep-tether", 73, VoiceGroup.M12S, "Correct tether", "That's yours. Keep it.", "Keep your tether."),
        new("no-tether", 82, VoiceGroup.M12S, "No tether assigned", "No strings attached, babe.", "Take no tether."),
        new("face", 91, VoiceGroup.M12S, "Align cone", "Red line on green, queen.", "Align red with green."),
        new("separate", 92, VoiceGroup.M12S, "No clear cone direction", "Back up. You're too close.", "Separate from the party."),
        new("route", 82, VoiceGroup.M12S, "Route to stack", "Go around, not through his ass.", "Follow green to your stack."),
        new("wait-route", 89, VoiceGroup.M12S, "No safe route yet", "Hold up. Traffic's a bitch.", "Wait for a clear route."),
        new("cleanse", 96, VoiceGroup.M12S, "Doom cleanse available", "Esuna, bitch!", "Cleanse Doom."),
        new("pyretic", 99, VoiceGroup.M12S, "Idyllic fire stop", "Pyretic. Don't you dare move.", "Pyretic. Stop moving."),
        new("east", 77, VoiceGroup.M12S, "East platform", "East platform, diva.", "East platform."),
        new("west", 77, VoiceGroup.M12S, "West platform", "West platform, diva.", "West platform."),
        new("east-stack", 81, VoiceGroup.M12S, "East stack", "Stack east, babes.", "East stack."),
        new("west-stack", 81, VoiceGroup.M12S, "West stack", "Stack west, babes.", "West stack."),
        new("defam", 85, VoiceGroup.M12S, "Personal defamation", "Big circle. Get the fuck out.", "Take defamation out."),
        new("cone-bait", 78, VoiceGroup.M12S, "Cone bait position", "Time to bait, babe.", "Take your cone bait."),
        new("clip", 12, VoiceGroup.Reaction, "Personal spread hit a teammate", "What the fuck?!", "Spread clipped a teammate."),
        new("wipe", 5, VoiceGroup.Reaction, "Whole party down", "Same time next Tuesday?", "Party down."),
    ];
    public static readonly IReadOnlyDictionary<string, VoiceCue> ById = All.ToDictionary(c => c.Id, StringComparer.OrdinalIgnoreCase);
}
