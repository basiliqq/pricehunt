import { Supplier } from '../../../core/suppliers/supplier';

/** What the user asked for. Dates are calendar days in ISO form (yyyy-MM-dd). */
export interface SearchCriteria {
  readonly fromLocation: string;
  readonly toLocation: string;
  readonly fromDate: string;
  readonly toDate: string;
  readonly supplierIds: readonly string[];
}

/**
 * One item of the search stream, exactly as the hub sends it. `type` discriminates the union, so a `switch`
 * over it is checked by the compiler.
 */
export type SearchEvent = SearchStartedEvent | QuoteEvent | FailureEvent | SearchEndedEvent;

export interface SearchStartedEvent {
  readonly type: 'started';
  readonly searchId: string;
  readonly startedAt: string;
  readonly timeoutMs: number;
  readonly suppliers: readonly Supplier[];
}

export interface QuoteEvent {
  readonly type: 'quote';
  readonly searchId: string;
  readonly supplierId: string;
  readonly supplierName: string;
  readonly price: number;
  readonly responseTimeMs: number;
}

export interface FailureEvent {
  readonly type: 'failure';
  readonly searchId: string;
  readonly supplierId: string;
  readonly supplierName: string;
  readonly reason: string;
  readonly responseTimeMs: number;
}

export interface SearchEndedEvent {
  readonly type: 'ended';
  readonly searchId: string;
  readonly status: 'completed' | 'timedOut';
  readonly respondedCount: number;
  readonly supplierCount: number;
  readonly durationMs: number;
}
