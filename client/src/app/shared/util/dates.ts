/**
 * Formats a date as yyyy-MM-dd from its local calendar fields.
 * `toISOString()` would convert to UTC first and hand anyone east of Greenwich the previous day.
 */
export function toIsoDate(date: Date): string {
  const year = String(date.getFullYear()).padStart(4, '0');
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');

  return `${year}-${month}-${day}`;
}

/**
 * The local midnight that starts a day written as yyyy-MM-dd: the inverse of `toIsoDate`.
 * `new Date('2026-12-01')` would not do: a date-only string is read as midnight in UTC, which is another moment
 * everywhere else. Where clocks jump over midnight, the day starts at the first moment that exists.
 */
export function fromIsoDate(isoDate: string): Date {
  const [year = NaN, month = NaN, day = NaN] = isoDate.split('-').map(Number);

  return new Date(year, month - 1, day);
}

/** Midnight at the start of the current local day. */
export function startOfToday(): Date {
  const now = new Date();
  return new Date(now.getFullYear(), now.getMonth(), now.getDate());
}

export function addDays(date: Date, days: number): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate() + days);
}
