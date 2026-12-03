import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { DurationPipe } from '../../../shared/ui/duration-pipe';
import { FlipList } from '../../../shared/ui/flip-list';
import { HighlightOnChange } from '../../../shared/ui/highlight-on-change';
import { SupplierRow } from '../state/search-reducer';

/**
 * The live price list. It keeps exactly one row per selected supplier from the first moment, so the list
 * never changes height, and it lets rows move instead of being rebuilt:
 *
 * - `track row.supplierId` makes Angular reuse each row's DOM node and only move it when the order changes;
 * - every row has the same fixed height, so a row changing from "waiting" to a price shifts nothing;
 * - `appFlipList` turns each move into a short glide.
 */
@Component({
  selector: 'app-results-list',
  imports: [CurrencyPipe, DurationPipe, FlipList, HighlightOnChange],
  templateUrl: './results-list.html',
  styleUrl: './results-list.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ResultsList {
  /** Rows in display order: cheapest first. */
  readonly rows = input.required<readonly SupplierRow[]>();

  /**
   * What the highlight watches: the answer a supplier has given, if it has given one. A row that goes back to
   * "waiting" when the next search starts, or is closed as "not received" or "no response" when a search is
   * cancelled or runs out of time, has received nothing, so the whole list must not flash at those moments.
   */
  protected arrival(row: SupplierRow): 'quoted' | 'failed' | null {
    return row.status === 'quoted' || row.status === 'failed' ? row.status : null;
  }
}
