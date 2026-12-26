/**
 * Playwright E2E smoke test suite for VinaExam.
 * Run against a live stack (`docker compose up` + `npm run dev`):
 *   E2E_BASE_URL=http://localhost:5173 npx playwright test
 */
// @ts-expect-error -- @playwright/test is installed on demand in CI/local E2E runs to keep core web deps lean.
import { test, expect } from '@playwright/test';

test.describe('VinaExam core smoke flows', () => {
  test('landing page loads and renders navigation', async ({ page }) => {
    await page.goto('/vi');
    await expect(page).toHaveTitle(/VinaExam/i);
    await expect(page.getByRole('banner').getByRole('link', { name: 'Đăng nhập', exact: true })).toBeVisible();
  });

  test('public certificate verification page handles unknown code gracefully', async ({ page }) => {
    await page.goto('/vi/verify/INVALID-CODE-000');
    await expect(page.locator('body')).toContainText(/không tìm thấy|not found|không hợp lệ/i);
  });

  test('student login redirects to student workspace', async ({ page }) => {
    await page.goto('/t/default/vi/login');
    await page.getByLabel(/Email/i).fill('student@vinaexam.vn');
    await page.getByLabel(/^(Mật khẩu|Password)/).fill('Student@123');
    await page.getByRole('button', { name: /Đăng nhập|Sign in/i }).click();
    await expect(page).toHaveURL(/\/vi\/student/, { timeout: 15_000 });
  });
});
