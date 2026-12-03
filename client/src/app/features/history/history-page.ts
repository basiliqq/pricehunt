import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';

import { SuppliersStore } from '../../core/suppliers/suppliers-store';
import { HistoryStore } from './state/history-store';
import { HistoryFiltersForm } from './ui/history-filters';
import { HistoryTable } from './ui/history-table';

/**
 * The history screen. The store is provided here, not in root: its filters and page belong to one visit
 * of the screen and are released when the user leaves it.
 */
@Component({
  selector: 'app-history-page',
  imports: [MatButtonModule, HistoryFiltersForm, HistoryTable],
  providers: [HistoryStore],
  templateUrl: './history-page.html',
  styleUrl: './history-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HistoryPage {
  protected readonly store = inject(HistoryStore);
  protected readonly suppliers = inject(SuppliersStore);

  /** "Refresh" and "Try again": loads the table again, and the supplier list too if it never arrived. */
  protected reload(): void {
    if (this.suppliers.failed()) {
      this.suppliers.load();
    }

    this.store.refresh();
  }
}
