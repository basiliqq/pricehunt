import { Supplier } from '../../../core/suppliers/supplier';
import { SearchCriteria, SearchEvent } from '../data/search-models';

/**
 * The state of the search screen and the pure functions that move it forward. No Angular, no RxJS, no I/O:
 * every rule about ordering, progress and stale results lives here and is unit-tested as plain data.
 */

export type SearchPhase = 'idle' | 'searching' | 'completed' | 'timedOut' | 'cancelled' | 'failed';

export type RowStatus = 'pending' | 'quoted' | 'failed' | 'timedOut' | 'cancelled';

/** One selected supplier. Every supplier has exactly one row for the whole search; only its status changes. */
export interface SupplierRow {
  readonly supplierId: string;
  readonly supplierName: string;
  readonly status: RowStatus;
  readonly price: number | null;
  readonly responseTimeMs: number | null;
  readonly reason: string | null;
}

export interface SearchState {
  readonly phase: SearchPhase;
  /** Known once the server has confirmed the search. Every later event must carry the same id. */
  readonly searchId: string | null;
  readonly criteria: SearchCriteria | null;
  /** Always in display order: cheapest price first, then suppliers still pending, then those without a price. */
  readonly rows: readonly SupplierRow[];
  readonly durationMs: number | null;
  readonly error: string | null;
}

export const idleState: SearchState = {
  phase: 'idle',
  searchId: null,
  criteria: null,
  rows: [],
  durationMs: null,
  error: null,
};

/** The moment the user presses Search: one pending row per selected supplier, before the server has said anything. */
export function searchRequested(criteria: SearchCriteria, selected: readonly Supplier[]): SearchState {
  return {
    phase: 'searching',
    searchId: null,
    criteria,
    rows: selected.map(pendingRow),
    durationMs: null,
    error: null,
  };
}

/** Applies one event from the stream. Anything that does not belong to the running search leaves the state untouched. */
export function applyEvent(state: SearchState, event: SearchEvent): SearchState {
  if (state.phase !== 'searching') {
    return state;
  }

  if (event.type === 'started') {
    // A search is confirmed once. The server's supplier list is authoritative.
    return state.searchId === null
      ? { ...state, searchId: event.searchId, rows: event.suppliers.map(pendingRow) }
      : state;
  }

  // The guard against stale results: an event of any other search is ignored, however late it arrives.
  if (event.searchId !== state.searchId) {
    return state;
  }

  switch (event.type) {
    case 'quote':
      return answer(state, event.supplierId, {
        status: 'quoted',
        price: event.price,
        responseTimeMs: event.responseTimeMs,
      });

    case 'failure':
      return answer(state, event.supplierId, {
        status: 'failed',
        reason: event.reason,
        responseTimeMs: event.responseTimeMs,
      });

    case 'ended':
      return {
        ...state,
        phase: event.status,
        durationMs: event.durationMs,
        rows: settlePending(state.rows, 'timedOut'),
      };
  }
}

export function searchCancelled(state: SearchState): SearchState {
  return state.phase === 'searching'
    ? { ...state, phase: 'cancelled', rows: settlePending(state.rows, 'cancelled') }
    : state;
}

export function searchFailed(state: SearchState, error: string): SearchState {
  return state.phase === 'searching'
    ? { ...state, phase: 'failed', error, rows: settlePending(state.rows, 'cancelled') }
    : state;
}

/** Suppliers that answered, with a price or with an error. */
export function respondedCount(state: SearchState): number {
  return state.rows.filter((row) => row.status === 'quoted' || row.status === 'failed').length;
}

function pendingRow(supplier: Supplier): SupplierRow {
  return {
    supplierId: supplier.id,
    supplierName: supplier.name,
    status: 'pending',
    price: null,
    responseTimeMs: null,
    reason: null,
  };
}

/** A supplier answers at most once: only a row that is still pending can change. */
function answer(state: SearchState, supplierId: string, change: Partial<SupplierRow>): SearchState {
  const index = state.rows.findIndex((row) => row.supplierId === supplierId && row.status === 'pending');
  if (index === -1) {
    return state;
  }

  const rows = [...state.rows];
  rows[index] = { ...rows[index], ...change };

  return { ...state, rows: sortRows(rows) };
}

function settlePending(rows: readonly SupplierRow[], status: 'timedOut' | 'cancelled'): readonly SupplierRow[] {
  return sortRows(rows.map((row) => (row.status === 'pending' ? { ...row, status } : row)));
}

const RANK: Record<RowStatus, number> = { quoted: 0, pending: 1, failed: 2, timedOut: 3, cancelled: 3 };

/**
 * Cheapest price first; suppliers still pending come next, and those that will never have a price last.
 * `sort` is stable, so equal prices and rows of the same group keep the order they already had and never swap.
 */
function sortRows(rows: readonly SupplierRow[]): readonly SupplierRow[] {
  return [...rows].sort((a, b) => RANK[a.status] - RANK[b.status] || (a.price ?? 0) - (b.price ?? 0));
}
