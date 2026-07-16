/**
 * Monday–Sunday week arithmetic for the FeaturedPromoItem board.
 *
 * Like `date.util.ts`, everything here works on **local** date components. `getDay()` counts
 * Sunday = 0, so the shift in `startOfWeek` rotates it to Monday = 0 — without it a Sunday would
 * snap forward to the next week instead of back to the Monday that starts its own.
 */

/** Chinese weekday labels, Monday-first — index matches `weekDays()`. */
export const WEEKDAY_LABELS = ['一', '二', '三', '四', '五', '六', '日'] as const;

/** A new Date `n` days from `d` (local midnight, no mutation of the input). */
export function addDays(d: Date, n: number): Date {
  return new Date(d.getFullYear(), d.getMonth(), d.getDate() + n);
}

/** The Monday of the week containing `d` (returns that same day if it is already a Monday). */
export function startOfWeek(d: Date): Date {
  return addDays(d, -((d.getDay() + 6) % 7));
}

/** The Sunday of the week containing `d`. */
export function endOfWeek(d: Date): Date {
  return addDays(startOfWeek(d), 6);
}

/** The seven days of the week containing `d`, Monday first. */
export function weekDays(d: Date): Date[] {
  const monday = startOfWeek(d);
  return Array.from({ length: 7 }, (_, i) => addDays(monday, i));
}

/** 'M/D' — the board's day-header and week-navigator format (e.g. '3/16'). */
export function formatMonthDay(d: Date): string {
  return `${d.getMonth() + 1}/${d.getDate()}`;
}

/** '3/16 (一)' — the board's day-group header. */
export function formatDayHeader(d: Date): string {
  return `${formatMonthDay(d)} (${WEEKDAY_LABELS[(d.getDay() + 6) % 7]})`;
}
