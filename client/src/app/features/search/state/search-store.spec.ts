import { TestBed } from '@angular/core/testing';
import { Observable, Subject, finalize } from 'rxjs';

import { Supplier } from '../../../core/suppliers/supplier';
import { SearchHubClient } from '../data/search-hub-client';
import { SearchCriteria, SearchEvent } from '../data/search-models';
import { SearchStore } from './search-store';

const ATLAS: Supplier = { id: 'atlas', name: 'Atlas Freight' };
const BRAVO: Supplier = { id: 'bravo', name: 'BlueWave Lines' };
const SUPPLIERS = [ATLAS, BRAVO];

/** Stands in for the SignalR client: every search is a subject the test feeds by hand. */
class FakeSearchHub {
  readonly searches: { criteria: SearchCriteria; events: Subject<SearchEvent>; closed: boolean }[] = [];

  warmUp(): void {
    // Nothing to connect to.
  }

  search(criteria: SearchCriteria): Observable<SearchEvent> {
    const run = { criteria, events: new Subject<SearchEvent>(), closed: false };
    this.searches.push(run);

    // `finalize` fires on unsubscribe: that is the moment the real client sends CancelInvocation.
    return run.events.pipe(finalize(() => (run.closed = true)));
  }
}

describe('SearchStore', () => {
  let hub: FakeSearchHub;
  let store: SearchStore;

  beforeEach(() => {
    hub = new FakeSearchHub();
    TestBed.configureTestingModule({ providers: [{ provide: SearchHubClient, useValue: hub }] });
    store = TestBed.inject(SearchStore);
  });

  it('starts idle', () => {
    expect(store.phase()).toBe('idle');
    expect(store.rows()).toEqual([]);
  });

  it('shows the selected suppliers as pending the moment a search starts', () => {
    store.search(criteria('Rotterdam', ['bravo']), SUPPLIERS);

    expect(store.isSearching()).toBe(true);
    expect(store.rows().map((row) => [row.supplierId, row.status])).toEqual([['bravo', 'pending']]);
    expect(hub.searches[0].criteria.toLocation).toBe('Rotterdam');
  });

  it('applies the events of the running search', () => {
    store.search(criteria('Rotterdam'), SUPPLIERS);
    const { events } = hub.searches[0];

    events.next(started('first'));
    events.next(quote('first', 'bravo', 1500));
    expect(store.respondedCount()).toBe(1);

    events.next(quote('first', 'atlas', 900));
    expect(store.rows().map((row) => row.supplierId)).toEqual(['atlas', 'bravo']);

    events.next(ended('first', 'completed'));
    events.complete();

    expect(store.phase()).toBe('completed');
    expect(store.durationMs()).toBe(3200);
  });

  describe('starting a new search', () => {
    it('closes the stream of the previous one, which cancels it on the server', () => {
      store.search(criteria('Rotterdam'), SUPPLIERS);
      expect(hub.searches[0].closed).toBe(false);

      store.search(criteria('Hamburg'), SUPPLIERS);

      expect(hub.searches[0].closed).toBe(true);
      expect(hub.searches[1].closed).toBe(false);
    });

    it('never shows a late result of the old search', () => {
      store.search(criteria('Rotterdam'), SUPPLIERS);
      const old = hub.searches[0].events;
      old.next(started('first'));
      old.next(quote('first', 'atlas', 900));

      store.search(criteria('Hamburg'), SUPPLIERS);
      const current = hub.searches[1].events;
      current.next(started('second'));

      // The old search keeps talking after it was replaced.
      old.next(quote('first', 'bravo', 1));
      old.next(ended('first', 'completed'));

      expect(store.criteria()?.toLocation).toBe('Hamburg');
      expect(store.phase()).toBe('searching');
      expect(store.rows().map((row) => row.status)).toEqual(['pending', 'pending']);

      current.next(quote('second', 'bravo', 2000));
      expect(store.rows().map((row) => [row.supplierId, row.price])).toEqual([
        ['bravo', 2000],
        ['atlas', null],
      ]);
    });

    it('starts from a clean list', () => {
      store.search(criteria('Rotterdam'), SUPPLIERS);
      hub.searches[0].events.next(started('first'));
      hub.searches[0].events.next(quote('first', 'atlas', 900));

      store.search(criteria('Hamburg'), SUPPLIERS);

      expect(store.respondedCount()).toBe(0);
      expect(store.rows().every((row) => row.status === 'pending')).toBe(true);
    });
  });

  it('cancels on request and keeps the prices that had arrived', () => {
    store.search(criteria('Rotterdam'), SUPPLIERS);
    const { events } = hub.searches[0];
    events.next(started('first'));
    events.next(quote('first', 'atlas', 900));

    store.cancel();

    expect(hub.searches[0].closed).toBe(true);
    expect(store.phase()).toBe('cancelled');
    expect(store.rows().map((row) => row.status)).toEqual(['quoted', 'cancelled']);
  });

  it('shows the message of a validation error raised by the hub', () => {
    store.search(criteria('Rotterdam'), SUPPLIERS);

    hub.searches[0].events.error(
      new Error("An unexpected error occurred invoking 'Search' on the server. HubException: To location is required."),
    );

    expect(store.phase()).toBe('failed');
    expect(store.error()).toBe('To location is required.');
  });

  it('explains a connection failure without technical detail', () => {
    store.search(criteria('Rotterdam'), SUPPLIERS);

    hub.searches[0].events.error(new Error('Failed to complete negotiation with the server: Error: 500'));

    expect(store.phase()).toBe('failed');
    expect(store.error()).toBe('Could not reach the server. Check that the API is running and try again.');
  });

  it('treats a stream that closes without "ended" as a failure', () => {
    store.search(criteria('Rotterdam'), SUPPLIERS);
    hub.searches[0].events.next(started('first'));

    hub.searches[0].events.complete();

    expect(store.phase()).toBe('failed');
  });
});

function criteria(toLocation: string, supplierIds: string[] = ['atlas', 'bravo']): SearchCriteria {
  return { fromLocation: 'Shanghai', toLocation, fromDate: '2026-12-10', toDate: '2026-12-20', supplierIds };
}

function started(searchId: string): SearchEvent {
  return { type: 'started', searchId, startedAt: '2026-12-01T09:00:00Z', timeoutMs: 6000, suppliers: SUPPLIERS };
}

function quote(searchId: string, supplierId: string, price: number): SearchEvent {
  return { type: 'quote', searchId, supplierId, supplierName: supplierId, price, responseTimeMs: 1000 };
}

function ended(searchId: string, status: 'completed' | 'timedOut'): SearchEvent {
  return { type: 'ended', searchId, status, respondedCount: 2, supplierCount: 2, durationMs: 3200 };
}
