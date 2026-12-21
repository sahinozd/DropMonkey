-- One row per player, holding their best score.
-- id_hash is the SHA-256 of the player's secret id; the id itself is never stored.
CREATE TABLE players (
  id_hash     TEXT    PRIMARY KEY,
  name        TEXT    NOT NULL,
  score       INTEGER NOT NULL,
  updated_at  INTEGER NOT NULL, -- when the best score was set (ms), breaks ties
  last_submit INTEGER NOT NULL  -- last accepted submission (ms), for throttling
) STRICT;

CREATE INDEX players_rank ON players (score DESC, updated_at ASC);
