import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { debounceTime, distinctUntilChanged, map, skip, startWith } from 'rxjs';

import { Supplier } from '../../../core/suppliers/supplier';
import { SupplierSelect } from '../../../shared/ui/supplier-select';
import { toIsoDate } from '../../../shared/util/dates';
import { HistoryFilters, NO_FILTERS, ResponseStatus } from '../data/history-models';

const DEBOUNCE_MS = 300;

/**
 * The history filters. Changes apply by themselves: there is no "Apply" button, and typing in a text field
 * does not send a request per keystroke.
 */
@Component({
  selector: 'app-history-filters',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    SupplierSelect,
  ],
  templateUrl: './history-filters.html',
  styleUrl: './history-filters.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HistoryFiltersForm {
  readonly suppliers = input.required<readonly Supplier[]>();

  readonly filtersChange = output<HistoryFilters>();

  protected readonly statuses: readonly { value: ResponseStatus; label: string }[] = [
    { value: 'succeeded', label: 'Price received' },
    { value: 'failed', label: 'Failed' },
    { value: 'timedOut', label: 'No response' },
  ];

  private readonly formBuilder = inject(NonNullableFormBuilder);

  protected readonly form = this.formBuilder.group({
    dates: this.formBuilder.group({
      start: this.formBuilder.control<Date | null>(null),
      end: this.formBuilder.control<Date | null>(null),
    }),
    supplierIds: this.formBuilder.control<string[]>([]),
    fromLocation: '',
    toLocation: '',
    status: this.formBuilder.control<ResponseStatus | null>(null),
  });

  constructor() {
    this.form.valueChanges
      .pipe(
        debounceTime(DEBOUNCE_MS),
        map(() => this.toFilters()),
        // A change that leaves the filters the same (trailing spaces, say) should not reload the table.
        // The form opens with no filters, and that is what the first change is compared with.
        startWith(NO_FILTERS),
        distinctUntilChanged((previous, current) => JSON.stringify(previous) === JSON.stringify(current)),
        skip(1),
        takeUntilDestroyed(),
      )
      .subscribe((filters) => this.filtersChange.emit(filters));
  }

  protected get hasFilters(): boolean {
    const { startDate, endDate, supplierIds, fromLocation, toLocation, status } = this.toFilters();
    return (
      startDate !== null ||
      endDate !== null ||
      supplierIds.length > 0 ||
      fromLocation !== '' ||
      toLocation !== '' ||
      status !== null
    );
  }

  protected clear(): void {
    this.form.reset();
  }

  private toFilters(): HistoryFilters {
    const { dates, supplierIds, fromLocation, toLocation, status } = this.form.getRawValue();
    const allSelected = supplierIds.length === this.suppliers().length;

    return {
      startDate: dates.start ? toIsoDate(dates.start) : null,
      endDate: dates.end ? toIsoDate(dates.end) : null,
      // Selecting every supplier is the same as not filtering by supplier.
      supplierIds: allSelected ? [] : supplierIds,
      fromLocation: fromLocation.trim(),
      toLocation: toLocation.trim(),
      status,
    };
  }
}
