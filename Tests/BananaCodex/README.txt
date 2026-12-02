M12S replication regression evidence

replication1-formations.json contains 85 complete second-volley formations from
six saved recordings, found while scanning 13 recordings through 2026-11-24.
Each row records the two fire origins, two dark origins, and eight Winged Scourge
origins/rotations. Inner/outer ordering uses distance from arena center. Sources
are cast-resolution records with actor positions from the raw replay, not learned
safe-position averages. Incomplete formations are excluded from this fixture.

replication2-events.json contains 47 Firefall windows from the same corpus,
including all seven November 24 windows. Rows identify source recording/time and
retain observed cast starts, resolutions, target locations and relative timing.
Some windows end early because the party wiped; they are not successful clears.

The tests compile the production personal guide, Rep1 assignment component,
Rep1 solver and Mana Burst prediction directly. Framework stand-ins provide
actors, party data, config, drawing and generic AOEs. Rep1 tests drive first
casts, statuses, clone splitting, final dashes, complete cone patterns and
second-volley status changes through those actual components. Geometry tests
expand both fire pairs to eight players, check nearest targets and hit counts,
and test all captured patterns plus cardinal rotations. Rep2 tests check both
four-player stacks, early facing, all-party cone clearance, near/far pairs,
farthest bait changes, partial resolution and obstructed movement lines.

Strategy reference: https://raidplan.io/plan/jaakesbessc2uv7h
Public data revision 2, downloaded 2026-11-30. Slide 21 positions cone holders
inside the boss ring facing the boss, on the inner edge of two separated stacks.
Slides 24-28 distinguish inner stack baiters, outer cone baiters and the remaining
four players at the west boss ring. The diagram is D-up, so offsets are rotated
to true north before use. Coordinates are conservative implementation templates,
not claims of exact game-unit measurements from diagram pixels. The original
raidplan is used for these positions; cactbot's cone opening direction labels
differ in the inspected snapshot and are not treated as coordinate ground truth.

Limits: this suite uses component/event and geometric validation. The separate
ReplicationReplay suite also executes the built module on complete raw recordings.
Neither is an in-game visual test. A safe facing checks current living player
positions, not their future movement. Replay routes use pending impact positions,
arrival times, a snapshot margin, arena bounds and the boss ring; impossible
routes are withheld while a validated destination remains visible. No
automatic player movement or rotation is added. Existing Static/DN Rep1 solvers
are retained; the new formation solver applies to Clone Relative.
