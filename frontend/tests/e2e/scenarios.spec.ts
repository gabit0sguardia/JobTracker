import { expect, test } from '@playwright/test';

const user = process.env.E2E_USER ?? 'admin@local.test';
const password = process.env.E2E_PASSWORD ?? '';

test.describe('Escenarios E2E (requieren backend desplegado y credenciales)', () => {
  test.skip(!password, 'Definí E2E_USER y E2E_PASSWORD para ejecutar los escenarios E2E.');

  test('Escenario 1: iniciar sesión, ver dashboard y navegar a ofertas', async ({ page }) => {
    await page.goto('/login');
    await page.getByLabel(/correo electrónico/i).fill(user);
    await page.getByLabel(/contraseña/i).fill(password);
    await page.getByRole('button', { name: /iniciar sesión/i }).click();
    await expect(page.getByRole('heading', { name: /dashboard/i })).toBeVisible();
    await page.getByRole('link', { name: /ofertas laborales/i }).first().click();
    await expect(page.getByRole('heading', { name: /ofertas laborales/i })).toBeVisible();
  });

  test('Escenario 6: los datos persisten tras cerrar sesión y volver a entrar', async ({ page }) => {
    await page.goto('/login');
    await page.getByLabel(/correo electrónico/i).fill(user);
    await page.getByLabel(/contraseña/i).fill(password);
    await page.getByRole('button', { name: /iniciar sesión/i }).click();
    await expect(page.getByRole('heading', { name: /dashboard/i })).toBeVisible();
    // Cerrar sesión y volver a entrar
    await page.getByRole('button', { name: /cerrar sesión/i }).click();
    await expect(page).toHaveURL(/\/login/);
    await page.getByLabel(/correo electrónico/i).fill(user);
    await page.getByLabel(/contraseña/i).fill(password);
    await page.getByRole('button', { name: /iniciar sesión/i }).click();
    await expect(page.getByRole('heading', { name: /dashboard/i })).toBeVisible();
  });

  test('Escenario Kanban: el tablero carga las columnas', async ({ page }) => {
    await page.goto('/login');
    await page.getByLabel(/correo electrónico/i).fill(user);
    await page.getByLabel(/contraseña/i).fill(password);
    await page.getByRole('button', { name: /iniciar sesión/i }).click();
    await page.goto('/kanban');
    await expect(page.getByText('Pendiente de revisión')).toBeVisible();
  });
});
