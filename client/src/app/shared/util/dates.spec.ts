import { addDays, toIsoDate } from './dates';

describe('dates', () => {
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
