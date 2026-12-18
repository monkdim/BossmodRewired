-- Each scope uses a different keyed digest. No join key between duties, features or days.
CREATE TABLE IF NOT EXISTS sightings (
  period TEXT NOT NULL,
  metric TEXT NOT NULL,
  digest TEXT NOT NULL,
  PRIMARY KEY(period,metric,digest)
) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS totals (
  period TEXT NOT NULL,
  metric TEXT NOT NULL,
  n INTEGER NOT NULL,
  PRIMARY KEY(period,metric)
) WITHOUT ROWID;
