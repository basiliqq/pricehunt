import { toHttpParams } from './history-api';
import { HistoryQuery, NO_FILTERS } from './history-models';

const BASE: HistoryQuery = { ...NO_FILTERS, sortBy: 'date', sortDirection: 'desc', page: 1, pageSize: 20 };

describe('history query string', () => {
  it('sends only paging and sorting when nothing is filtered', () => {
    expect(toHttpParams(BASE).toString()).toBe('page=1&pageSize=20&sortBy=date&sortDirection=desc');
  });

  it('sends the chosen days as the instants at which they start and end for the user', () => {
    const params = toHttpParams({ ...BASE, startDate: '2026-12-01', endDate: '2026-12-06' });

    // Local midnights, whatever zone this runs in. The whole of 6 December is included,
    // so the period ends at the first moment of the 7th.
    expect(params.get('from')).toBe(new Date(2026, 11, 1).toISOString());
    expect(params.get('until')).toBe(new Date(2026, 11, 7).toISOString());
  });

  it('carries the end of the period over into the next month and year', () => {
    const params = toHttpParams({ ...BASE, endDate: '2026-12-31' });

    expect(params.get('until')).toBe(new Date(2027, 0, 1).toISOString());
  });

  it('sends an open-ended period when only one date is chosen', () => {
    const params = toHttpParams({ ...BASE, startDate: '2026-12-01' });

    expect(params.get('from')).toBe(new Date(2026, 11, 1).toISOString());
    expect(params.has('until')).toBe(false);
  });

  it('writes instants in UTC, so the query string needs no "+" that a server would read as a space', () => {
    const query = toHttpParams({ ...BASE, startDate: '2026-12-01', endDate: '2026-12-06' }).toString();
    const instant = String.raw`\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z`;

    expect(query).toMatch(new RegExp(`from=${instant}&until=${instant}`));
    expect(query).not.toContain('+');
  });

  it('repeats the parameter for each selected supplier', () => {
    const params = toHttpParams({ ...BASE, supplierIds: ['atlas-freight', 'delta-maritime'] });

    expect(params.getAll('supplierIds')).toEqual(['atlas-freight', 'delta-maritime']);
  });

  it('trims locations and leaves blank ones out', () => {
    const params = toHttpParams({ ...BASE, fromLocation: '  Shanghai ', toLocation: '   ' });

    expect(params.get('fromLocation')).toBe('Shanghai');
    expect(params.has('toLocation')).toBe(false);
  });

  it('sends the outcome, sorting and paging the user chose', () => {
    const params = toHttpParams({
      ...BASE,
      status: 'timedOut',
      sortBy: 'responseTime',
      sortDirection: 'asc',
      page: 3,
      pageSize: 50,
    });

    expect(params.get('status')).toBe('timedOut');
    expect(params.get('sortBy')).toBe('responseTime');
    expect(params.get('sortDirection')).toBe('asc');
    expect(params.get('page')).toBe('3');
    expect(params.get('pageSize')).toBe('50');
  });
});
