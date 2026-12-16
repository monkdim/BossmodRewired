using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using System.Text.Json;

namespace BossMod;

public sealed class StaticSyncService : IDisposable
{
    public sealed record Marker(Actor Actor, WPos Destination, int Role, bool IsLocal, bool Blocked = false);
    public static StaticSyncService? Instance { get; private set; }
    public static bool CanEditSharedSettings => Instance is { IsLeader: true, InCombat: false };
    private readonly WorldState _ws;
    private readonly StaticSyncConfig _config = Service.Config.Get<StaticSyncConfig>();
    private StaticSyncClient? _client;
    private string _connection = "";
    private StaticPlan? _plan;
    private long _revision = -1, _applied = -1;
    private string _published = "";
    private string _status = "Not connected";
    private string _invite = "";
    private StaticPeer[] _peers = [];
    private Task<bool>? _creating;
    private (string Room, string Owner, string Member) _newRoom;
    private DateTime _nextPresence, _nextPublish, _lastMessage;
    private bool _wasCombat;
    private bool _wasConnected;
    public bool IsLeader => _config.OwnerKey.Length == 64;
    public bool InCombat => _ws.Party.WithoutSlot(true, true, true).Any(a => a.InCombat);
    public StaticSyncService(WorldState ws) { _ws = ws; Instance = this; }

