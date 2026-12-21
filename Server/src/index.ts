// Drop Monkey world scoreboard: a Cloudflare Worker in front of a D1 (SQLite) database.
//
//   GET  /api/scores   all-time top 100; with an X-Player-Id header, also marks the caller's own row
//   POST /api/scores   { playerId, name, score, seconds } -> { accepted, rank, best }
//   GET  /api/daily    today's daily drop top 100 (UTC day), as above plus { day }
//   POST /api/daily    { playerId, name, score, seconds, day } -> { accepted, rank, best }

import {
  DAILY_KEEP_DAYS,
  hashPlayerId,
  isValidDailyDay,
  isValidPlayerId,
  MAX_BODY_BYTES,
  MIN_SUBMIT_INTERVAL_MS,
  parseSubmission,
  TOP_COUNT,
  utcDay,
} from "./rules.ts";

export interface Env {
  DB: D1Database;
  SUBMIT_LIMIT: RateLimit;
  READ_LIMIT: RateLimit;
}

/**
 * A scoreboard: the all-time board keeps one row per player, the daily board one row per
 * player per day. `scope` narrows every query to the board's rows; ?1 is always the day.
 */
interface Board {
  table: "players" | "daily_scores";
  day: string | null;
  scope: string;
}

const allTime: Board = { table: "players", day: null, scope: "?1 IS NULL" };
const daily = (day: string): Board => ({ table: "daily_scores", day, scope: "day = ?1" });

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    try {
      return await handle(request, env);
    } catch (error) {
      console.error(error); // visible in the Cloudflare dashboard logs, never sent to the client
      return json({ error: "internal error" }, 500);
    }
  },
} satisfies ExportedHandler<Env>;

export async function handle(request: Request, env: Env, now = Date.now()): Promise<Response> {
  const url = new URL(request.url);
  if (url.pathname !== "/api/scores" && url.pathname !== "/api/daily") return json({ error: "not found" }, 404);
  const isDaily = url.pathname === "/api/daily";

  // Per-IP limits stop scripts from hammering the API or burning the free daily quota.
  const ip = request.headers.get("CF-Connecting-IP") ?? "unknown";
  if (request.method === "GET") {
    if (!(await env.READ_LIMIT.limit({ key: ip })).success) return json({ error: "slow down" }, 429);
    return getScores(request, env, isDaily ? daily(utcDay(now)) : allTime);
  }
  if (request.method === "POST") {
    if (!(await env.SUBMIT_LIMIT.limit({ key: ip })).success) return json({ error: "slow down" }, 429);
    return submitScore(request, env, isDaily, now);
  }
  return json({ error: "method not allowed" }, 405, { Allow: "GET, POST" });
}

async function getScores(request: Request, env: Env, board: Board): Promise<Response> {
  const { results } = await env.DB
    .prepare(`SELECT name, score FROM ${board.table} WHERE ${board.scope} ORDER BY score DESC, updated_at ASC LIMIT ?2`)
    .bind(board.day, TOP_COUNT)
    .all<{ name: string; score: number }>();

  // The player id is a secret, so it travels in a header rather than the URL (URLs end up in logs).
  let myRank: number | null = null;
  const playerId = request.headers.get("X-Player-Id");
  if (isValidPlayerId(playerId)) {
    const me = await env.DB
      .prepare(`SELECT score, updated_at FROM ${board.table} WHERE ${board.scope} AND id_hash = ?2`)
      .bind(board.day, await hashPlayerId(playerId))
      .first<{ score: number; updated_at: number }>();
    if (me) myRank = await rankOf(env, board, me.score, me.updated_at);
  }

  const top = results.map((row, i) => ({ rank: i + 1, name: row.name, score: row.score, me: i + 1 === myRank }));
  return json(board.day ? { day: board.day, top, myRank } : { top, myRank });
}

async function submitScore(request: Request, env: Env, isDaily: boolean, now: number): Promise<Response> {
  if (!request.headers.get("Content-Type")?.startsWith("application/json")) return json({ error: "expected JSON" }, 415);
  const text = await request.text();
  if (text.length > MAX_BODY_BYTES) return json({ error: "too large" }, 413);

  let body: unknown;
  try {
    body = JSON.parse(text);
  } catch {
    return json({ error: "invalid JSON" }, 400);
  }

  const submission = parseSubmission(body);
  const day = isDaily ? (body as Record<string, unknown>).day : null;
  if (!submission || (isDaily && !isValidDailyDay(day, now))) return json({ accepted: false, rank: null, best: 0 });
  const board = isDaily ? daily(day as string) : allTime;

  // One atomic statement: insert the player, or keep their best score, but only when their
  // last accepted submission is old enough. A throttled player gets no row back.
  const idHash = await hashPlayerId(submission.playerId);
  const throttle = now - MIN_SUBMIT_INTERVAL_MS;
  const row = isDaily
    ? await env.DB
      .prepare(
        `INSERT INTO daily_scores (day, id_hash, name, score, updated_at, last_submit) VALUES (?1, ?2, ?3, ?4, ?5, ?5)
         ON CONFLICT (day, id_hash) DO UPDATE SET
           name = excluded.name,
           updated_at = CASE WHEN excluded.score > daily_scores.score THEN excluded.updated_at ELSE daily_scores.updated_at END,
           score = MAX(daily_scores.score, excluded.score),
           last_submit = excluded.last_submit
         WHERE daily_scores.last_submit <= ?6
         RETURNING score, updated_at`,
      )
      .bind(board.day, idHash, submission.name, submission.score, now, throttle)
      .first<{ score: number; updated_at: number }>()
    : await env.DB
      .prepare(
        `INSERT INTO players (id_hash, name, score, updated_at, last_submit) VALUES (?1, ?2, ?3, ?4, ?4)
         ON CONFLICT (id_hash) DO UPDATE SET
           name = excluded.name,
           updated_at = CASE WHEN excluded.score > players.score THEN excluded.updated_at ELSE players.updated_at END,
           score = MAX(players.score, excluded.score),
           last_submit = excluded.last_submit
         WHERE players.last_submit <= ?5
         RETURNING score, updated_at`,
      )
      .bind(idHash, submission.name, submission.score, now, throttle)
      .first<{ score: number; updated_at: number }>();
  if (!row) return json({ accepted: false, rank: null, best: 0 }, 429);

  if (isDaily) {
    // Old days are of no use to anyone: keep a week, so the table stays small.
    await env.DB.prepare("DELETE FROM daily_scores WHERE day < ?1").bind(utcDay(now - DAILY_KEEP_DAYS * 86_400_000)).run();
  }

  const rank = await rankOf(env, board, row.score, row.updated_at);
  return json({ accepted: true, rank: rank <= TOP_COUNT ? rank : null, best: row.score });
}

/** Rank in the same order as the top list: higher score first, earlier record first on a tie. */
async function rankOf(env: Env, board: Board, score: number, updatedAt: number): Promise<number> {
  const ahead = await env.DB
    .prepare(`SELECT COUNT(*) AS n FROM ${board.table} WHERE ${board.scope} AND (score > ?2 OR (score = ?2 AND updated_at < ?3))`)
    .bind(board.day, score, updatedAt)
    .first<{ n: number }>();
  return (ahead?.n ?? 0) + 1;
}

function json(data: unknown, status = 200, headers: Record<string, string> = {}): Response {
  return new Response(JSON.stringify(data), {
    status,
    headers: {
      "Content-Type": "application/json; charset=utf-8",
      "Cache-Control": "no-store",
      "X-Content-Type-Options": "nosniff",
      ...headers,
    },
  });
}
