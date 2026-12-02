import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSortModule, Sort } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';

import { DurationPipe } from '../../../shared/ui/duration-pipe';
import {
  HistoryItem,
  HistoryPaging,
  HistorySort,
  HistorySortField,
  ResponseStatus,
} from '../data/history-models';

const STATUS_LABELS: Record<ResponseStatus, string> = {
  succeeded: 'Price received',
  failed: 'Failed',
  timedOut: 'No response',
};

/**
 * The history table. It displays exactly the page it is given and reports what the user asks for:
 * sorting and paging are done by the server, so the table works the same for ten rows and for ten million.
 */
@Component({
  selector: 'app-history-table',
  imports: [CurrencyPipe, DatePipe, DurationPipe, MatPaginatorModule, MatProgressBarModule, MatSortModule, MatTableModule],
  templateUrl: './history-table.html',
  styleUrl: './history-table.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HistoryTable {
  readonly items = input.required<readonly HistoryItem[]>();
  readonly totalCount = input.required<number>();
  readonly sort = input.required<HistorySort>();
  readonly paging = input.required<HistoryPaging>();
  readonly loading = input(false);

  readonly sortChange = output<HistorySort>();
  readonly pagingChange = output<HistoryPaging>();

  /** Column ids double as the API's sort field names. */
  protected readonly columns: readonly HistorySortField[] = ['date', 'route', 'supplier', 'price', 'responseTime', 'status'];
  protected readonly pageSizes = [10, 20, 50];

  protected trackById(_index: number, item: HistoryItem): number {
    return item.id;
  }

  protected statusLabel(status: ResponseStatus): string {
    return STATUS_LABELS[status];
  }

  protected onSort(sort: Sort): void {
    this.sortChange.emit({
      sortBy: sort.active as HistorySortField,
      sortDirection: sort.direction === 'asc' ? 'asc' : 'desc',
    });
  }

  protected onPage(event: PageEvent): void {
    this.pagingChange.emit({ page: event.pageIndex + 1, pageSize: event.pageSize });
  }
}
