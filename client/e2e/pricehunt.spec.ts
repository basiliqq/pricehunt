import { Locator, Page, expect, test } from '@playwright/test';

/**
 * The user journeys of the assignment, against the real API and its simulated suppliers: answers take
 * 0.5 to 5 seconds, one supplier fails some of the time and one never answers, exactly as in normal use.
 */

// Every run searches from its own made-up origin, so its rows can be found in a history that may hold older data.
const ORIGIN = `E2E Port ${Date.now()}`;
const SUPPLIER_COUNT = 7;
const SILENT_SUPPLIER = 'Granite Shipping';

// The scenarios build on one another: the history tests read what the search tests wrote.
test.describe.configure({ mode: 'serial' });

test.describe('live search', () => {
  test('prices appear one by one, always cheapest first, and the search ends at the deadline', async ({ page }) => {
    await page.goto('/search');
    await fillRoute(page, ORIGIN, 'Rotterdam');
    await page.getByRole('button', { name: 'Search prices' }).click();

    const rows = page.getByTestId('result-row');
    await expect(rows).toHaveCount(SUPPLIER_COUNT);
    await expect(page.getByTestId('search-status')).toHaveText('Searching…');

    // Tag every row's DOM node. If the list were rebuilt on re-ordering, the tags would be gone at the end.
    await rows.evaluateAll((elements) => {
      for (const element of elements) {
        (element as HTMLElement & { e2eTag?: string }).e2eTag = element.getAttribute('data-supplier') ?? '';
      }
    });

    // Watch the list while suppliers answer.
    const pricedRowCounts = new Set<number>();
    while ((await page.getByTestId('search-status').textContent()) === 'Searching…') {
      const snapshot = await readRows(page);
      expectCheapestFirst(snapshot);
      expect(snapshot).toHaveLength(SUPPLIER_COUNT);
      pricedRowCounts.add(snapshot.filter((row) => row.status === 'quoted').length);
      await page.waitForTimeout(100);
    }

    // The list filled up gradually, not in one go.
    expect(pricedRowCounts.size).toBeGreaterThan(2);

    // One supplier never answers, so a search of all seven always runs into the 6-second limit.
    await expect(page.getByTestId('search-status')).toHaveText('Timed out');
    await expect(page.getByTestId('search-progress')).toHaveText('6 of 7 suppliers responded');

    const final = await readRows(page);
    expectCheapestFirst(final);
    expect(final.find((row) => row.supplier === SILENT_SUPPLIER)?.status).toBe('timedOut');
    await expect(rows.filter({ hasText: SILENT_SUPPLIER })).toContainText('No response');

    // Every row is still the same DOM node it was at the start.
    const tagsSurvived = await rows.evaluateAll((elements) =>
      elements.every(
        (element) => (element as HTMLElement & { e2eTag?: string }).e2eTag === element.getAttribute('data-supplier'),
      ),
    );
    expect(tagsSurvived).toBe(true);
  });

  test('a search completes as soon as every selected supplier has answered', async ({ page }) => {
    await page.goto('/search');
    await fillRoute(page, ORIGIN, 'Antwerp');

    // Leave out the supplier that never answers.
    await openSelect(page, 'Suppliers');
    await page.getByRole('option', { name: SILENT_SUPPLIER }).click();
    await page.keyboard.press('Escape');

    await page.getByRole('button', { name: 'Search prices' }).click();

    await expect(page.getByTestId('result-row')).toHaveCount(SUPPLIER_COUNT - 1);
    await expect(page.getByTestId('search-status')).toHaveText('Completed');
    await expect(page.getByTestId('search-progress')).toHaveText('6 of 6 suppliers responded');
    expectCheapestFirst(await readRows(page));
  });

  test('starting a new search replaces the running one, and nothing of the old search leaks in', async ({ page }) => {
    await page.goto('/search');
    await fillRoute(page, ORIGIN, 'Hamburg');
    await page.getByRole('button', { name: 'Search prices' }).click();

    // Let the first search get somewhere.
    const rows = page.getByTestId('result-row');
    await expect(rows.and(page.locator('[data-status="quoted"]')).first()).toBeVisible();

    await fillRoute(page, ORIGIN, 'Valencia');
    await page.getByRole('button', { name: 'Search prices' }).click();

    // The screen now shows the new search from its very beginning: no supplier answers in under half a second.
    await expect(page.getByTestId('results-route')).toHaveText(`${ORIGIN} → Valencia`);
    await expect(page.getByTestId('search-progress')).toHaveText('0 of 7 suppliers responded');

    // It then runs its full course.
    await expect(page.getByTestId('search-status')).toHaveText('Timed out');
    await expect(page.getByTestId('search-progress')).toHaveText('6 of 7 suppliers responded');
    const final = await readRows(page);
    expect(final).toHaveLength(SUPPLIER_COUNT);
    expectCheapestFirst(final);

    // The decisive check: what the screen shows is exactly what the server stored for the second search.
    // A late answer of the first search slipping in would put a price here that the second search never had.
    await page.goto('/history');
    await page.getByLabel('From location').fill(ORIGIN);
    await page.getByLabel('To location').fill('Valencia');
    const stored = page.getByTestId('history-row');
    await expect(stored).toHaveCount(SUPPLIER_COUNT);

    const storedPrices = await stored.evaluateAll((elements) =>
      elements.map((element) => {
        const digits = (element.querySelector('.mat-column-price')?.textContent ?? '').replace(/[^0-9.]/g, '');
        return {
          supplier: element.querySelector('.mat-column-supplier')?.textContent?.trim() ?? '',
          price: digits === '' ? null : Number(digits),
        };
      }),
    );

    expect(byName(final.map(({ supplier, price }) => ({ supplier, price })))).toEqual(byName(storedPrices));
  });

  test('a running search can be cancelled, keeping the prices already received', async ({ page }) => {
    await page.goto('/search');
    await fillRoute(page, ORIGIN, 'Piraeus');
    await page.getByRole('button', { name: 'Search prices' }).click();

    const rows = page.getByTestId('result-row');
    await expect(rows.and(page.locator('[data-status="quoted"]')).first()).toBeVisible();

    await page.getByRole('button', { name: 'Cancel' }).click();

    await expect(page.getByTestId('search-status')).toHaveText('Cancelled');
    const final = await readRows(page);
    expect(final.some((row) => row.status === 'quoted')).toBe(true);
    expect(final.every((row) => row.status !== 'pending')).toBe(true);
    await expect(page.getByRole('button', { name: 'Cancel' })).toBeHidden();
  });
});

