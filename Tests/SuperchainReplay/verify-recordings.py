"""Compare emitted predictions and personal markers with independent recorded attack events.
Usage: python verify-recordings.py <probe-output.json> [...]
"""
import json, math, sys
from datetime import datetime

def danger(event, point):
    action = event['data']['action']
    origin = event['caster']['pos']
    dx, dz = point[0] - origin[0], point[1] - origin[1]
    distance = math.hypot(dx, dz)
    if action == 46337:
        return distance < 8
    if action == 46338:
        return 5 < distance < 60
    angle = math.atan2(dx, dz) - event['caster']['rot']
    return distance < 40 and math.cos(angle) > math.cos(math.pi / 3)

reports = []
for path in sys.argv[1:]:
    rows = json.load(open(path, encoding='utf-8-sig'))
    events = [r for r in rows if r['kind'] == 'event' and r['data']['action'] in [46337, 46338, 46339, 46340]]
    errors, groups = [], []
    for event in events:
        best = event['data']['best']
        if best is None or best['distance'] > 1 or abs(best['timing']) > .35:
            errors.append({'at': event['at'], 'prediction': best})
        if not groups or (datetime.fromisoformat(event['at']) - datetime.fromisoformat(groups[-1][0]['at'])).total_seconds() > .5:
            groups.append([])
        groups[-1].append(event)
    checked = 0
    for group in groups:
        # Use the complete pre-wave marker, not transient state between same-frame packets.
        for player in group[0]['players']:
            plan = player.get('plan')
            if not plan or plan.get('point') is None:
                continue
            checked += 1
            if any(danger(event, plan['point']) for event in group):
                errors.append({'at': group[0]['at'], 'slot': player['slot'], 'unsafeMarker': plan})
    stats = json.load(open(path + '.checks.json'))
    errors.extend(stats['errors'])
    reports.append({'recording': path, 'attackPredictions': len(events), 'waveGroups': len(groups),
                    'markersAgainstRecordedAttacks': checked, 'frameMarkerChecks': stats['safeChecks'],
                    'maxTimingError': max((abs(e['data']['best']['timing']) for e in events if e['data']['best']), default=0), 'errors': errors})
print(json.dumps(reports, indent=2))
sys.exit(any(r['errors'] for r in reports))
