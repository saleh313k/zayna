// Browser checks of the WhatsApp screens with a MOCKED API (layout, languages, wiring). Not an end-to-end test:
// see e2e/ for the suite that needs a real API.
import { defineConfig, devices } from '@playwright/test';

export default defineConfig({
  testDir: './e2e-mocked',
  workers: 1,
  timeout: 60_000,
  reporter: [['list']],
  use: {
    baseURL: 'http://localhost:4173',
    launchOptions: process.env.E2E_CHROMIUM ? { executablePath: process.env.E2E_CHROMIUM, args: ['--no-sandbox'] } : {},
  },
  webServer: {
    command: 'npx vite build --outDir dist-mocked && npx vite preview --outDir dist-mocked --port 4173 --strictPort',
    url: 'http://localhost:4173',
    env: { VITE_API_URL: '/api' },
    timeout: 180_000,
  },
  projects: [
    { name: 'desktop', use: { ...devices['Desktop Chrome'] } },
    { name: 'mobile', use: { ...devices['Pixel 5'], viewport: { width: 390, height: 800 } } },
  ],
});
