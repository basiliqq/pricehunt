import { toHttpParams } from './history-api';
import { HistoryQuery, NO_FILTERS } from './history-models';

const BASE: HistoryQuery = { ...NO_FILTERS, sortBy: 'date', sortDirection: 'desc', page: 1, pageSize: 20 };

describe('history query string', () => {
  it('sends only paging and sorting when nothing is filtered', () => {
    expect(toHttpParams(BASE, 'Europe/Kyiv').toString()).toBe('page=1&pageSize=20&sortBy=date&sortDirection=desc');
  });

  it('sends the time zone together with the dates, because a day is the user’s day', () => {
    const params = toHttpParams({ ...BASE, startDate: '2026-12-01', endDate: '2026-12-06' }, 'Asia/Jerusalem');

    expect(params.get('startDate')).toBe('2026-12-01');
    expect(params.get('endDate')).toBe('2026-12-06');
    expect(params.get('timeZone')).toBe('Asia/Jerusalem');
  });

  it('sends an open-ended range when only one date is chosen', () => {
    const params = toHttpParams({ ...BASE, startDate: '2026-12-01' }, 'UTC');

    expect(params.get('startDate')).toBe('2026-12-01');
    expect(params.has('endDate')).toBe(false);
    expect(params.get('timeZone')).toBe('UTC');
  });

  it('repeats the parameter for each selected supplier', () => {
    const params = toHttpParams({ ...BASE, supplierIds: ['atlas-freight', 'delta-maritime'] }, 'UTC');

    expect(params.getAll('supplierIds')).toEqual(['atlas-freight', 'delta-maritime']);
  });

  it('trims locations and leaves blank ones out', () => {
    const params = toHttpParams({ ...BASE, fromLocation: '  Shanghai ', toLocation: '   ' }, 'UTC');

    expect(params.get('fromLocation')).toBe('Shanghai');
    expect(params.has('toLocation')).toBe(false);
  });

  it('sends the outcome, sorting and paging the user chose', () => {
    const params = toHttpParams(
      { ...BASE, status: 'timedOut', sortBy: 'responseTime', sortDirection: 'asc', page: 3, pageSize: 50 },
      'UTC',
    );

    expect(params.get('status')).toBe('timedOut');
    expect(params.get('sortBy')).toBe('responseTime');
    expect(params.get('sortDirection')).toBe('asc');
    expect(params.get('page')).toBe('3');
    expect(params.get('pageSize')).toBe('50');
  });
});
