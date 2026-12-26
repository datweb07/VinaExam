/**
 * V3 flows against a local stack with the Development seed (API on :5080 or behind the /api proxy):
 *   E2E_BASE_URL=http://localhost:5173 E2E_CHANNEL=chrome npx playwright test e2e/v3-flows.spec.ts
 * Every test signs in through the API and cleans up what it creates where the product allows it.
 */
import { expect, test, type APIRequestContext, type Page } from '@playwright/test';

const ACCOUNTS = {
  Admin: ['admin@vinaexam.vn', 'Admin@123'],
  Teacher: ['teacher@vinaexam.vn', 'Teacher@123'],
  Student: ['student@vinaexam.vn', 'Student@123'],
  Parent: ['parent@vinaexam.vn', 'Parent@123'],
  SuperAdmin: ['superadmin@vinaexam.vn', 'SuperAdmin@123'],
} as const;
type Role = keyof typeof ACCOUNTS;

test.describe.configure({ mode: 'serial' });
test.use({ locale: 'vi-VN', reducedMotion: 'reduce' } as never);

const sessions = new Map<Role, { accessToken: string }>();

async function signIn(page: Page, request: APIRequestContext, role: Role) {
  if (!sessions.has(role)) {
    const [email, password] = ACCOUNTS[role];
    const response = await request.post('/api/v1/auth/login', { data: { email, password }, headers: { 'X-Tenant-Slug': 'default' } });
    expect(response.status(), await response.text()).toBe(200);
    sessions.set(role, await response.json());
  }
  const auth = sessions.get(role)!;
  await page.addInitScript((a) => localStorage.setItem('vinaexam_auth', JSON.stringify(a)), auth);
  const headers = { Authorization: `Bearer ${auth.accessToken}`, 'X-Tenant-Slug': 'default' };
  return {
    get: async (path: string) => (await request.get(`/api/v1${path}`, { headers })).json(),
    status: async (method: string, path: string, data?: unknown) => (await request.fetch(`/api/v1${path}`, { method, headers, data: data as never })).status(),
  };
}

test('teacher adds a block to the course and the student sees it once it is published', async ({ page, request, browser, baseURL }) => {
  const api = await signIn(page, request, 'Teacher');
  const [group] = await api.get('/classes');
  const title = `E2E ${Date.now()}`;
  await page.goto(`/vi/classes/${group.id}?tab=content`);
  await page.getByRole('switch').first().click();
  await page.getByRole('button', { name: 'Thêm hoạt động hoặc tài liệu' }).first().click();
  await page.getByRole('dialog').waitFor();
  await page.getByRole('dialog').getByRole('button', { name: /^Trang nội dung/ }).first().click();
  await page.getByRole('dialog').getByRole('textbox').first().fill(title);
  await page.getByRole('dialog').getByRole('button', { name: 'Thêm', exact: true }).click();
  await expect(page.getByText(title).first()).toBeVisible();

  const context = await browser.newContext({ baseURL });
  const studentPage = await context.newPage();
  await signIn(studentPage, context.request, 'Student');
  await studentPage.goto(`/vi/classes/${group.id}?tab=content`);
  await expect(studentPage.getByText(title).first()).toBeVisible();
  await context.close();

  // Every change raises the content version, so read it again before each removal.
  for (;;) {
    const content = await api.get(`/classes/${group.id}/content`);
    const items: Array<{ id: string; title: string }> = content.sections.flatMap((x: { items: unknown[] }) => x.items);
    const leftover = items.find((i) => i.title.startsWith('E2E '));
    if (!leftover) break;
    expect(await api.status('POST', `/classes/${group.id}/content/bulk`, { version: content.version, action: 'Remove', itemIds: [leftover.id] })).toBe(200);
  }
});

test('teacher uploads a file, finds it in the library and deletes it', async ({ page, request }) => {
  const api = await signIn(page, request, 'Teacher');
  const [group] = await api.get('/classes');
  const name = `e2e-${Date.now()}.txt`;
  await page.goto(`/vi/classes/${group.id}?tab=content`);
  await page.getByRole('switch').first().click();
  await page.getByRole('button', { name: 'Thêm hoạt động hoặc tài liệu' }).first().click();
  await page.getByRole('dialog').getByRole('button', { name: /^Tải tệp lên/ }).first().click();
  await page.locator('input[type=file]').setInputFiles({ name, mimeType: 'text/plain', buffer: Buffer.from('VinaExam') });
  await page.getByRole('button', { name: `Bỏ ${name}` }).or(page.getByRole('button', { name: new RegExp(`${name}$`) })).first().click();
  await page.getByRole('button', { name: 'Chọn từ kho của tôi' }).click();
  await page.getByLabel('Tìm theo tên file').fill(name);
  await page.getByRole('button', { name: `Xóa ${name}` }).click();
  await expect(page.getByText('Chưa có file nào')).toBeVisible();
});