    public void Update()
    {
        if (_creating is { IsCompleted: true } task)
        {
            _creating = null;
            if (task.IsCompletedSuccessfully && task.Result)
            {
                _config.Room = _newRoom.Room; _config.OwnerKey = _newRoom.Owner; _config.MemberKey = _newRoom.Member;
                _config.Enabled = true; _config.Modified.Fire();
            }
            else _status = "Could not create the static. Check the connection or try later.";
        }
        var connection = _config.Enabled ? _config.Room + "/" + _config.MemberKey + "/" + _config.OwnerKey : "";
        if (connection != _connection)
        {
            _client?.Dispose(); _client = null; _connection = connection; _wasConnected = false;
            StaticSettings.Restore(Service.Config); _plan = null; _applied = _revision = -1; _published = ""; _peers = [];
            if (_config.Enabled && StaticSyncProtocol.IsHex(_config.Room, 32) && StaticSyncProtocol.IsHex(_config.MemberKey, 64))
                _client = new(_config.Room, IsLeader ? _config.OwnerKey : _config.MemberKey);
        }
        if (_client == null) return;
        var now = DateTime.UtcNow;
        while (_client.TryRead(out var message))
        {
            if (message == null) continue;
            _lastMessage = now;
            if (message.Type == "leadership" && message.OwnerKey is { } owner && (owner.Length == 0 || StaticSyncProtocol.IsHex(owner, 64)))
            { _config.OwnerKey = owner; _config.Modified.Fire(); return; }
            if (message.Type == "presence") { _peers = message.Members ?? []; continue; }
            if (message.Type == "error") { _status = message.Error ?? "Static sync error"; _published = ""; _nextPublish = now.AddSeconds(5); continue; }
            if (message.Type != "snapshot" || message.Protocol != StaticSyncProtocol.Version || message.Revision < _revision) continue;
            _revision = message.Revision;
            if (message.Plan != null && (!StaticSyncProtocol.Valid(message.Plan) || StaticSettings.Decode(Service.Config, message.Plan.Settings) == null))
            { _status = "Shared plan is incompatible. Everyone must use the same plugin version."; _plan = null; continue; }
            _plan = message.Plan;
            _published = _plan == null ? "" : JsonSerializer.Serialize(_plan, StaticSyncProtocol.Json);
        }
        var combat = InCombat;
        if (_client.Connected && (!_wasConnected || now >= _nextPresence || combat != _wasCombat))
        {
            _client.Send(new { type = "presence", player = StaticSyncProtocol.PlayerKey(_config.MemberKey, _ws.Party.Members[0].ContentId), combat });
            _nextPresence = now.AddSeconds(10);
        }
        _wasConnected = _client.Connected; _wasCombat = combat;
        if (_plan != null)
        {
            if (!StaticSettings.MatchesParty(_plan, _ws.Party, _config.MemberKey))
            {
                // A substitution must not discard the leader's chosen strategy or edited roles.
                // Members fall back to their local setup until the leader publishes the new roster.
                if (!IsLeader) StaticSettings.Restore(Service.Config);
                _applied = -1;
                _status = "Party differs from the shared roster â€” leader must publish the new roles.";
            }
            else if (_applied != _revision && !combat)
            {
                if (StaticSettings.Apply(Service.Config, _plan, _ws.Party, _config.MemberKey))
                { _applied = _revision; _status = "Leader's mechanic settings and roles are active"; }
            }
            else if (_applied != _revision) _status = "Shared settings will apply after this pull";
        }
        if (IsLeader && _client.Connected && _revision >= 0 && !combat && now >= _nextPublish)
        {
            _nextPublish = now.AddSeconds(2);
            Publish();
        }
    }
    private void Publish()
    {
        var roles = Service.Config.Get<PartyRolesConfig>();
        var roster = _ws.Party.Members.Take(8).Where(m => m.IsValid()).ToArray();
        if (roster.Length == 0 || roster.Any(m => m.ContentId == 0 || roles[m.ContentId] == PartyRolesConfig.Assignment.Unassigned))
        { _status = "Leader: assign a unique role to every party member in Party roles assignment."; return; }
        var plan = new StaticPlan(StaticSyncProtocol.Version, StaticSyncProtocol.Build,
            roster.Select(m => new StaticRole(StaticSyncProtocol.PlayerKey(_config.MemberKey, m.ContentId), (int)roles[m.ContentId])).OrderBy(r => r.Role).ToArray(), StaticSettings.Capture(Service.Config));
        if (!StaticSyncProtocol.Valid(plan) || StaticSettings.Decode(Service.Config, plan.Settings) == null)
        { _status = "Leader: check for duplicate roles or invalid mechanic assignments."; return; }
        var text = JsonSerializer.Serialize(plan, StaticSyncProtocol.Json);
        if (text == _published) return;
        _client?.Send(new { type = "publish", revision = _revision, plan });
        _published = text; _status = "Sharing leader settings";
    }
    public void DrawSettings()
    {
        ImGui.TextWrapped("Works with 1â€“8 plugin users; non-plugin party members still have assigned roles. Only mechanic settings and roles are shared. Your display, opacity, beta guidance and automation choices stay yours.");
        ImGui.TextWrapped("Shared settings: M12S, FRU and TEA. Group destination drawings: verified M12S destinations. Player names and raw character IDs are not sent; room-specific fingerprints identify party members.");
        ImGui.TextWrapped(_client is { Connected: false } ? _client.Status : _status);
        if (_client != null) ImGui.TextUnformatted($"{(IsLeader ? "Leader" : "Member")} Â· {_peers.Select(p => p.Player).Distinct().Count()} connected Â· plan {_revision}");
        if (InCombat) ImGui.TextWrapped("Shared mechanic changes wait until the pull ends.");
        if (_config.GroupView && (!BossModule.WindowConfig.ProjectRadarInto3DWorld || !BossModule.WindowConfig.EnableTextIconBillboards))
        {
            ImGui.TextWrapped("Arena waymarks and overhead symbols need world projection and billboards enabled.");
            if (ImGui.Button("Enable arena waymarks and overhead symbols"))
            { BossModule.WindowConfig.ProjectRadarInto3DWorld = BossModule.WindowConfig.EnableTextIconBillboards = true; BossModule.WindowConfig.Modified.Fire(); }
        }
        if (_config.GroupView && BossModule.WindowConfig.WorldOverlayOpacityFactor == 0)
            ImGui.TextWrapped("Arena waymarks are hidden at 0% opacity. Raise In-world overlay opacity in the radar settings to see them.");
        if (_config.GroupView && Service.Config.Get<PartyRolesConfig>().AssignmentsPerSlot(_ws.Party).Length != 8)
            ImGui.TextWrapped("Party markers are waiting for all eight unique party roles. Set them in Party roles assignment.");
        using (ImRaii.Disabled(_creating != null || InCombat))
        {
            if (ImGui.Button("Create a private static"))
            {
                _newRoom = (StaticSyncProtocol.NewKey(16), StaticSyncProtocol.NewKey(), StaticSyncProtocol.NewKey());
                _creating = StaticSyncClient.Create(_newRoom.Room, _newRoom.Owner, _newRoom.Member);
                _status = "Creating static";
            }
            ImGui.InputText("Invitation code", ref _invite, 256, ImGuiInputTextFlags.Password);
            if (ImGui.Button("Join static"))
            {
                var pieces = _invite.Trim().Split('.');
                if (pieces.Length == 3 && pieces[0] == "BMR1" && StaticSyncProtocol.IsHex(pieces[1], 32) && StaticSyncProtocol.IsHex(pieces[2], 64))
                {
                    _config.Room = pieces[1]; _config.MemberKey = pieces[2]; _config.OwnerKey = ""; _config.Enabled = true;
                    _config.Modified.Fire(); _invite = "";
                }
                else _status = "Invalid invitation code";
            }
        }
        if (_config.Room.Length > 0)
        {
            if (ImGui.Button("Copy private invitation")) ImGui.SetClipboardText("BMR1." + _config.Room + "." + _config.MemberKey);
            ImGui.SameLine();
            if (ImGui.Button("Leave and restore my settings")) { _config.Enabled = false; _config.Modified.Fire(); Update(); }
        }
        if (IsLeader)
        {
            ImGui.TextWrapped("Edit Party roles assignment and the supported encounter settings normally. Changes are shared automatically between pulls. Everyone keeps their original settings when leaving.");
            using var disabled = ImRaii.Disabled(InCombat || _client?.Connected != true);
            foreach (var (slot, actor) in _ws.Party.WithSlot(true))
            {
                if (slot is <= 0 or >= 8) continue;
                var key = StaticSyncProtocol.PlayerKey(_config.MemberKey, _ws.Party.Members[slot].ContentId);
                if (_peers.Count(p => p.Player == key) == 1 && ImGui.Button($"Make {actor.Name} the static leader##{slot}"))
                    _client?.Send(new { type = "handoff", target = key });
            }
        }
    }
    public List<Marker> GroupMarkers(BossModule module, int localSlot)
    {
        List<Marker> result = [];
        if (!_config.GroupView || !ReferenceEquals(module.WorldState, _ws)) return result;
        // Solo use means the only plugin user in a party: no room/server is necessary.
        if (_config.Enabled && (_plan == null || _applied != _revision || _client?.Connected != true
            || DateTime.UtcNow - _lastMessage > TimeSpan.FromSeconds(30))) return result;
        var roles = Service.Config.Get<PartyRolesConfig>();
        if (roles.AssignmentsPerSlot(_ws.Party).Length != 8) return result;
        foreach (var (slot, actor) in module.Raid.WithSlot())
        {
            if (slot >= 8 || actor.IsDead) continue;
            var role = (int)roles[_ws.Party.Members[slot].ContentId];
            if (role >= 8 || M12Readability.Destination(module, slot, actor) is not { } destination) continue;
            result.Add(new(actor, destination, role, slot == localSlot, M12Readability.AssignedSpotBlocked(module, slot, actor, destination)));
        }
        return result;
    }
    public void DrawGroup(BossModule module, int localSlot)
    {
        string[] labels = ["A Â· MT", "B Â· OT", "C Â· H1", "D Â· H2", "1 Â· M1", "2 Â· M2", "3 Â· R1", "4 Â· R2"];
        var markers = GroupMarkers(module, localSlot);
        foreach (var marker in markers)
        {
            var color = marker.Blocked ? Colors.Danger : marker.IsLocal ? Colors.Safe : 0xffdfb676u;
            module.Arena.TextWorld(marker.Actor.Position + new WDir(0, 1.2f), labels[marker.Role], color);
            var symbol = "[" + "ABCD1234"[marker.Role] + "]";
            module.Arena.TextWorldBillboard(new Vector3(marker.Actor.PosRot.X, marker.Actor.PosRot.Y + 2.8f, marker.Actor.PosRot.Z), symbol, color, 0xff000000, 2, .75f);
        }
        foreach (var group in GroupDestinations(markers))
        {
            var first = group[0]; // Your exact spot is the anchor if shared with other roles.
            var color = group.Any(m => m.Blocked) ? Colors.Danger : first.IsLocal ? Colors.Safe : 0xffdfb676u;
            module.Arena.ZoneCircle(first.Destination, 0.9f, (color & 0x00ffffffu) | 0x28000000u);
            module.Arena.ZoneCircleOutline(first.Destination, 0.9f, color);
            module.Arena.ZoneCircleOutline(first.Destination, 1.15f, color);
            var ownSymbol = "[" + "ABCD1234"[first.Role] + "]";
            module.Arena.WorldWaymark(first.Destination, ownSymbol + (first.IsLocal ? " YOU" : ""), color);
            var others = string.Join(" ", group.Skip(1).Select(m => "[" + "ABCD1234"[m.Role] + "]"));
            if (others.Length > 0) module.Arena.TextWorldBillboard(new Vector3(first.Destination.X, module.PrimaryActor.PosRot.Y + .25f, first.Destination.Z), others, color, 0xff000000, 2, .45f);
            var offset = 1.5f;
            if (first.IsLocal)
            {
                module.Arena.TextWorld(first.Destination + new WDir(0, offset), (first.Blocked ? "YOUR SPOT BLOCKED Â· " : "YOU Â· ") + labels[first.Role], color);
                offset += 1.2f;
            }
            foreach (var row in group.Where(m => !m.IsLocal).Chunk(3))
            {
                module.Arena.TextWorld(first.Destination + new WDir(0, offset), string.Join(" / ", row.Select(m => labels[m.Role])), 0xffdfb676u);
                offset += 1.2f;
            }
        }
    }
    public static List<List<Marker>> GroupDestinations(IEnumerable<Marker> markers)
    {
        List<List<Marker>> groups = [];
        foreach (var marker in markers.OrderByDescending(m => m.IsLocal).ThenBy(m => m.Role))
        {
            var group = groups.FirstOrDefault(g => g[0].Destination.InCircle(marker.Destination, 0.6f));
            if (group == null) groups.Add([marker]); else group.Add(marker);
        }
        return groups;
    }
    public void Dispose()
    {
        _client?.Dispose(); StaticSettings.Restore(Service.Config);
        if (Instance == this) Instance = null;
    }
}