test.describe('price history', () => {
  test('every search is saved, with the outcome of each supplier', async ({ page }) => {
    await page.goto('/history');
    await page.getByLabel('From location').fill(ORIGIN);
    await page.getByLabel('To location').fill('Rotterdam');

    // The first search: six suppliers responded and one did not.
    const rows = page.getByTestId('history-row');
    await expect(rows).toHaveCount(SUPPLIER_COUNT);
    await expect(rows.filter({ hasText: SILENT_SUPPLIER })).toContainText('No response');
    await expect(rows.filter({ hasText: SILENT_SUPPLIER }).locator('.mat-column-price')).toHaveText('—');
    await expect(rows.first().locator('.mat-column-route')).toHaveText(`${ORIGIN} → Rotterdam`);
  });

  test('a cancelled search keeps only the responses that arrived before it was cancelled', async ({ page }) => {
    await page.goto('/history');
    await page.getByLabel('From location').fill(ORIGIN);
    await page.getByLabel('To location').fill('Hamburg');

    // This search was replaced mid-flight: at least one supplier had answered, nobody is recorded as timed out.
    const rows = page.getByTestId('history-row');
    await expectOnlyRoute(rows, `${ORIGIN} → Hamburg`);
    expect(await rows.count()).toBeLessThan(SUPPLIER_COUNT);
    await expect(rows.filter({ hasText: 'No response' })).toHaveCount(0);
  });

  test('the table is filtered, sorted by any column and paged by the server', async ({ page }) => {
    await page.goto('/history');
    await page.getByLabel('From location').fill(ORIGIN);
    const rows = page.getByTestId('history-row');
    const range = page.locator('.mat-mdc-paginator-range-label');

    // Everything this run searched for: more than one page of ten.
    await expectOnlyRoute(rows, ORIGIN);
    // Material lays a larger touch target over the page-size select; that is what a user actually clicks.
    await page.locator('mat-paginator .mat-mdc-paginator-touch-target').click();
    await page.getByRole('option', { name: '10', exact: true }).click();
    await expect(rows).toHaveCount(10);
    await expect(range).toContainText('1 – 10 of');

    // Sort by price, ascending.
    await page.getByRole('columnheader', { name: 'Price' }).click();
    await expect(page.getByRole('columnheader', { name: 'Price' })).toHaveAttribute('aria-sort', 'ascending');
    await expect.poll(async () => isSorted(await readPrices(page))).toBe(true);
    const cheapestPage = numbers(await readPrices(page));
    expect(cheapestPage).toHaveLength(10);

    // Next page: later rows, and none cheaper than anything on the first page.
    // The paginator label changes at once, while the first page stays on screen until the server has answered,
    // and its rows are sorted as well. So the rows are read only once the table shows what the server sent.
    const answer = page.waitForResponse((response) => isHistoryPage(response.url(), 2));
    await page.getByRole('button', { name: 'Next page' }).click();
    const secondPage = (await (await answer).json()) as { items: { price: number | null }[] };
    await expect(range).toContainText('11 – 20 of');
    await expect.poll(() => readPrices(page)).toEqual(secondPage.items.map((item) => item.price));

    const laterPrices = await readPrices(page);
    expect(isSorted(laterPrices)).toBe(true);
    for (const price of numbers(laterPrices)) {
      expect(price).toBeGreaterThanOrEqual(Math.max(...cheapestPage));
    }

    // Sorting by another column goes back to the first page.
    await page.getByRole('columnheader', { name: 'Response time' }).click();
    await expect(page.getByRole('columnheader', { name: 'Response time' })).toHaveAttribute('aria-sort', 'ascending');
    await expect(range).toContainText('1 – 10 of');
    await expect.poll(async () => isSorted(await readResponseTimes(page))).toBe(true);

    // Filter by one supplier.
    await openSelect(page, 'Suppliers');
    await page.getByRole('option', { name: 'Atlas Freight' }).click();
    await page.keyboard.press('Escape');
    await expect(rows.locator('.mat-column-supplier').filter({ hasNotText: 'Atlas Freight' })).toHaveCount(0);
    await expect(rows.first()).toBeVisible();

    // Filter by outcome.
    await page.getByRole('button', { name: 'Clear filters' }).click();
    await page.getByLabel('From location').fill(ORIGIN);
    await openSelect(page, 'Outcome');
    await page.getByRole('option', { name: 'No response' }).click();
    await expect(rows.first()).toBeVisible();
    await expect(rows.locator('.mat-column-supplier').filter({ hasNotText: SILENT_SUPPLIER })).toHaveCount(0);
    await expectOnlyRoute(rows, ORIGIN);
  });

  test('the date filter means the days of the person looking at the screen', async ({ page }) => {
    const today = new Date();
    const yesterday = new Date(today.getFullYear(), today.getMonth(), today.getDate() - 1);
    const startDate = page.getByRole('textbox', { name: 'Start date', exact: true });
    const endDate = page.getByRole('textbox', { name: 'End date', exact: true });
    const rows = page.getByTestId('history-row');

    await page.goto('/history');
    await page.getByLabel('From location').fill(ORIGIN);
    await expectOnlyRoute(rows, ORIGIN);

    // Everything this run searched for happened today, whatever the date is in UTC or on the server...
    const filtered = page.waitForResponse((response) => hasPeriod(response.url()));
    await startDate.fill(written(today));
    await endDate.fill(written(today));
    expect((await filtered).ok()).toBe(true);
    await expectOnlyRoute(rows, ORIGIN);

    // ...and none of it yesterday.
    await startDate.fill(written(yesterday));
    await endDate.fill(written(yesterday));
    await expect(rows).toHaveCount(0);
    await expect(page.getByText('Nothing matches these filters yet')).toBeVisible();
  });
});

