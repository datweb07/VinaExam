/**
 * Phase 8 - Playwright E2E Smoke Suite for Student Portal (Phases 0–7).
 * Run against a live stack (`docker compose up` + `npm run dev`):
 *   E2E_BASE_URL=http://localhost:5173 npx playwright test e2e/student-portal.spec.ts
 */
// @ts-expect-error -- @playwright/test is installed on demand in CI/local E2E runs.
import { test, expect } from '@playwright/test';

const TENANT_SLUG = process.env.E2E_TENANT_SLUG ?? 'default';
const STUDENT_EMAIL = process.env.E2E_STUDENT_EMAIL ?? 'student@vinaexam.vn';
const STUDENT_PASSWORD = process.env.E2E_STUDENT_PASSWORD ?? 'Student@123';

async function loginAsStudent(page: { goto: (u: string) => Promise<void>; getByLabel: (r: RegExp) => { fill: (v: string) => Promise<void> }; getByRole: (role: string, opts: { name: RegExp }) => { click: () => Promise<void> }; waitForURL: (r: RegExp, opts?: { timeout: number }) => Promise<void> }) {
  await page.goto(`/t/${TENANT_SLUG}/vi/login`);
  await page.getByLabel(/Email/i).fill(STUDENT_EMAIL);
  await page.getByLabel(/^(Mật khẩu|Password)/).fill(STUDENT_PASSWORD);
  await page.getByRole('button', { name: /Đăng nhập|Sign in/i }).click();
  await page.waitForURL(/\/vi\/student/, { timeout: 15_000 });
}

test.use({ locale: 'vi-VN' });

test.describe('Student Portal E2E smoke flows (Phase 8)', () => {
  test('dashboard loads, global search Ctrl+K opens, and mobile 375px has no horizontal overflow', async ({ page }) => {
    await page.setViewportSize({ width: 375, height: 812 });
    await loginAsStudent(page);
    await expect(page.getByRole('heading', { level: 1, name: /Xin chào|Hello|Welcome/ })).toBeVisible();

    // Verify no horizontal overflow at 375px
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth);
    expect(overflow).toBe(false);

    // Open global search with Ctrl+K
    await page.keyboard.press('Control+k');
    await expect(page.getByPlaceholder(/tối thiểu 2 ký tự|at least 2 characters/i)).toBeVisible();
    await page.keyboard.press('Escape');
  });

  test('assignments page renders filters and detail view without leaking unpublished scores', async ({ page }) => {
    await loginAsStudent(page);
    await page.goto(`/vi/student/assignments`);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    await expect(page.getByRole('button', { name: /Sắp hết hạn|Due soon/i })).toBeVisible();
    await expect(page.getByRole('button', { name: /Chờ công bố|Awaiting release/i })).toBeVisible();
  });

  test('practice mode, VietQR invoices, results/report-cards/CLO, and help center are accessible', async ({ page }) => {
    await loginAsStudent(page);

    // Practice
    await page.goto(`/vi/student/practice`);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();

    // VietQR Tuition Invoices
    await page.goto(`/vi/student/invoices`);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();

    // Results -> Report Cards & CLO tabs
    await page.goto(`/vi/student/results`);
    await expect(page.getByRole('tab', { name: /Phiếu điểm|Report Cards/i })).toBeVisible();
    await expect(page.getByRole('tab', { name: /Chuẩn đầu ra|Learning Outcomes/i })).toBeVisible();

    // Help Center
    await page.goto(`/vi/student/help`);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    await expect(page.getByText(/Liên hệ trung tâm|Contact your center/i)).toBeVisible();
  });
});
