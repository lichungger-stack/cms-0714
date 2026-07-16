/**
 * Helpers for the wire format of a C# `DateOnly` ('yyyy-MM-dd').
 *
 * Both directions deliberately use **local** date components. The naive alternatives are
 * off by one day for UTC+8 users: `d.toISOString()` converts to UTC first (local midnight
 * becomes the previous day at 16:00Z), and `new Date('2026-01-01')` parses as UTC midnight
 * (rendering as 2025-12-31 locally).
 */

const pad = (n: number): string => String(n).padStart(2, '0');

/** Serializes a Date to a local 'yyyy-MM-dd' string. */
export function toIso(d: Date | null | undefined): string | null {
  if (!d) return null;
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

/** Parses a 'yyyy-MM-dd' string into a Date at local midnight. */
export function fromIso(s: string | null | undefined): Date | null {
  if (!s) return null;
  return new Date(`${s.slice(0, 10)}T00:00:00`);
}