/**
 * Opens a Material select the way a user does, by clicking its field. While the select is empty its label
 * rests where the value will be, so the field is the reliable thing to click.
 */
async function openSelect(page: Page, label: string): Promise<void> {
  await page.locator('mat-form-field', { has: page.getByRole('combobox', { name: label }) }).click();
}

/** Whether a URL asks the API for the given page of the history. */
function isHistoryPage(url: string, pageNumber: number): boolean {
  const { pathname, searchParams } = new URL(url);

  return pathname === '/api/history' && searchParams.get('page') === String(pageNumber);
}

/** Whether a URL asks the API for the history of a period with both a start and an end. */
function hasPeriod(url: string): boolean {
  const { pathname, searchParams } = new URL(url);

  return pathname === '/api/history' && searchParams.has('from') && searchParams.has('until');
}

/** A date as a person types it into a date field, for example "2 Dec 2026". */
function written(date: Date): string {
  const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

  return `${date.getDate()} ${months[date.getMonth()]} ${date.getFullYear()}`;
}

/** Waits until the table shows rows of the given route only, that is, until the filter has been applied. */
async function expectOnlyRoute(rows: Locator, route: string): Promise<void> {
  await expect(rows.first()).toBeVisible();
  await expect(rows.locator('.mat-column-route').filter({ hasNotText: route })).toHaveCount(0);
}

