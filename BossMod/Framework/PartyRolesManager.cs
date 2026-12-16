namespace BossMod;

// manager that handles automatic party role assignment when entering duties
public sealed class PartyRolesManager : IDisposable
{
    private readonly WorldState _ws;
    private readonly PartyRolesConfig _config;
    private readonly EventSubscriptions _subscriptions;
    private ushort _lastZone;
    private bool _pendingAutoAssign;
    private DateTime _autoAssignDeadline;

    private readonly (ulong Id, Class Job)[] _assigned = new (ulong, Class)[PartyState.MaxPartySize];
    private PartyRolesConfig.Assignment _lastPreference;
    private bool _hasPlan;
    private bool _eightPlayerDuty;

    private static bool IsEightPlayerDuty(uint id)
        => id != 0 && Service.LuminaRow<Lumina.Excel.Sheets.ContentFinderCondition>(id)?.ContentMemberType.ValueNullable
            is { MembersPerParty: 8, PartyCount: 1 };

    private void UpdateFullParty()
    {
        if (_config.StaticControlled(nameof(PartyRolesConfig.Assignments)))
        {
            _hasPlan = false;
            return;
        }
        var party = _ws.Party;
        var changed = !_hasPlan || _lastPreference != _config.PreferredAutoAssignedRole;
        for (var i = 0; i < PartyState.MaxPartySize; ++i)
        {
            var id = party.Members[i].ContentId;
            if (id == 0 || party[i] is not { InCombat: false, Type: ActorType.Player } pc || pc.Role == Role.None)
                return;
            changed |= _assigned[i] != (id, pc.Class);
        }
        if (!changed) return;

        // Remember even an unsupported composition until the jobs or roster change.
        // Incomplete rosters and combat return above and are retried on the next frame.
        for (var i = 0; i < PartyState.MaxPartySize; ++i)
            _assigned[i] = (party.Members[i].ContentId, party[i]!.Class);
        _lastPreference = _config.PreferredAutoAssignedRole;
        _hasPlan = true;
        _config.TryAssignFullParty(party);
    }

    public PartyRolesManager(WorldState ws)
    {
        _ws = ws;
        _config = Service.Config.Get<PartyRolesConfig>();
        _lastZone = ws.CurrentZone;
        _eightPlayerDuty = IsEightPlayerDuty(ws.CurrentCFCID);

        _subscriptions = new(
            ws.CurrentZoneChanged.Subscribe(OnZoneChanged)
        );
    }

    public void Dispose()
    {
        _subscriptions.Dispose();
    }

    public void Update()
    {
        if (_config.AlwaysAssignEightPlayerDuties && _eightPlayerDuty)
        {
            _pendingAutoAssign = false;
            UpdateFullParty();
            return;
        }
        _hasPlan = false;
        if (!_pendingAutoAssign)
            return;

        // check if we've exceeded the deadline
        if (_ws.CurrentTime >= _autoAssignDeadline)
        {
            Service.Log($"[PartyRoles] Auto-assign timeout reached, assigning with current party state");
            _config.AutoAssignRoles(_ws.Party);
            _pendingAutoAssign = false;
            return;
        }

        // check if all party members have valid actors
        var allValid = true;
        for (var i = 0; i < PartyState.MaxPartySize; ++i)
        {
            ref var m = ref _ws.Party.Members[i];
            if (m.IsValid() && m.ContentId != default)
            {
                var actor = _ws.Party[i];
                if (actor == null)
                {
                    allValid = false;
                    break;
                }
            }
        }

        if (allValid)
        {
            Service.Log($"[PartyRoles] All party members valid, auto-assigning roles");
            _config.AutoAssignRoles(_ws.Party);
            _pendingAutoAssign = false;
        }
    }

    /// <summary>The game's own flag for extreme, savage and ultimate content.</summary>
    private static bool IsHighEndDuty(uint cfcId)
        => cfcId != default && (Service.LuminaRow<Lumina.Excel.Sheets.ContentFinderCondition>(cfcId)?.HighEndDuty ?? false);

    private void OnZoneChanged(WorldState.OpZoneChange op)
    {
        _pendingAutoAssign = false;
        _hasPlan = false;
        _eightPlayerDuty = IsEightPlayerDuty(op.CFCID);
        if (!_config.AutoAssignOnDutyEnter || _config.AlwaysAssignEightPlayerDuties && (_eightPlayerDuty || op.CFCID == 0))
        {
            _lastZone = op.Zone;
            return;
        }

        // High-end duties are where people assign roles deliberately, and where guessing them wrong is worst:
        // an auto-assignment silently overwriting a raid's agreed layout mid-prog is a bad trade for saving a
        // few clicks. Everything else is roulette content nobody is going to assign by hand.
        if (_config.SkipAutoAssignInHighEndDuties && IsHighEndDuty(_ws.CurrentCFCID))
        {
            Service.Log("[PartyRoles] High-end duty, leaving role assignments alone");
            _lastZone = op.Zone;
            return;
        }

        if (_lastZone != op.Zone && _lastZone != 0)
        {
            Service.Log($"[PartyRoles] Entering duty, scheduling auto-assign roles");
            _pendingAutoAssign = true;
            _autoAssignDeadline = _ws.CurrentTime.AddSeconds(5d); // 5 second timeout
        }

        _lastZone = op.Zone;
    }
}
