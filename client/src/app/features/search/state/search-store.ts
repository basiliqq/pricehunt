import { Injectable, computed, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';

import { Supplier } from '../../../core/suppliers/supplier';
import { SearchHubClient } from '../data/search-hub-client';
import { SearchCriteria } from '../data/search-models';
import {
  applyEvent,
  idleState,
  respondedCount,
  searchCancelled,
  searchFailed,
  searchRequested,
} from './search-state';

/**
 * Runs searches and holds what the search screen shows. Provided in root, so the results survive a trip
 * to the history screen and back.
 *
 * A result of an old search can never show up in a new one. Three things stand in the way:
 * 1. `search()` unsubscribes from the previous stream before it starts the next. After `unsubscribe()` RxJS
 *    delivers nothing more to that subscriber. This alone is enough.
 * 2. Unsubscribing disposes the SignalR stream. The client library drops items of a disposed invocation,
 *    and the server cancels the search itself.
 * 3. Every `quote`, `failure` and `ended` event carries its `searchId`, and the reducer ignores those of any
 *    search but the current one. A second line of defence, not a guard that stands alone: the reducer learns
 *    the current id from the first `started` event it is given, so 1 and 2 are what keep an old one away.
 */
@Injectable({ providedIn: 'root' })
export class SearchStore {
  private readonly hub = inject(SearchHubClient);

  private readonly state = signal(idleState);
  private stream: Subscription | null = null;

  readonly phase = computed(() => this.state().phase);
  readonly rows = computed(() => this.state().rows);
  readonly criteria = computed(() => this.state().criteria);
  readonly durationMs = computed(() => this.state().durationMs);
  readonly error = computed(() => this.state().error);
  readonly respondedCount = computed(() => respondedCount(this.state()));
  readonly isSearching = computed(() => this.state().phase === 'searching');

  /** Opens the hub connection early, so the first search starts without a handshake delay. */
  prepare(): void {
    this.hub.warmUp();
  }

  /** Starts a search. A search that is still running is cancelled first, here and on the server. */
  search(criteria: SearchCriteria, suppliers: readonly Supplier[]): void {
    this.stream?.unsubscribe();

    const selected = suppliers.filter((supplier) => criteria.supplierIds.includes(supplier.id));
    this.state.set(searchRequested(criteria, selected));

    this.stream = this.hub.search(criteria).subscribe({
      next: (event) => this.state.update((state) => applyEvent(state, event)),
      error: (error: unknown) => this.state.update((state) => searchFailed(state, describe(error))),
      // The server always sends "ended" before it completes the stream. Completing without it means
      // the stream was cut short.
      complete: () => this.state.update((state) => searchFailed(state, 'The search ended unexpectedly.')),
    });
  }

  cancel(): void {
    this.stream?.unsubscribe();
    this.stream = null;
    this.state.update(searchCancelled);
  }
}

const HUB_ERROR_PREFIX = 'HubException: ';

function describe(error: unknown): string {
  const message = error instanceof Error ? error.message : '';

  // Errors raised deliberately by the hub (validation) arrive as "... HubException: <text for the user>".
  const hubMessageStart = message.indexOf(HUB_ERROR_PREFIX);
  if (hubMessageStart !== -1) {
    return message.slice(hubMessageStart + HUB_ERROR_PREFIX.length);
  }

  if (message.includes('Reconnecting')) {
    return message;
  }

  return 'Could not reach the server. Check that the API is running and try again.';
}
