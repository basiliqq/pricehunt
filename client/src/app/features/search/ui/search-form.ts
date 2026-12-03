import { ChangeDetectionStrategy, Component, Signal, computed, effect, inject, input, output } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';

import { Supplier } from '../../../core/suppliers/supplier';
import { matchPorts } from '../../../shared/data/ports';
import { SupplierSelect } from '../../../shared/ui/supplier-select';
import { addDays, startOfToday, toIsoDate } from '../../../shared/util/dates';
import { SearchCriteria } from '../data/search-models';

const MAX_LOCATION_LENGTH = 100;

/**
 * The search form. A presentational component: it knows nothing about how a search is run and only reports
 * what the user asked for.
 */
@Component({
  selector: 'app-search-form',
  imports: [
    ReactiveFormsModule,
    MatAutocompleteModule,
    MatButtonModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatInputModule,
    SupplierSelect,
  ],
  templateUrl: './search-form.html',
  styleUrl: './search-form.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SearchForm {
  readonly suppliers = input.required<readonly Supplier[]>();
  readonly searching = input(false);

  readonly searchRequested = output<SearchCriteria>();
  readonly cancelRequested = output<void>();

  protected readonly today = startOfToday();
  protected readonly maxLocationLength = MAX_LOCATION_LENGTH;

  private readonly formBuilder = inject(NonNullableFormBuilder);

  // Sensible defaults, so the first search is one click away. The length of a location is limited by the
  // `maxlength` of its input, which Angular also applies as a validator.
  protected readonly form = this.formBuilder.group({
    fromLocation: ['Shanghai', Validators.required],
    toLocation: ['Rotterdam', [Validators.required, differsFrom('fromLocation')]],
    dates: this.formBuilder.group({
      start: this.formBuilder.control<Date | null>(addDays(this.today, 7), Validators.required),
      end: this.formBuilder.control<Date | null>(addDays(this.today, 21), Validators.required),
    }),
    supplierIds: this.formBuilder.control<string[]>([], Validators.required),
  });

  protected readonly dates = this.form.controls.dates.controls;

  protected readonly fromSuggestions = this.suggestionsFor(this.form.controls.fromLocation);
  protected readonly toSuggestions = this.suggestionsFor(this.form.controls.toLocation);

  constructor() {
    // All suppliers are selected by default: applied when the list arrives, never over the user's own choice.
    effect(() => {
      const suppliers = this.suppliers();
      const selection = this.form.controls.supplierIds;

      if (suppliers.length > 0 && selection.pristine) {
        selection.setValue(suppliers.map((supplier) => supplier.id));
      }
    });

    // "To" is validated against "From", so it has to be re-checked whenever "From" changes.
    this.form.controls.fromLocation.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.form.controls.toLocation.updateValueAndValidity());
  }

  /**
   * Each end of the range is validated against the other ("the start must not be after the end"), but Material
   * re-checks only the end that was typed into. Without this, typing a later start and then a later end left
   * the start marked invalid although the range had become correct.
   *
   * Called from `(dateInput)`, not from `valueChanges`: the control's value changes before the date picker has
   * stored the new date, and the other end's validator compares against what the picker has stored.
   */
  protected revalidate(otherEnd: FormControl<Date | null>): void {
    otherEnd.updateValueAndValidity();
  }

  /** The one message under the dates: the most specific thing that is wrong with them. */
  protected dateError(): string {
    const { start, end } = this.dates;

    if (start.hasError('matStartDateInvalid') || end.hasError('matEndDateInvalid')) {
      return 'The end date must not be earlier than the start date';
    }

    if (start.hasError('matDatepickerMin') || end.hasError('matDatepickerMin')) {
      return 'Choose dates starting today or later';
    }

    return 'Enter both dates';
  }

  protected submit(): void {
    const { fromLocation, toLocation, dates, supplierIds } = this.form.getRawValue();

    if (this.form.invalid || dates.start === null || dates.end === null) {
      this.form.markAllAsTouched();
      return;
    }

    this.searchRequested.emit({
      fromLocation: fromLocation.trim(),
      toLocation: toLocation.trim(),
      fromDate: toIsoDate(dates.start),
      toDate: toIsoDate(dates.end),
      supplierIds,
    });
  }

  private suggestionsFor(control: FormControl<string>): Signal<readonly string[]> {
    const text = toSignal(control.valueChanges, { initialValue: control.value });
    return computed(() => matchPorts(text()));
  }
}

/** Fails when the control holds the same location as its sibling, ignoring case and surrounding spaces. */
function differsFrom(siblingName: string): ValidatorFn {
  return (control: AbstractControl<string>): ValidationErrors | null => {
    const sibling = control.parent?.get(siblingName)?.value as string | undefined;
    const same = sibling !== undefined && normalise(sibling) !== '' && normalise(sibling) === normalise(control.value);

    return same ? { sameLocation: true } : null;
  };
}

function normalise(location: string): string {
  return location.trim().toLowerCase();
}
