import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';

import { describeHttpError } from '../../../core/http/describe-http-error';
import { HistoryApi } from '../data/history-api';
import {
  HistoryFilters,
  HistoryPaging,
  HistoryQuery,
  HistoryResponse,
  HistorySort,
  NO_FILTERS,
} from '../data/history-models';

const FIRST_QUERY: HistoryQuery = { ...NO_FILTERS, sortBy: 'date', sortDirection: 'desc', page: 1, pageSize: 20 };

/**
 * State of the history screen: the query, which is the filters, the sorting and the paging in one object, and
 * the page the server returned for it. Every change of the query loads a page from the server. Nothing is sorted
 * or paged in the browser.
 */
@Injectable()
export class HistoryStore {
  private readonly api = inject(HistoryApi);

  private readonly queryState = signal(FIRST_QUERY);
  private readonly response = signal<HistoryResponse | null>(null);
  private readonly loadingState = signal(false);
  private readonly errorState = signal<string | null>(null);

  private request: Subscription | null = null;

  /** The table reads its sorting and its paging from here. */
  readonly query = this.queryState.asReadonly();
  readonly loading = this.loadingState.asReadonly();
  readonly error = this.errorState.asReadonly();

  // The last page that did load stays on screen while the next one is on its way, and if it fails.
  readonly items = computed(() => this.response()?.items ?? []);
  readonly totalCount = computed(() => this.response()?.totalCount ?? 0);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.request?.unsubscribe());
    this.load();
  }

  /** Different filters mean a different result set, so paging starts over. */
  setFilters(filters: HistoryFilters): void {
    this.change({ ...filters, page: 1 });
  }

  setSort(sort: HistorySort): void {
    this.change({ ...sort, page: 1 });
  }

  setPaging(paging: HistoryPaging): void {
    this.change(paging);
  }

  /** Loads the current query again, for example to see a search that has just finished. */
  refresh(): void {
    this.load();
  }

  private change(part: Partial<HistoryQuery>): void {
    this.queryState.update((query) => ({ ...query, ...part }));
    this.load();
  }

  private load(): void {
    // Unsubscribing cancels the request that is still on its way, so a slow answer to a query the user
    // has already replaced can never overwrite a newer one.
    this.request?.unsubscribe();
    this.loadingState.set(true);

    this.request = this.api.getPage(this.queryState()).subscribe({
      next: (response) => {
        this.response.set(response);
        this.errorState.set(null);
        this.loadingState.set(false);
      },
      error: (error: unknown) => {
        this.errorState.set(describeHttpError(error));
        this.loadingState.set(false);
      },
    });
  }
}