test('teacher types a grade and an exemption in the table', async ({ page, request }) => {
  await signIn(page, request, 'Teacher');
  await page.goto('/vi/teacher/gradebook');
  await page.getByRole('tab', { name: 'Nhập trên bảng' }).click();
  await page.getByLabel('Tên cột điểm mới').fill('E2E nói');
  await page.getByRole('button', { name: 'Thêm cột' }).click();
  const cell = page.getByLabel(/^E2E nói của/).first();
  await cell.fill('11');
  await expect(page.getByText('1 ô chưa hợp lệ')).toBeVisible();
  await cell.fill('8,5');
  await page.getByRole('button', { name: 'Lưu 1 ô' }).click();
  await expect(page.getByText('Đã lưu điểm').first()).toBeVisible();
  await page.reload();
  await page.getByRole('tab', { name: 'Nhập trên bảng' }).click();
  await expect(cell).toHaveValue('8.5');
  await cell.fill('');
  await page.getByRole('button', { name: 'Lưu 1 ô' }).click();
  await expect(cell).toHaveCount(0);
});

test('administrator adds and removes a payroll allowance', async ({ page, request }) => {
  await signIn(page, request, 'Admin');
  await page.goto('/vi/admin/payroll');
  await page.getByRole('button', { name: 'Phụ cấp hoặc khấu trừ' }).first().click();
  await page.getByLabel(/Số tiền/).fill('150000');
  await page.getByLabel(/Nội dung/).fill('E2E xăng xe');
  await page.getByRole('dialog').getByRole('button', { name: 'Lưu' }).click();
  await expect(page.getByText('E2E xăng xe')).toBeVisible();
  await page.getByRole('button', { name: 'Xóa khoản E2E xăng xe' }).click();
  await expect(page.getByText('E2E xăng xe')).toHaveCount(0);
});

test('administrator is told when nobody can be moved into a class', async ({ page, request }) => {
  await signIn(page, request, 'Admin');
  await page.goto('/vi/admin/classes');
  await page.getByRole('button', { name: /Học viên & Sổ/ }).first().click();
  await page.getByRole('button', { name: 'Gộp hoặc tách lớp' }).click();
  await page.getByLabel(/^Tất cả/).click();
  await expect(page.getByRole('button', { name: /^Chuyển 1 học viên/ })).toBeDisabled();
});

test('platform operator switches a feature off and back to plan', async ({ page, request }) => {
  await signIn(page, request, 'SuperAdmin');
  await page.goto('/vi/platform/plans');
  const row = page.getByRole('listitem').filter({ hasText: 'certificates.pdf' }).filter({ hasText: 'Thay đổi' });
  for (const text of ['Đang tắt cho tất cả', 'Theo gói']) {
    await row.getByRole('button', { name: 'Thay đổi' }).click();
    await page.getByRole('dialog').getByRole('switch').click();
    await page.getByRole('dialog').getByLabel('Lý do').fill('E2E');
    await page.getByRole('dialog').getByRole('button', { name: 'Lưu' }).click();
    await expect(row.getByText(text)).toBeVisible();
  }
});

test('student sees open work, parent sees what the family owes', async ({ page, request, browser, baseURL }) => {
  await signIn(page, request, 'Student');
  await page.goto('/vi/student/todo');
  await expect(page.getByRole('heading', { name: 'Việc cần làm', level: 1 })).toBeVisible();
  const context = await browser.newContext({ baseURL });
  const parent = await context.newPage();
  await signIn(parent, context.request, 'Parent');
  await parent.goto('/vi/parent/invoices');
  await expect(parent.getByText('Gia đình còn phải đóng')).toBeVisible();
  await context.close();
});

test('roles cannot reach each other: payroll, gradebook and rollouts', async ({ page, request }) => {
  const student = await signIn(page, request, 'Student');
  const [group] = await student.get('/classes');
  expect(await student.status('GET', '/payroll/summary?year=2026&month=12')).toBe(403);
  expect(await student.status('PUT', `/classes/${group.id}/gradebook/lock`, { isLocked: true })).toBe(403);
  expect(await student.status('GET', '/platform/plans/feature-rollouts')).toBe(403);
  await page.goto('/vi/admin/payroll');
  await expect(page).not.toHaveURL(/admin\/payroll/);
});
