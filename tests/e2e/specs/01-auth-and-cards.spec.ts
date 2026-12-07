import { expect, test } from '@playwright/test';
import {
  apiGetBranches,
  apiGetMyCard,
  apiGetPlans,
  apiIssueCard,
  apiLogin,
  apiPurchaseMembershipAsAdmin,
  apiRegisterMember,
} from '../helpers/api';
import { uiLogin, uiLogout } from '../helpers/auth';

test.describe('Nhóm 1 (E2E): Đăng nhập theo vai trò & Quản lý thẻ QR', () => {
  test('TC01: Đăng nhập JWT theo vai trò & Chặn Member tại cổng /admin/login', async ({ page }) => {
    // 1. Đăng nhập Hội viên tại /login -> điều hướng /member
    await uiLogin(page, 'hoivien@dfgym.vn', '123456', '/member');
    const tokenMember = await page.evaluate(() => localStorage.getItem('dfgym_token'));
    expect(tokenMember).toBeTruthy();

    await uiLogout(page);

    // 2. Đăng nhập Admin tại /login -> điều hướng /admin
    await uiLogin(page, 'admin@dfgym.vn', '123456', '/admin');
    const tokenAdmin = await page.evaluate(() => localStorage.getItem('dfgym_token'));
    expect(tokenAdmin).toBeTruthy();

    await uiLogout(page);

    // 3. Hội viên thử đăng nhập tại cổng /admin/login -> bị từ chối ở lại /admin/login
    await page.goto('/admin/login');
    await page.fill('#admin-login-email', 'hoivien@dfgym.vn');
    await page.fill('#admin-login-password', '123456');
    await page.getByRole('button', { name: /Đăng nhập/i }).click();
    await expect(page).toHaveURL(/\/admin\/login/);
    await expect(page.getByText(/cổng Hội viên/i)).toBeVisible();
  });

  test('TC05: Hội viên báo mất thẻ (LOST) & Lễ tân cấp thẻ QR mới (ACTIVE)', async ({ page, request }) => {
    const email = `tc05_card_${Date.now()}@dfgym.vn`;
    const memberReg = await apiRegisterMember(request, {
      email,
      fullName: 'Nguyễn Hoàng Nam E2E',
      password: '123456',
      phone: '0908887766',
    });

    const initialCard = await apiGetMyCard(request, memberReg.token);
    expect(initialCard.status).toBe('ACTIVE');

    // Gán thêm gói tập active cho hội viên vừa tạo (không bắt buộc nhưng giúp đầy đủ profile)
    const [branches, plans, adminAuth] = await Promise.all([
      apiGetBranches(request),
      apiGetPlans(request),
      apiLogin(request, 'admin@dfgym.vn', '123456'),
    ]);
    const stdPlan = plans.find((p) => p.planType.toUpperCase() === 'MEMBERSHIP' && p.isActive);
    if (stdPlan && branches[0]) {
      await apiPurchaseMembershipAsAdmin(request, memberReg.token, adminAuth.token, stdPlan.id, branches[0].id);
    }

    // Bước 1: Hội viên vào /member/card nhấn Báo mất thẻ
    await uiLogin(page, email, '123456', '/member');
    await page.goto('/member/card');
    await expect(page.getByText(initialCard.cardCode)).toBeVisible();
    await page.click('#report-lost-card-btn');
    await page.click('#confirm-report-lost-btn');
    await expect(page.getByText(/Đã báo mất và khóa vĩnh viễn thẻ/i)).toBeVisible();

    const lostCard = await apiGetMyCard(request, memberReg.token);
    expect(lostCard.status).toBe('LOST');

    await uiLogout(page);

    // Bước 2: Lễ tân vào /staff/member-cards tìm hội viên đó và nhấn Cấp thẻ mới
    await uiLogin(page, 'letan@dfgym.vn', '123456', '/staff');
    await page.goto('/staff/member-cards');
    const searchInput = page.getByPlaceholder(/Tìm theo tên|Tìm tên|mã thẻ/i);
    if (await searchInput.isVisible().catch(() => false)) {
      await searchInput.fill(email);
    }

    const issueBtn = page.locator(`#issue-card-${initialCard.memberId}`);
    await expect(issueBtn).toBeVisible();
    await issueBtn.click();
    await page.click('#confirm-issue-card-btn');

    await expect(page.getByText(/Đã kích hoạt thẻ mới \(ACTIVE\)/i)).toBeVisible();
    await page.click('#issue-card-done-btn');

    // Xác minh qua API thẻ mới sinh ngẫu nhiên khác thẻ cũ và đang ACTIVE
    const newestCard = await apiGetMyCard(request, memberReg.token);
    expect(newestCard.status).toBe('ACTIVE');
    expect(newestCard.cardCode).not.toBe(initialCard.cardCode);
    expect(newestCard.cardCode).toMatch(/^DF-/);

    // Đảm bảo hàm apiIssueCard không bị unused nếu cần dùng sau
    expect(typeof apiIssueCard).toBe('function');
  });
});
