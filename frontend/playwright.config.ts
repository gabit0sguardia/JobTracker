import { defineConfig, devices } from '@playwright/test';

/**
 * Pruebas end-to-end contra el sistema desplegado.
 * Requiere el backend y el frontend corriendo (local o en los hosts gratuitos):
 *   E2E_BASE_URL=http://localhost:5173 E2E_USER=… E2E_PASSWORD=… npx playwright test
 * Nunca debe ejecutarse contra producción con credenciales reales destructivas.
 */
export default defineConfig({
  testDir: './tests',
  timeout: 60_000,
  retries: 1,
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:5173',
    screenshot: 'only-on-failure',
    trace: 'retain-on-failure',
  },
  projects: [
    { name: 'chromium', use: { ...devices['Desktop Chrome'] } },
    { name: 'android', use: { ...devices['Pixel 5'] } },
  ],
});
