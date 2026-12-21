-- The daily drop: one row per player per day (UTC, yyyy-MM-dd), holding their best score that day.
-- Rows older than a week are pruned when new daily scores arrive.
CREATE TABLE daily_scores (
  day         TEXT    NOT NULL,
  id_hash     TEXT    NOT NULL,
  name        TEXT    NOT NULL,
  score       INTEGER NOT NULL,
  updated_at  INTEGER NOT NULL, -- when the day's best was set (ms), breaks ties
  last_submit INTEGER NOT NULL, -- last accepted submission (ms), for throttling
  PRIMARY KEY (day, id_hash)
) STRICT;

CREATE INDEX daily_scores_rank ON daily_scores (day, score DESC, updated_at ASC);
