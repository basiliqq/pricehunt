import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { MatProgressBarModule } from '@angular/material/progress-bar';

import { SearchPhase } from '../state/search-state';

const STATUS_LABELS: Record<SearchPhase, string> = {
  idle: '',
  searching: 'Searching…',
  completed: 'Completed',
  timedOut: 'Timed out',
  cancelled: 'Cancelled',
  failed: 'Failed',
};

/** "5 of 7 suppliers responded", a progress bar and a clear final state. */
@Component({
  selector: 'app-search-progress',
  imports: [MatProgressBarModule],
  templateUrl: './search-progress.html',
  styleUrl: './search-progress.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SearchProgress {
  readonly phase = input.required<SearchPhase>();
  readonly responded = input.required<number>();
  readonly total = input.required<number>();
  readonly durationMs = input<number | null>(null);
  readonly error = input<string | null>(null);

  protected readonly statusLabel = computed(() => STATUS_LABELS[this.phase()]);

  protected readonly percent = computed(() => (this.total() === 0 ? 0 : (this.responded() / this.total()) * 100));

  /** What the final state means for the list below. */
  protected readonly detail = computed(() => {
    const seconds = this.durationMs() === null ? null : ((this.durationMs() ?? 0) / 1000).toFixed(1);

    switch (this.phase()) {
      case 'completed':
        return `Every supplier answered in ${seconds} s.`;
      case 'timedOut':
        return `The search stopped after ${seconds} s. Suppliers that had not answered by then are marked "No response".`;
      case 'cancelled':
        return 'The search was stopped. Prices received before that are kept.';
      case 'failed':
        return this.error() ?? 'The search could not be completed.';
      default:
        return '';
    }
  });
}