interface RowSnapshot {
  readonly supplier: string;
  readonly status: string;
  readonly price: number | null;
}

async function fillRoute(page: Page, from: string, to: string): Promise<void> {
  // Escape closes the suggestions panel of each field, which would otherwise cover the buttons below.
  await page.getByLabel('From', { exact: true }).fill(from);
  await page.keyboard.press('Escape');
  await page.getByLabel('To', { exact: true }).fill(to);
  await page.keyboard.press('Escape');
}

/**
 * Reads the live list as one consistent snapshot. The rows are found and read inside a single script run
 * in the page: `locator.evaluateAll` collects the elements first and reads them in a second step, and the
 * list can be re-ordered in between.
 */
function readRows(page: Page): Promise<RowSnapshot[]> {
  return page.evaluate(() =>
    Array.from(document.querySelectorAll('[data-testid="result-row"]')).map((element) => {
      const priceText = element.querySelector('[data-testid="result-price"]')?.textContent ?? null;
      return {
        supplier: element.querySelector('.name')?.firstChild?.textContent?.trim() ?? '',
        status: element.getAttribute('data-status') ?? '',
        price: priceText === null ? null : Number(priceText.replace(/[^0-9.]/g, '')),
      };
    }),
  );
}

/** Priced rows come first and are in ascending order of price. */
function expectCheapestFirst(rows: RowSnapshot[]): void {
  const firstUnpriced = rows.findIndex((row) => row.status !== 'quoted');
  const priced = firstUnpriced === -1 ? rows : rows.slice(0, firstUnpriced);

  expect(rows.slice(priced.length).every((row) => row.status !== 'quoted')).toBe(true);
  expect(priced.map((row) => row.price)).toEqual(sorted(priced.map((row) => row.price)));
}

/** The Price column of the history table, top to bottom; `null` where a row has no price. */
function readPrices(page: Page): Promise<(number | null)[]> {
  return page.evaluate(() =>
    Array.from(document.querySelectorAll('[data-testid="history-row"] .mat-column-price')).map((cell) => {
      const digits = (cell.textContent ?? '').replace(/[^0-9.]/g, '');
      return digits === '' ? null : Number(digits);
    }),
  );
}

/** The Response time column of the history table, top to bottom, in seconds. */
function readResponseTimes(page: Page): Promise<number[]> {
  return page.evaluate(() =>
    Array.from(document.querySelectorAll('[data-testid="history-row"] .mat-column-responseTime')).map((cell) =>
      Number.parseFloat(cell.textContent ?? ''),
    ),
  );
}

/** Ascending, with missing values last: the order the server uses for prices. */
function sorted<T extends number | null>(values: T[]): T[] {
  return [...values].sort((a, b) => (a === null ? 1 : b === null ? -1 : a - b));
}

function isSorted(values: (number | null)[]): boolean {
  return JSON.stringify(values) === JSON.stringify(sorted(values));
}

function numbers(values: (number | null)[]): number[] {
  return values.filter((value): value is number => value !== null);
}

function byName(rows: { supplier: string; price: number | null }[]): { supplier: string; price: number | null }[] {
  return [...rows].sort((a, b) => a.supplier.localeCompare(b.supplier));
}
