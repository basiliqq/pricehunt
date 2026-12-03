import { addDays, fromIsoDate, toIsoDate } from './dates';

describe('dates', () => {
  it('reads a day back as the local midnight that starts it', () => {
    const day = fromIsoDate('2026-12-01');

    // Not `new Date('2026-12-01')`: that is midnight in UTC, which falls on another local hour, or even
    // on the previous local day, anywhere else.
    expect([day.getFullYear(), day.getMonth(), day.getDate()]).toEqual([2026, 11, 1]);
    expect([day.getHours(), day.getMinutes(), day.getSeconds(), day.getMilliseconds()]).toEqual([0, 0, 0, 0]);
    expect(toIsoDate(day)).toBe('2026-12-01');
  });

  it('formats the local calendar day, whatever the time of day', () => {
    // Just after midnight and just before it: `toISOString()` would move one of these to a neighbouring day
    // in any time zone other than UTC.
    expect(toIsoDate(new Date(2026, 11, 1, 0, 5))).toBe('2026-12-01');
    expect(toIsoDate(new Date(2026, 11, 1, 23, 55))).toBe('2026-12-01');
  });

  it('pads months and days', () => {
    expect(toIsoDate(new Date(2026, 0, 5))).toBe('2026-01-05');
  });

  it('adds days across month and year boundaries', () => {
    expect(toIsoDate(addDays(new Date(2026, 11, 25), 7))).toBe('2027-01-01');
  });
});
