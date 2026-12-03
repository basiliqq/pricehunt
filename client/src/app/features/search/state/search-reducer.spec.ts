import { Supplier } from '../../../core/suppliers/supplier';
import { SearchCriteria, SearchEvent } from '../data/search-models';
import {
  SearchState,
  applyEvent,
  idleState,
  respondedCount,
  searchCancelled,
  searchFailed,
  searchRequested,
} from './search-reducer';

const ATLAS: Supplier = { id: 'atlas', name: 'Atlas Freight' };
const BRAVO: Supplier = { id: 'bravo', name: 'BlueWave Lines' };
const COBALT: Supplier = { id: 'cobalt', name: 'Cobalt Cargo' };
const DELTA: Supplier = { id: 'delta', name: 'Delta Maritime' };

const CRITERIA: SearchCriteria = {
  fromLocation: 'Shanghai',
  toLocation: 'Rotterdam',
  fromDate: '2026-12-10',
  toDate: '2026-12-20',
  supplierIds: ['atlas', 'bravo', 'cobalt', 'delta'],
};

const SEARCH_ID = 'search-1';

describe('search state', () => {
  describe('starting a search', () => {
    it('shows one pending row per selected supplier before the server has answered', () => {
      const state = searchRequested(CRITERIA, [ATLAS, BRAVO]);

      expect(state.phase).toBe('searching');
      expect(state.searchId).toBeNull();
      expect(state.rows.map((row) => [row.supplierId, row.status])).toEqual([
        ['atlas', 'pending'],
        ['bravo', 'pending'],
      ]);
    });

    it('takes the id and the supplier list from the server', () => {
      const state = applyEvent(searchRequested(CRITERIA, [ATLAS]), started(SEARCH_ID, [ATLAS, BRAVO, COBALT]));

      expect(state.searchId).toBe(SEARCH_ID);
      expect(ids(state)).toEqual(['atlas', 'bravo', 'cobalt']);
    });
  });

  describe('ordering', () => {
    it('keeps prices sorted from cheapest to most expensive as they arrive', () => {
      let state = running();

      state = applyEvent(state, quote('cobalt', 1500));
      expect(ids(state).slice(0, 1)).toEqual(['cobalt']);

      state = applyEvent(state, quote('atlas', 1900));
      expect(ids(state).slice(0, 2)).toEqual(['cobalt', 'atlas']);

      state = applyEvent(state, quote('delta', 1200));
      expect(ids(state).slice(0, 3)).toEqual(['delta', 'cobalt', 'atlas']);

      state = applyEvent(state, quote('bravo', 1700));
      expect(ids(state)).toEqual(['delta', 'cobalt', 'bravo', 'atlas']);
    });

    it('puts suppliers still pending below the prices and failed ones below those', () => {
      let state = running();

      state = applyEvent(state, failure('atlas', 'Atlas Freight is temporarily unavailable.'));
      state = applyEvent(state, quote('delta', 1200));

      expect(state.rows.map((row) => [row.supplierId, row.status])).toEqual([
        ['delta', 'quoted'],
        ['bravo', 'pending'],
        ['cobalt', 'pending'],
        ['atlas', 'failed'],
      ]);
    });

    it('does not swap suppliers that quote the same price', () => {
      let state = running();

      state = applyEvent(state, quote('cobalt', 1000));
      state = applyEvent(state, quote('atlas', 1000));
      state = applyEvent(state, quote('delta', 1000));

      // Equal prices stay in the order they arrived in.
      expect(ids(state).slice(0, 3)).toEqual(['cobalt', 'atlas', 'delta']);
    });

    it('leaves rows that did not change untouched, so their DOM is not re-rendered', () => {
      const before = applyEvent(running(), quote('atlas', 1900));
      const atlasRow = before.rows.find((row) => row.supplierId === 'atlas');

      const after = applyEvent(before, quote('delta', 1200));

      expect(after.rows.find((row) => row.supplierId === 'atlas')).toBe(atlasRow);
    });
  });

  describe('progress and final states', () => {
    it('counts prices and failures as responses, but not suppliers still pending', () => {
      let state = running();
      expect(respondedCount(state)).toBe(0);

      state = applyEvent(state, quote('atlas', 1900));
      state = applyEvent(state, failure('bravo', 'down'));

      expect(respondedCount(state)).toBe(2);
    });

    it('records what a supplier answered', () => {
      let state = applyEvent(running(), quote('atlas', 1234.56, 812));
      state = applyEvent(state, failure('bravo', 'BlueWave Lines is temporarily unavailable.', 1500));

      expect(state.rows.find((row) => row.supplierId === 'atlas')).toMatchObject({
        status: 'quoted',
        price: 1234.56,
        responseTimeMs: 812,
      });
      expect(state.rows.find((row) => row.supplierId === 'bravo')).toMatchObject({
        status: 'failed',
        price: null,
        reason: 'BlueWave Lines is temporarily unavailable.',
      });
    });

    it('completes when the server says everyone has answered', () => {
      const state = applyEvent(running(), ended('completed', 4200));

      expect(state.phase).toBe('completed');
      expect(state.durationMs).toBe(4200);
    });

    it('marks suppliers that never answered when the search times out', () => {
      let state = applyEvent(running(), quote('atlas', 1900));
      state = applyEvent(state, ended('timedOut', 6000));

      expect(state.phase).toBe('timedOut');
      expect(state.rows.map((row) => [row.supplierId, row.status])).toEqual([
        ['atlas', 'quoted'],
        ['bravo', 'timedOut'],
        ['cobalt', 'timedOut'],
        ['delta', 'timedOut'],
      ]);
      expect(respondedCount(state)).toBe(1);
    });

    it('keeps the prices already received when the user cancels', () => {
      const state = searchCancelled(applyEvent(running(), quote('atlas', 1900)));

      expect(state.phase).toBe('cancelled');
      expect(state.rows.map((row) => row.status)).toEqual(['quoted', 'cancelled', 'cancelled', 'cancelled']);
    });

    it('reports a broken connection with its message', () => {
      const state = searchFailed(running(), 'Could not reach the server.');

      expect(state.phase).toBe('failed');
      expect(state.error).toBe('Could not reach the server.');
    });

    it('leaves a search that has already finished alone', () => {
      const completed = applyEvent(running(), ended('completed', 4200));

      expect(searchCancelled(completed)).toBe(completed);
      expect(searchFailed(completed, 'late error')).toBe(completed);
    });
  });

  describe('results that do not belong to the current search', () => {
    it('ignores an event of another search, however late it arrives', () => {
      const state = running();

      const late = applyEvent(state, { ...quote('atlas', 1), searchId: 'an-older-search' });

      expect(late).toBe(state);
    });

    it('ignores results that arrive before the server has confirmed the search', () => {
      const state = searchRequested(CRITERIA, [ATLAS, BRAVO]);

      expect(applyEvent(state, quote('atlas', 1900))).toBe(state);
    });

    it('ignores a second "started" event', () => {
      const state = running();

      expect(applyEvent(state, started('another-search', [ATLAS]))).toBe(state);
    });

    it('ignores everything once the search is over or was never started', () => {
      const cancelled = searchCancelled(running());

      expect(applyEvent(cancelled, quote('atlas', 1900))).toBe(cancelled);
      expect(applyEvent(idleState, started(SEARCH_ID, [ATLAS]))).toBe(idleState);
    });

    it('lets a supplier answer only once', () => {
      const quoted = applyEvent(running(), quote('atlas', 1900));

      expect(applyEvent(quoted, quote('atlas', 5))).toBe(quoted);
      expect(applyEvent(quoted, failure('atlas', 'down'))).toBe(quoted);
    });

    it('ignores a supplier that was not part of the search', () => {
      const state = running();

      expect(applyEvent(state, quote('someone-else', 1))).toBe(state);
    });
  });
});

/** A search the server has confirmed, with four suppliers pending. */
function running(): SearchState {
  return applyEvent(
    searchRequested(CRITERIA, [ATLAS, BRAVO, COBALT, DELTA]),
    started(SEARCH_ID, [ATLAS, BRAVO, COBALT, DELTA]),
  );
}

function ids(state: SearchState): string[] {
  return state.rows.map((row) => row.supplierId);
}

function started(searchId: string, suppliers: Supplier[]): SearchEvent {
  return { type: 'started', searchId, startedAt: '2026-12-01T09:00:00Z', timeoutMs: 6000, suppliers };
}

function quote(supplierId: string, price: number, responseTimeMs = 1000): SearchEvent {
  return { type: 'quote', searchId: SEARCH_ID, supplierId, supplierName: supplierId, price, responseTimeMs };
}

function failure(supplierId: string, reason: string, responseTimeMs = 1000): SearchEvent {
  return { type: 'failure', searchId: SEARCH_ID, supplierId, supplierName: supplierId, reason, responseTimeMs };
}

function ended(status: 'completed' | 'timedOut', durationMs: number): SearchEvent {
  return { type: 'ended', searchId: SEARCH_ID, status, respondedCount: 0, supplierCount: 4, durationMs };
}
