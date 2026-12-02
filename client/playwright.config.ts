import { defineConfig, devices } from '@playwright/test';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const API_URL = 'http://localhost:5080';
const APP_URL = 'http://localhost:4200';

// A throw-away database for the API this run starts, so the tests neither depend on development data nor add to it.
// That holds only when this run starts the API itself. Outside CI an API already listening on port 5080 is reused
// (`reuseExistingServer` below), and the tests then write to whatever database that API was started with:
// stop it first for a clean run.
const databaseFile = join(tmpdir(), `pricehunt-e2e-${Date.now()}.db`);

/**
 * End-to-end tests against the real stack: the real API with its simulated suppliers and real timings,
 * and the Angular app talking to it through the dev proxy. `npm run e2e` starts both when they are not running.
 */
export default defineConfig({
  testDir: './e2e',
  // One search at a time: the scenarios are about what a single user sees, and they share the history.
  workers: 1,
  fullyParallel: false,
  forbidOnly: !!process.env['CI'],
  retries: process.env['CI'] ? 1 : 0,
  timeout: 90_000,
  expect: { timeout: 15_000 },
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: APP_URL,
    trace: 'retain-on-failure',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
  webServer: [
    {
      command: 'dotnet run --project ../server/src/PriceHunt.Api',
      url: `${API_URL}/health`,
      reuseExistingServer: !process.env['CI'],
      timeout: 180_000,
      env: { ConnectionStrings__PriceHunt: `Data Source=${databaseFile}` },
    },
    {
      command: 'npm start',
      url: APP_URL,
      reuseExistingServer: !process.env['CI'],
      timeout: 180_000,
    },
  ],
});
