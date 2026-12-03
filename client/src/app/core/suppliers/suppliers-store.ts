import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';

import { Supplier } from './supplier';

/**
 * The supplier catalogue. Loaded once and shared by both screens: the search form and the history
 * filters offer the same list.
 */
@Injectable({ providedIn: 'root' })
export class SuppliersStore {
  private readonly http = inject(HttpClient);

  private readonly suppliersState = signal<readonly Supplier[]>([]);
  private readonly failedState = signal(false);

  readonly suppliers = this.suppliersState.asReadonly();

  /** The list could not be loaded; `load()` tries again. */
  readonly failed = this.failedState.asReadonly();

  constructor() {
    this.load();
  }

  /** Also the retry action when an attempt has failed. */
  load(): void {
    this.failedState.set(false);

    this.http.get<Supplier[]>('/api/suppliers').subscribe({
      next: (suppliers) => this.suppliersState.set(suppliers),
      error: () => this.failedState.set(true),
    });
  }
}
