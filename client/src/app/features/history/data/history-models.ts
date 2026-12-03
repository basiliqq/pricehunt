export type ResponseStatus = 'succeeded' | 'failed' | 'timedOut';

/** What each outcome is called on screen, in the table and in the filter. */
export const STATUS_LABELS: Record<ResponseStatus, string> = {
  succeeded: 'Price received',
  failed: 'Failed',
  timedOut: 'No response',
};

export type HistorySortField = 'date' | 'route' | 'supplier' | 'price' | 'responseTime' | 'status';

export type SortDirection = 'asc' | 'desc';

/** One supplier response from a past search, as `GET /api/history` returns it. */
export interface HistoryItem {
  readonly id: number;
  readonly searchId: string;
  readonly date: string;
  readonly fromLocation: string;
  readonly toLocation: string;
  readonly supplierId: string;
  readonly supplierName: string;
  readonly status: ResponseStatus;
  readonly price: number | null;
  readonly responseTimeMs: number;
}

export interface HistoryResponse {
  readonly items: readonly HistoryItem[];
  readonly page: number;
  readonly pageSize: number;
  readonly totalCount: number;
}

/** What the user can narrow the history by. Dates are calendar days in ISO form (yyyy-MM-dd). */
export interface HistoryFilters {
  readonly startDate: string | null;
  readonly endDate: string | null;
  /** Empty means all suppliers. */
  readonly supplierIds: readonly string[];
  readonly fromLocation: string;
  readonly toLocation: string;
  /** `null` means every outcome. */
  readonly status: ResponseStatus | null;
}

export interface HistorySort {
  readonly sortBy: HistorySortField;
  readonly sortDirection: SortDirection;
}

export interface HistoryPaging {
  /** 1-based. */
  readonly page: number;
  readonly pageSize: number;
}

export type HistoryQuery = HistoryFilters & HistorySort & HistoryPaging;

export const NO_FILTERS: HistoryFilters = {
  startDate: null,
  endDate: null,
  supplierIds: [],
  fromLocation: '',
  toLocation: '',
  status: null,
};
