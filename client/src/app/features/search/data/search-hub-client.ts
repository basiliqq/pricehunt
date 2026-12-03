import { Injectable } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, ISubscription, LogLevel } from '@microsoft/signalr';
import { Observable } from 'rxjs';

import { SearchCriteria, SearchEvent } from './search-models';

const HUB_URL = '/hubs/search';
const SEARCH_METHOD = 'Search';

/**
 * The client side of the search hub. It owns the one SignalR connection of the app and exposes a search
 * as a cold observable, which gives the rest of the code the usual RxJS contract:
 * subscribing starts a search on the server, unsubscribing cancels it there.
 */
@Injectable({ providedIn: 'root' })
export class SearchHubClient {
  private readonly connection: HubConnection = new HubConnectionBuilder()
    .withUrl(HUB_URL)
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Warning)
    .build();

  private connecting: Promise<void> | null = null;

  constructor() {
    // The connection is opened ahead of the first search, so that search does not pay for the handshake.
    // A failure is not fatal here: the first search tries again and reports the problem to the user.
    this.connect().catch(() => undefined);
  }

  search(criteria: SearchCriteria): Observable<SearchEvent> {
    return new Observable<SearchEvent>((subscriber) => {
      let stream: ISubscription<SearchEvent> | null = null;
      let unsubscribed = false;

      this.connect().then(
        () => {
          // The caller may have moved on while the connection was still being established.
          if (unsubscribed) {
            return;
          }

          stream = this.connection.stream<SearchEvent>(SEARCH_METHOD, criteria).subscribe({
            next: (event) => subscriber.next(event),
            error: (error: unknown) => {
              stream = null;
              subscriber.error(error);
            },
            complete: () => {
              stream = null;
              subscriber.complete();
            },
          });
        },
        (error: unknown) => subscriber.error(error),
      );

      return () => {
        unsubscribed = true;

        // Disposing a live stream sends CancelInvocation; the server then cancels the supplier calls.
        stream?.dispose();
        stream = null;
      };
    });
  }

  private connect(): Promise<void> {
    switch (this.connection.state) {
      case HubConnectionState.Connected:
        return Promise.resolve();

      case HubConnectionState.Disconnected:
        this.connecting ??= this.connection.start().finally(() => (this.connecting = null));
        return this.connecting;

      default:
        // Connecting: share the attempt in flight. Reconnecting or disconnecting: nothing can be sent right now.
        return (
          this.connecting ??
          Promise.reject(new Error('The connection to the server was lost. Reconnecting, please try again.'))
        );
    }
  }
}
