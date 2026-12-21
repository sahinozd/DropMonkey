import assert from "node:assert/strict";
import { beforeEach, describe, it } from "node:test";

import { handle, type Env } from "../src/index.ts";
import { isPlausible, isValidDailyDay, isValidName, isValidPlayerId, utcDay } from "../src/rules.ts";
import { createFakeD1, limiter } from "./fake-d1.ts";

const URL_ = "https://scores.test/api/scores";
const id = (n: number) => n.toString(16).padStart(32, "0");
let env: Env;
// eslint-disable-next-line @typescript-eslint/no-explicit-any
const read = async (res: Response): Promise<any> => res.json();

const post = (body: unknown, headers: Record<string, string> = {}) =>
  handle(new Request(URL_, { method: "POST", headers: { "Content-Type": "application/json", ...headers }, body: JSON.stringify(body) }), env);
const get = (playerId?: string) =>
  handle(new Request(URL_, { headers: playerId ? { "X-Player-Id": playerId } : {} }), env);
const submit = (n: number, score: number, name = `P${n}`) => post({ playerId: id(n), name, score, seconds: 60 });

beforeEach(() => {
  env = { DB: createFakeD1(), SUBMIT_LIMIT: limiter(), READ_LIMIT: limiter() };
});

describe("rules", () => {
  it("validates names", () => {
    assert.ok(isValidName("Monkey 42"));
    for (const bad of ["", " lead", "<script>", "seventeen_chars__", 42]) assert.ok(!isValidName(bad));
  });
  it("validates player ids", () => {
    assert.ok(isValidPlayerId(id(1)));
    assert.ok(!isValidPlayerId("not-a-guid"));
  });
  it("rejects implausible scores", () => {
    assert.ok(isPlausible(50, 30));
    assert.ok(isPlausible(1500, 30));
    assert.ok(!isPlausible(5000, 30));
    assert.ok(!isPlausible(1.5, 30));
    assert.ok(!isPlausible(10, 0));
  });
  it("accepts daily scores for today and yesterday only", () => {
    const now = Date.UTC(2026, 11, 21, 0, 30);
    assert.equal(utcDay(now), "2026-12-21");
    assert.ok(isValidDailyDay("2026-12-21", now));
    assert.ok(isValidDailyDay("2026-12-20", now));
    for (const bad of ["2026-12-19", "2026-12-22", "21-12-2026", 20261221, null]) assert.ok(!isValidDailyDay(bad, now));
  });
});

describe("daily drop", () => {
  const DAILY = "https://scores.test/api/daily";
  const now = Date.UTC(2026, 11, 21, 12);
  const day = "2026-12-21";
  const postDaily = (n: number, score: number, d = day, at = now) =>
    handle(new Request(DAILY, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ playerId: id(n), name: `P${n}`, score, seconds: 60, day: d }) }), env, at);
  const getDaily = (playerId?: string, at = now) =>
    handle(new Request(DAILY, { headers: playerId ? { "X-Player-Id": playerId } : {} }), env, at);

  it("ranks today's scores separately from the all-time board", async () => {
    await submit(1, 500);
    await postDaily(1, 30);
    await postDaily(2, 40);
    assert.deepEqual(await read(await postDaily(3, 35)), { accepted: true, rank: 2, best: 35 });

    const board = await read(await getDaily(id(3)));
    assert.equal(board.day, day);
    assert.deepEqual(board.top.map((r: { name: string }) => r.name), ["P2", "P3", "P1"]);
    assert.equal(board.myRank, 2);
    assert.equal((await read(await get())).top.length, 1);
  });

  it("starts a fresh board every day and prunes old days", async () => {
    await postDaily(1, 30, "2026-12-13", Date.UTC(2026, 11, 13, 12));
    await postDaily(2, 20);
    const today = await read(await getDaily());
    assert.deepEqual(today.top.map((r: { name: string }) => r.name), ["P2"]);
    const rows = await env.DB.prepare("SELECT day FROM daily_scores").all<{ day: string }>();
    assert.deepEqual(rows.results.map((r) => r.day), [day]);
  });

  it("rejects scores for other days and throttles repeats", async () => {
    assert.equal((await read(await postDaily(1, 30, "2026-12-18"))).accepted, false);
    assert.equal((await postDaily(1, 30)).status, 200);
    assert.equal((await postDaily(1, 50)).status, 429);
    assert.equal((await read(await getDaily())).top[0].score, 30);
  });
});

describe("api", () => {
  it("ranks players and keeps each player's best", async () => {
    await submit(1, 40);
    await submit(2, 90);
    const res = await read(await submit(3, 60));
    assert.deepEqual(res, { accepted: true, rank: 2, best: 60 });

    const board = await read(await get(id(3)));
    assert.deepEqual(board.top.map((r: { name: string }) => r.name), ["P2", "P3", "P1"]);
    assert.equal(board.myRank, 2);
    assert.equal(board.top[1].me, true);
    assert.equal(board.top[0].me, false);
  });

  it("never returns or stores raw player ids", async () => {
    await submit(1, 10);
    const text = await (await get(id(1))).text();
    assert.ok(!text.includes(id(1)));
    const row = await env.DB.prepare("SELECT id_hash FROM players").first<{ id_hash: string }>();
    assert.notEqual(row?.id_hash, id(1));
    assert.equal(row?.id_hash.length, 64);
  });

  it("throttles repeat submissions from the same player", async () => {
    assert.equal((await submit(1, 10)).status, 200);
    assert.equal((await submit(1, 20)).status, 429);
    const board = await read(await get());
    assert.equal(board.top[0].score, 10);
  });

  it("rejects invalid or cheated submissions without storing them", async () => {
    for (const body of [
      { playerId: id(1), name: "<b>x</b>", score: 10, seconds: 60 },
      { playerId: "abc", name: "Ok", score: 10, seconds: 60 },
      { playerId: id(1), name: "Ok", score: 99999, seconds: 5 },
      { playerId: id(1), name: "Ok", score: "10", seconds: 60 },
    ]) {
      assert.equal((await read(await post(body))).accepted, false);
    }
    assert.equal((await read(await get())).top.length, 0);
  });

  it("refuses non-JSON, oversized and malformed bodies", async () => {
    const plain = await handle(new Request(URL_, { method: "POST", body: "x" }), env);
    assert.equal(plain.status, 415);
    assert.equal((await post({ pad: "x".repeat(2000) })).status, 413);
    const broken = await handle(new Request(URL_, { method: "POST", headers: { "Content-Type": "application/json" }, body: "{" }), env);
    assert.equal(broken.status, 400);
  });

  it("applies the per-IP rate limits", async () => {
    env.SUBMIT_LIMIT = limiter(false);
    env.READ_LIMIT = limiter(false);
    assert.equal((await submit(1, 10)).status, 429);
    assert.equal((await get()).status, 429);
  });

  it("only serves GET and POST on /api/scores", async () => {
    assert.equal((await handle(new Request("https://scores.test/"), env)).status, 404);
    assert.equal((await handle(new Request(URL_, { method: "DELETE" }), env)).status, 405);
  });

  it("sends safe response headers and no CORS", async () => {
    const res = await get();
    assert.equal(res.headers.get("X-Content-Type-Options"), "nosniff");
    assert.equal(res.headers.get("Cache-Control"), "no-store");
    assert.equal(res.headers.get("Access-Control-Allow-Origin"), null);
  });
});
