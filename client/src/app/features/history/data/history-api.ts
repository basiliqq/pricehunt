import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { HistoryPage, HistoryQuery } from './history-models';

@Injectable({ providedIn: 'root' })
export class HistoryApi {
  private readonly http = inject(HttpClient);

  getPage(query: HistoryQuery): Observable<HistoryPage> {
    return this.http.get<HistoryPage>('/api/history', { params: toHttpParams(query, browserTimeZone()) });
  }
}

/**
 * Builds the query string. Filters that are not set are left out altogether, so the URL says only what was asked.
 *
 * The time zone travels with the dates: a "day" in the filter is the user's calendar day, and only the browser
 * knows which zone that is.
 */
export function toHttpParams(query: HistoryQuery, timeZone: string): HttpParams {
  let params = new HttpParams()
    .set('page', query.page)
    .set('pageSize', query.pageSize)
    .set('sortBy', query.sortBy)
    .set('sortDirection', query.sortDirection);

  if (query.startDate !== null) {
    params = params.set('startDate', query.startDate);
  }

  if (query.endDate !== null) {
    params = params.set('endDate', query.endDate);
  }

  if (query.startDate !== null || query.endDate !== null) {
    params = params.set('timeZone', timeZone);
  }

  for (const supplierId of query.supplierIds) {
    params = params.append('supplierIds', supplierId);
  }

  if (query.fromLocation.trim() !== '') {
    params = params.set('fromLocation', query.fromLocation.trim());
  }

  if (query.toLocation.trim() !== '') {
    params = params.set('toLocation', query.toLocation.trim());
  }

  if (query.status !== null) {
    params = params.set('status', query.status);
  }

  return params;
}

function browserTimeZone(): string {
  return Intl.DateTimeFormat().resolvedOptions().timeZone;
}
