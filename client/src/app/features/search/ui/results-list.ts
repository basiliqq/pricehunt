import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { DurationPipe } from '../../../shared/ui/duration-pipe';
import { FlipList } from '../../../shared/ui/flip-list';
import { HighlightOnChange } from '../../../shared/ui/highlight-on-change';
import { SupplierRow } from '../state/search-state';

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
}
