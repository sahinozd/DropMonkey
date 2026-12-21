// Validation for everything a client sends. Pure functions, so they are easy to test.

export const TOP_COUNT = 100;
export const MAX_SCORE = 100_000;
export const MAX_BODY_BYTES = 1024;
export const MIN_SUBMIT_INTERVAL_MS = 5_000;

const NAME = /^[A-Za-z0-9_-][A-Za-z0-9 _-]{0,15}$/;
const PLAYER_ID = /^[0-9a-f]{32}$/;

export interface Submission {
  playerId: string;
  name: string;
  score: number;
  seconds: number;
}

/** 1-16 letters, digits, spaces, dashes or underscores, not starting with a space. */
export function isValidName(name: unknown): name is string {
  return typeof name === "string" && NAME.test(name);
}

/** The 32 lowercase hex digits of a random GUID, as the game creates it. */
export function isValidPlayerId(id: unknown): id is string {
  return typeof id === "string" && PLAYER_ID.test(id);
}

/**
 * Rejects scores no real run could reach in the time it took. Floors arrive at most about
 * two a second and a banana is worth at most 8 points, so 25 points a second is generous.
 */
export function isPlausible(score: unknown, seconds: unknown): boolean {
  return (
    typeof score === "number" && Number.isInteger(score) && score > 0 && score <= MAX_SCORE &&
    typeof seconds === "number" && Number.isFinite(seconds) && seconds > 0 && seconds < 86_400 &&
    score <= 10 + seconds * 25
  );
}

/** Checks a parsed request body; returns a clean submission, or null when anything is off. */
export function parseSubmission(body: unknown): Submission | null {
  if (typeof body !== "object" || body === null) return null;
  const b = body as Record<string, unknown>;
  const name = typeof b.name === "string" ? b.name.trim() : b.name;
  if (!isValidPlayerId(b.playerId) || !isValidName(name) || !isPlausible(b.score, b.seconds)) return null;
  return { playerId: b.playerId, name, score: b.score as number, seconds: b.seconds as number };
}

/** SHA-256 of the player id, as hex. Only this hash is stored. */
export async function hashPlayerId(id: string): Promise<string> {
  const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(id));
  return [...new Uint8Array(digest)].map((b) => b.toString(16).padStart(2, "0")).join("");
}
