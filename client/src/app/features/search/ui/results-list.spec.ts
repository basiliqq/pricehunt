import { ComponentFixture, TestBed } from '@angular/core/testing';

import { SupplierRow } from '../state/search-reducer';
import { ResultsList } from './results-list';

describe('ResultsList', () => {
  let fixture: ComponentFixture<ResultsList>;

  beforeEach(() => {
    // jsdom has no Web Animations API, so the animations are recorded instead of played.
    Element.prototype.animate = vi.fn(() => ({ cancel: () => undefined }) as unknown as Animation);

    fixture = TestBed.createComponent(ResultsList);
  });

  it('shows rows in the order it is given, with the cheapest marked as the best price', async () => {
    await render([quoted('delta', 1200), quoted('atlas', 1900), pending('bravo')]);

    expect(rowElements().map((row) => row.dataset['supplier'])).toEqual(['delta', 'atlas', 'bravo']);
    expect(rowElements()[0].textContent).toContain('Best price');
    expect(rowElements()[0].textContent).toContain('$1,200.00');
    expect(rowElements()[1].textContent).not.toContain('Best price');
    expect(rowElements()[2].textContent).toContain('Waiting for a price');
  });

  it('moves the existing DOM nodes when the order changes instead of rebuilding them', async () => {
    await render([quoted('atlas', 1900), pending('bravo'), pending('delta')]);
    const before = new Map(rowElements().map((row) => [row.dataset['supplier'], row]));

    // Delta answers with the lowest price and jumps from last place to first.
    await render([quoted('delta', 1200), quoted('atlas', 1900), pending('bravo')]);
    const after = rowElements();

    expect(after.map((row) => row.dataset['supplier'])).toEqual(['delta', 'atlas', 'bravo']);

    // The very same elements, in a new order: nothing was destroyed and re-created, so nothing can flicker.
    for (const row of after) {
      expect(row).toBe(before.get(row.dataset['supplier']));
    }
  });

  it('highlights only the row that has just received its answer', async () => {
    await render([quoted('atlas', 1900), pending('bravo'), pending('delta')]);
    expect(Element.prototype.animate).not.toHaveBeenCalled();

    await render([quoted('delta', 1200), quoted('atlas', 1900), pending('bravo')]);

    const highlighted = vi.mocked(Element.prototype.animate).mock.contexts as HTMLElement[];
    expect(highlighted.map((row) => row.dataset['supplier'])).toEqual(['delta']);
  });

  it('fades the highlight into the background the row has by itself', async () => {
    await render([pending('atlas'), pending('bravo')]);

    await render([quoted('atlas', 1900), pending('bravo')]);

    // One keyframe, at the start: the animation ends on the row's own background, whatever that is. The cheapest
    // row has a tint of its own and must not lose it for a moment and get it back with a jump.
    const [keyframes] = vi.mocked(Element.prototype.animate).mock.calls[0];
    expect(keyframes).toEqual([{ backgroundColor: expect.any(String), offset: 0 }]);
  });

  it('highlights a supplier that answers with a failure too', async () => {
    await render([pending('atlas'), pending('bravo')]);

    await render([pending('atlas'), { ...pending('bravo'), status: 'failed', reason: 'Unavailable.' }]);

    const highlighted = vi.mocked(Element.prototype.animate).mock.contexts as HTMLElement[];
    expect(highlighted.map((row) => row.dataset['supplier'])).toEqual(['bravo']);
  });

  it('does not flash the list when the next search puts every row back to waiting', async () => {
    await render([quoted('delta', 1200), quoted('atlas', 1900), { ...pending('bravo'), status: 'failed' }]);

    await render([pending('delta'), pending('atlas'), pending('bravo')]);

    expect(Element.prototype.animate).not.toHaveBeenCalled();
  });

  it('does not flash rows that are closed without an answer when a search is cancelled or times out', async () => {
    await render([quoted('delta', 1200), pending('atlas'), pending('bravo')]);

    await render([
      quoted('delta', 1200),
      { ...pending('atlas'), status: 'cancelled' },
      { ...pending('bravo'), status: 'timedOut' },
    ]);

    expect(Element.prototype.animate).not.toHaveBeenCalled();
  });

  it('highlights an answer again in the search after the one it first arrived in', async () => {
    await render([quoted('delta', 1200), pending('atlas')]);
    await render([pending('delta'), pending('atlas')]);

    await render([quoted('delta', 1250), pending('atlas')]);

    const highlighted = vi.mocked(Element.prototype.animate).mock.contexts as HTMLElement[];
    expect(highlighted.map((row) => row.dataset['supplier'])).toEqual(['delta']);
  });

  it('keeps one row per supplier in every state, so the list never changes height', async () => {
    await render([pending('atlas'), pending('bravo'), pending('delta')]);
    expect(rowElements()).toHaveLength(3);

    await render([
      quoted('atlas', 1900),
      { ...pending('bravo'), status: 'failed', reason: 'BlueWave Lines is temporarily unavailable.' },
      { ...pending('delta'), status: 'timedOut' },
    ]);

    expect(rowElements()).toHaveLength(3);
    expect(rowElements().map((row) => row.dataset['status'])).toEqual(['quoted', 'failed', 'timedOut']);
    expect(rowElements()[1].textContent).toContain('Unavailable');
    expect(rowElements()[2].textContent).toContain('No response');
  });

  async function render(rows: SupplierRow[]): Promise<void> {
    fixture.componentRef.setInput('rows', rows);
    await fixture.whenStable();
  }

  function rowElements(): HTMLElement[] {
    return Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('[data-testid="result-row"]'),
    );
  }
});

function pending(supplierId: string): SupplierRow {
  return { supplierId, supplierName: supplierId, status: 'pending', price: null, responseTimeMs: null, reason: null };
}

function quoted(supplierId: string, price: number): SupplierRow {
  return { ...pending(supplierId), status: 'quoted', price, responseTimeMs: 1000 };
}
