import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { addDays, fromIsoDate } from '../../../shared/util/dates';
import { HistoryResponse, HistoryQuery } from './history-models';

@Injectable({ providedIn: 'root' })
export class HistoryApi {
  private readonly http = inject(HttpClient);

  getPage(query: HistoryQuery): Observable<HistoryResponse> {
    return this.http.get<HistoryResponse>('/api/history', { params: toHttpParams(query) });
  }
}

/**
 * Builds the query string. Filters that are not set are left out altogether, so the URL says only what was asked.
 *
 * The chosen days are sent as the instants at which they start and end. A "day" in the filter is the user's
 * calendar day, and the browser is the one that knows when that day begins: the server only compares timestamps
 * and needs no time-zone data of its own.
 */
export function toHttpParams(query: HistoryQuery): HttpParams {
  let params = new HttpParams()
    .set('page', query.page)
    .set('pageSize', query.pageSize)
    .set('sortBy', query.sortBy)
    .set('sortDirection', query.sortDirection);

  if (query.startDate !== null) {
    params = params.set('from', fromIsoDate(query.startDate).toISOString());
  }

  if (query.endDate !== null) {
    // The end date is included in full, so the period runs up to the first moment of the day after it.
    params = params.set('until', addDays(fromIsoDate(query.endDate), 1).toISOString());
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
