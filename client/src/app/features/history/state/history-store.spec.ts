import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Observable, Subject } from 'rxjs';

import { HistoryApi } from '../data/history-api';
import { HistoryItem, HistoryPage, HistoryQuery, NO_FILTERS } from '../data/history-models';
import { HistoryStore } from './history-store';

/** Stands in for the HTTP API: every request is a subject the test answers when it chooses to. */
class FakeHistoryApi {
  readonly requests: { query: HistoryQuery; response: Subject<HistoryPage> }[] = [];

  getPage(query: HistoryQuery): Observable<HistoryPage> {
    const request = { query, response: new Subject<HistoryPage>() };
    this.requests.push(request);
    return request.response;
  }

  get last() {
    return this.requests[this.requests.length - 1];
  }
}

describe('HistoryStore', () => {
  let api: FakeHistoryApi;
  let store: HistoryStore;

  beforeEach(() => {
    api = new FakeHistoryApi();
    TestBed.configureTestingModule({ providers: [HistoryStore, { provide: HistoryApi, useValue: api }] });
    store = TestBed.inject(HistoryStore);
    TestBed.tick();
  });

  it('loads the first page, newest first, as soon as the screen opens', () => {
    expect(api.requests).toHaveLength(1);
    expect(api.last.query).toMatchObject({ page: 1, pageSize: 20, sortBy: 'date', sortDirection: 'desc' });
    expect(store.loading()).toBe(true);

    answer(page(['a', 'b'], 42));

    expect(store.loading()).toBe(false);
    expect(store.items().map((item) => item.supplierId)).toEqual(['a', 'b']);
    expect(store.totalCount()).toBe(42);
  });

  it('asks the server to sort, and goes back to the first page', () => {
    answer(page(['a'], 100));
    store.setPaging({ page: 3, pageSize: 20 });
    TestBed.tick();

    store.setSort({ sortBy: 'price', sortDirection: 'asc' });
    TestBed.tick();

    expect(api.last.query).toMatchObject({ sortBy: 'price', sortDirection: 'asc', page: 1 });
  });

  it('asks the server for the page the user navigates to', () => {
    answer(page(['a'], 100));

    store.setPaging({ page: 2, pageSize: 50 });
    TestBed.tick();

    expect(api.last.query).toMatchObject({ page: 2, pageSize: 50 });
  });

  it('applies filters on the server and starts again from the first page', () => {
    answer(page(['a'], 100));
    store.setPaging({ page: 4, pageSize: 20 });
    TestBed.tick();

    store.setFilters({ ...NO_FILTERS, supplierIds: ['atlas-freight'], fromLocation: 'Shanghai' });
    TestBed.tick();

    expect(api.last.query).toMatchObject({ supplierIds: ['atlas-freight'], fromLocation: 'Shanghai', page: 1 });
  });

  it('ignores the answer to a query the user has already replaced', () => {
    const slow = api.last;

    store.setSort({ sortBy: 'price', sortDirection: 'asc' });
    TestBed.tick();
    answer(page(['fresh'], 1));

    // The first request finally answers, after the second one already has.
    slow.response.next(page(['stale'], 99));

    expect(store.items().map((item) => item.supplierId)).toEqual(['fresh']);
    expect(store.totalCount()).toBe(1);
  });

  it('keeps the page on screen while the next one is loading', () => {
    answer(page(['a', 'b'], 2));

    store.setPaging({ page: 2, pageSize: 20 });
    TestBed.tick();

    expect(store.loading()).toBe(true);
    expect(store.items().map((item) => item.supplierId)).toEqual(['a', 'b']);
  });

  it('reports a failed request and keeps the last page that did load', () => {
    answer(page(['a'], 1));

    store.refresh();
    TestBed.tick();
    api.last.response.error(new HttpErrorResponse({ status: 0 }));

    expect(store.loading()).toBe(false);
    expect(store.error()).toContain('not responding');
    expect(store.items().map((item) => item.supplierId)).toEqual(['a']);
  });

  it('reloads the same query on refresh and clears an earlier error', () => {
    api.last.response.error(new HttpErrorResponse({ status: 0 }));
    expect(store.error()).not.toBeNull();

    store.refresh();
    TestBed.tick();
    expect(api.requests).toHaveLength(2);
    expect(api.requests[1].query).toEqual(api.requests[0].query);

    answer(page(['a'], 1));
    expect(store.error()).toBeNull();
  });

  function answer(response: HistoryPage): void {
    api.last.response.next(response);
    api.last.response.complete();
  }
});

function page(supplierIds: string[], totalCount: number): HistoryPage {
  return { items: supplierIds.map(item), page: 1, pageSize: 20, totalCount };
}

function item(supplierId: string, index: number): HistoryItem {
  return {
    id: index + 1,
    searchId: 'search',
    date: '2026-12-01T10:00:00Z',
    fromLocation: 'Shanghai',
    toLocation: 'Rotterdam',
    supplierId,
    supplierName: supplierId,
    status: 'succeeded',
    price: 1000,
    responseTimeMs: 800,
  };
}
