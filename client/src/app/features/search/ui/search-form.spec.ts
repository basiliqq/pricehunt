import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNativeDateAdapter } from '@angular/material/core';

import { Supplier } from '../../../core/suppliers/supplier';
import { addDays, startOfToday, toIsoDate } from '../../../shared/util/dates';
import { SearchCriteria } from '../data/search-models';
import { SearchForm } from './search-form';

const SUPPLIERS: readonly Supplier[] = [
  { id: 'atlas', name: 'Atlas Freight' },
  { id: 'bravo', name: 'Bravo Lines' },
];

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

describe('SearchForm', () => {
  let fixture: ComponentFixture<SearchForm>;
  let requested: SearchCriteria[];

  // The form starts with a range from a week ahead to three weeks ahead.
  const today = startOfToday();
  const inDays = (days: number): Date => addDays(today, days);

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideNativeDateAdapter()] });

    fixture = TestBed.createComponent(SearchForm);
    fixture.componentRef.setInput('suppliers', SUPPLIERS);

    requested = [];
    fixture.componentInstance.searchRequested.subscribe((criteria) => requested.push(criteria));

    await fixture.whenStable();
  });

  it('is ready to search as it opens: a route, dates and every supplier are filled in', async () => {
    await submit();

    expect(requested).toEqual([
      {
        fromLocation: 'Shanghai',
        toLocation: 'Rotterdam',
        fromDate: toIsoDate(inDays(7)),
        toDate: toIsoDate(inDays(21)),
        supplierIds: ['atlas', 'bravo'],
      },
    ]);
  });

  it('accepts a later range typed start first, although the new start is after the old end', async () => {
    await type('From date', inDays(30));
    await type('To date', inDays(40));
    await submit();

    expect(errorText()).toBe('');
    expect(requestedDates()).toEqual([[toIsoDate(inDays(30)), toIsoDate(inDays(40))]]);
  });

  it('accepts an earlier range typed end first, although the new end is before the old start', async () => {
    await type('To date', inDays(3));
    await type('From date', inDays(1));
    await submit();

    expect(errorText()).toBe('');
    expect(requestedDates()).toEqual([[toIsoDate(inDays(1)), toIsoDate(inDays(3))]]);
  });

  it('refuses a range that ends before it starts, and says so', async () => {
    await type('From date', inDays(30));
    await submit();

    expect(requested).toEqual([]);
    expect(errorText()).toBe('The end date must not be earlier than the start date');
  });

  it('refuses a date in the past, and says so', async () => {
    await type('From date', inDays(-1));
    await submit();

    expect(requested).toEqual([]);
    expect(errorText()).toBe('Choose dates starting today or later');
  });

  it('asks for both dates when one is missing or is not a date', async () => {
    await typeText('To date', 'soon');
    await submit();

    expect(requested).toEqual([]);
    expect(errorText()).toBe('Enter both dates');
  });

  /** Types a date the way a person would write it, for example "5 Jan 2027". */
  function type(field: 'From date' | 'To date', date: Date): Promise<void> {
    return typeText(field, `${date.getDate()} ${MONTHS[date.getMonth()]} ${date.getFullYear()}`);
  }

  async function typeText(field: 'From date' | 'To date', text: string): Promise<void> {
    const input = element().querySelector<HTMLInputElement>(`input[aria-label="${field}"]`);

    if (input === null) {
      throw new Error(`There is no "${field}" input.`);
    }

    input.value = text;
    input.dispatchEvent(new Event('input', { bubbles: true }));
    await fixture.whenStable();
  }

  async function submit(): Promise<void> {
    element().querySelector<HTMLButtonElement>('button[type="submit"]')?.click();
    await fixture.whenStable();
  }

  /** The date range of every search the form has asked for. */
  function requestedDates(): string[][] {
    return requested.map(({ fromDate, toDate }) => [fromDate, toDate]);
  }

  /** The message under the date range, or an empty string when the dates are fine. */
  function errorText(): string {
    const field = element().querySelector('mat-date-range-input')?.closest('mat-form-field');

    return field?.querySelector('mat-error')?.textContent?.trim() ?? '';
  }

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }
});
