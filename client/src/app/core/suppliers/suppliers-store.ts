import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';

import { Supplier } from './supplier';

type LoadStatus = 'loading' | 'ready' | 'error';

/**
 * The supplier catalogue. Loaded once and shared by both screens: the search form and the history
 * filters offer the same list.
 */
@Injectable({ providedIn: 'root' })
export class SuppliersStore {
  private readonly http = inject(HttpClient);

  private readonly state = signal<{ status: LoadStatus; suppliers: readonly Supplier[] }>({
    status: 'loading',
    suppliers: [],
  });

  readonly suppliers = computed(() => this.state().suppliers);
  readonly status = computed(() => this.state().status);

  constructor() {
    this.load();
  }

  /** Also the retry action when the first attempt failed. */
  load(): void {
    this.state.set({ status: 'loading', suppliers: [] });

    this.http.get<Supplier[]>('/api/suppliers').subscribe({
      next: (suppliers) => this.state.set({ status: 'ready', suppliers }),
      error: () => this.state.set({ status: 'error', suppliers: [] }),
    });
  }
}
