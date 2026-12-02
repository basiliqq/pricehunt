import { Injectable, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, map, of, scan, switchMap, tap } from 'rxjs';

import { describeHttpError } from '../../../core/http/describe-http-error';
import { HistoryApi } from '../data/history-api';
import {
  HistoryFilters,
  HistoryPage,
  HistoryPaging,
  HistoryQuery,
  HistorySort,
  NO_FILTERS,
} from '../data/history-models';

const DEFAULT_SORT: HistorySort = { sortBy: 'date', sortDirection: 'desc' };
const DEFAULT_PAGING: HistoryPaging = { page: 1, pageSize: 20 };

interface Loaded {
  readonly page: HistoryPage | null;
  readonly error: string | null;
}

/**
 * State of the history screen. Filters, sorting and paging are signals; together they form the query,
 * and every change of the query loads a page from the server. Nothing is sorted or paged in the browser.
 */
@Injectable()
export class HistoryStore {
  private readonly api = inject(HistoryApi);

  private readonly filtersState = signal<HistoryFilters>(NO_FILTERS);
  private readonly sortState = signal<HistorySort>(DEFAULT_SORT);
  private readonly pagingState = signal<HistoryPaging>(DEFAULT_PAGING);
  private readonly reloads = signal(0);
  private readonly loadingState = signal(true);

  private readonly query = computed<HistoryQuery>(() => ({
    ...this.filtersState(),
    ...this.sortState(),
    ...this.pagingState(),
  }));

  private readonly loaded = toSignal(
    toObservable(computed(() => ({ query: this.query(), reload: this.reloads() }))).pipe(
      tap(() => this.loadingState.set(true)),
      // switchMap cancels the request for a query the user has already replaced, so a slow answer
      // to an old query can never overwrite a newer one.
      switchMap(({ query }) =>
        this.api.getPage(query).pipe(
          map((page): Loaded => ({ page, error: null })),
          catchError((error: unknown) => of<Loaded>({ page: null, error: describeHttpError(error) })),
        ),
      ),
      // The last page that did load stays on screen while the next one is on its way, and if it fails.
      scan((previous, next): Loaded => ({ page: next.page ?? previous.page, error: next.error })),
      tap(() => this.loadingState.set(false)),
    ),
    { initialValue: { page: null, error: null } satisfies Loaded },
  );

  readonly sort = this.sortState.asReadonly();
  readonly paging = this.pagingState.asReadonly();
  readonly loading = this.loadingState.asReadonly();
  readonly items = computed(() => this.loaded().page?.items ?? []);
  readonly totalCount = computed(() => this.loaded().page?.totalCount ?? 0);
  readonly error = computed(() => this.loaded().error);

  /** A different filter means a different result set, so paging starts over. */
  setFilters(filters: HistoryFilters): void {
    this.filtersState.set(filters);
    this.goToFirstPage();
  }

  setSort(sort: HistorySort): void {
    this.sortState.set(sort);
    this.goToFirstPage();
  }

  setPaging(paging: HistoryPaging): void {
    this.pagingState.set(paging);
  }

  /** Loads the current query again, for example to see a search that has just finished. */
  refresh(): void {
    this.reloads.update((count) => count + 1);
  }

  private goToFirstPage(): void {
    this.pagingState.update((paging) => (paging.page === 1 ? paging : { ...paging, page: 1 }));
  }
}
