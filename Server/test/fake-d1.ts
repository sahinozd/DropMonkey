// A minimal D1 stand-in on Node's built-in SQLite, so the tests run the real SQL and migrations.
import { readdirSync, readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { DatabaseSync } from "node:sqlite";

export function createFakeD1(): D1Database {
  const db = new DatabaseSync(":memory:");
  const migrations = join(dirname(fileURLToPath(import.meta.url)), "..", "migrations");
  for (const file of readdirSync(migrations).filter((f) => f.endsWith(".sql")).sort()) db.exec(readFileSync(join(migrations, file), "utf8"));
  const statement = (sql: string, params: unknown[] = []) => ({
    bind: (...values: unknown[]) => statement(sql, values),
    first: async () => (db.prepare(sql).get(...(params as never[])) ?? null),
    all: async () => ({ results: db.prepare(sql).all(...(params as never[])) }),
    run: async () => db.prepare(sql).run(...(params as never[])),
  });
  return { prepare: (sql: string) => statement(sql) } as unknown as D1Database;
}

export function limiter(allow = true): RateLimit {
  return { limit: async () => ({ success: allow }) } as RateLimit;
}
