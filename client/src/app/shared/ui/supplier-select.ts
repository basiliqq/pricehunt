import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';

import { Supplier } from '../../core/suppliers/supplier';

/**
 * Multi-select of suppliers with "select all" and "clear" shortcuts. Used by the search form and by the
 * history filters, which is why it works on a form control handed in by its parent.
 */
@Component({
  selector: 'app-supplier-select',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatSelectModule],
  templateUrl: './supplier-select.html',
  styleUrl: './supplier-select.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SupplierSelect {
  readonly control = input.required<FormControl<string[]>>();
  readonly suppliers = input.required<readonly Supplier[]>();
  readonly label = input('Suppliers');

  /** Shown in the closed field when nothing is selected, for example "All suppliers" on a filter. */
  readonly emptyText = input('');
  readonly requiredMessage = input('Select at least one supplier');

  /** `fixed` reserves room for the error message, so the form does not grow when one appears. */
  readonly subscriptSizing = input<'fixed' | 'dynamic'>('fixed');

  protected summary(): string {
    const selected = this.control().value;
    const suppliers = this.suppliers();

    if (selected.length === 0) {
      return this.emptyText();
    }

    if (selected.length === suppliers.length) {
      return `All suppliers (${suppliers.length})`;
    }

    if (selected.length === 1) {
      return suppliers.find((supplier) => supplier.id === selected[0])?.name ?? '1 supplier';
    }

    return `${selected.length} of ${suppliers.length} suppliers`;
  }

  protected selectAll(): void {
    this.setValue(this.suppliers().map((supplier) => supplier.id));
  }

  protected clear(): void {
    this.setValue([]);
  }

  private setValue(supplierIds: string[]): void {
    const control = this.control();
    control.setValue(supplierIds);
    control.markAsDirty();
    control.markAsTouched();
  }
}
