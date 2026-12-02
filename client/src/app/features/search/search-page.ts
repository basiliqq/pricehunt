import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';

import { SuppliersStore } from '../../core/suppliers/suppliers-store';
import { SearchCriteria } from './data/search-models';
import { SearchStore } from './state/search-store';
import { ResultsList } from './ui/results-list';
import { SearchForm } from './ui/search-form';
import { SearchProgress } from './ui/search-progress';

/** The search screen. A container: it connects the stores to presentational components and holds no logic of its own. */
@Component({
  selector: 'app-search-page',
  imports: [DatePipe, MatButtonModule, ResultsList, SearchForm, SearchProgress],
  templateUrl: './search-page.html',
  styleUrl: './search-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SearchPage {
  protected readonly store = inject(SearchStore);
  protected readonly suppliers = inject(SuppliersStore);

  constructor() {
    this.store.prepare();
  }

  protected search(criteria: SearchCriteria): void {
    this.store.search(criteria, this.suppliers.suppliers());
  }
}
