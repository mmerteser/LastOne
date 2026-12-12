import { defineConfig, devices } from '@playwright/test';

const port = 4310;
// The sub-path the static build was made for: /lab/lastone/ by default, /LastOne/ for GitHub Pages.
const basePath = process.env['BASE_PATH'] ?? '/lab/lastone/';

export default defineConfig({
  testDir: 'e2e',
  fullyParallel: true,
  forbidOnly: !!process.env['CI'],
  retries: process.env['CI'] ? 1 : 0,
  reporter: process.env['CI'] ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL: `http://127.0.0.1:${port}${basePath}`,
    trace: 'off',
  },
  projects: [
    { name: 'desktop', use: { ...devices['Desktop Chrome'] } },
    { name: 'phone', use: { ...devices['Pixel 7'] } },
  ],
  webServer: {
    command: 'node e2e/serve.mjs',
    port,
    reuseExistingServer: !process.env['CI'],
    env: { PORT: String(port), BASE_PATH: basePath },
  },
});
