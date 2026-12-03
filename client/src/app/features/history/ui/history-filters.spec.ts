import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNativeDateAdapter } from '@angular/material/core';

import { Supplier } from '../../../core/suppliers/supplier';
import { HistoryFilters, NO_FILTERS } from '../data/history-models';
import { HistoryFiltersForm } from './history-filters';

const SUPPLIERS: readonly Supplier[] = [
  { id: 'atlas', name: 'Atlas Freight' },
  { id: 'bravo', name: 'Bravo Lines' },
];

/** The form waits this long after the last change before it reports the filters. */
const DEBOUNCE_MS = 300;

describe('HistoryFiltersForm', () => {
  let fixture: ComponentFixture<HistoryFiltersForm>;
  let reported: HistoryFilters[];

  beforeEach(async () => {
    // Only the clock that the debounce waits on is faked. Angular settles the fixture with real timers.
    vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval', 'Date'] });

    TestBed.configureTestingModule({ providers: [provideNativeDateAdapter()] });

    fixture = TestBed.createComponent(HistoryFiltersForm);
    fixture.componentRef.setInput('suppliers', SUPPLIERS);

    reported = [];
    fixture.componentInstance.filtersChange.subscribe((filters) => reported.push(filters));

    await fixture.whenStable();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('reports the filters once, after the user has stopped typing', async () => {
    await type('fromLocation', 'Sha');
    vi.advanceTimersByTime(DEBOUNCE_MS - 1);

    await type('fromLocation', 'Shanghai');
    vi.advanceTimersByTime(DEBOUNCE_MS - 1);
    expect(reported).toEqual([]);

    vi.advanceTimersByTime(1);
    expect(reported).toEqual([{ ...NO_FILTERS, fromLocation: 'Shanghai' }]);
  });

  it('does not report a first change that leaves the filters as they were', async () => {
    // Spaces only. The text is trimmed, so there are still no filters and the table has nothing to reload.
    await type('fromLocation', '   ');
    vi.advanceTimersByTime(DEBOUNCE_MS);

    expect(reported).toEqual([]);
  });

  it('reports that there are no filters again when the last one is removed', async () => {
    await type('toLocation', 'Rotterdam');
    vi.advanceTimersByTime(DEBOUNCE_MS);

    await type('toLocation', '');
    vi.advanceTimersByTime(DEBOUNCE_MS);

    expect(reported).toEqual([{ ...NO_FILTERS, toLocation: 'Rotterdam' }, NO_FILTERS]);
  });

  async function type(control: 'fromLocation' | 'toLocation', text: string): Promise<void> {
    const input = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>(
      `input[formcontrolname="${control}"]`,
    );

    if (input === null) {
      throw new Error(`There is no "${control}" input.`);
    }

    input.value = text;
    input.dispatchEvent(new Event('input', { bubbles: true }));
    await fixture.whenStable();
  }
});
