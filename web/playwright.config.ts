// Playwright E2E configuration (run locally or in CI with `npx playwright test` after installing browsers).
export default {
  testDir: './e2e',
  timeout: 30_000,
  retries: process.env.CI ? 1 : 0,
  use: {
    baseURL: process.env.E2E_BASE_URL || 'http://localhost:5173',
    // Set E2E_CHANNEL=chrome to use an installed browser instead of the downloaded one.
    channel: process.env.E2E_CHANNEL || undefined,
    trace: 'on-first-retry',
    screenshot: 'only-on-failure',
  },
};
