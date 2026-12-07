import { expect, test } from '@playwright/test';
import {
  apiGetBranches,
  apiGetMyMemberships,
  apiGetPlans,
  apiLogin,
  apiPurchaseMembershipAsAdmin,
  apiRegisterMember,
} from '../helpers/api';
import { uiLogin, uiLogout } from '../helpers/auth';

function tomorrowIsoDate(): string {
  const d = new Date(Date.now() + 24 * 60 * 60 * 1000);
  return d.toISOString().slice(0, 10);
}

test.describe('Nhóm 2 (E2E): Mua gói tập, Thanh toán & Bảo lưu Freeze', () => {
  test('TC06: Chọn gói hội viên + chi nhánh, mở cổng thanh toán & kích hoạt thành công', async ({
    page,
    request,
  }) => {
    const email = `tc06_buy_${Date.now()}@dfgym.vn`;
    const memberAuth = await apiRegisterMember(request, {
      email,
      fullName: 'Hội Viên Mua Gói TC06',
      password: '123456',
      phone: '0907771122',
    });

    const [branches, plans] = await Promise.all([apiGetBranches(request), apiGetPlans(request)]);
    const targetPlan = plans.find((p) => p.planType.toUpperCase() === 'MEMBERSHIP' && p.isActive);
    expect(targetPlan).toBeTruthy();
    expect(branches.length).toBeGreaterThan(0);

    await uiLogin(page, email, '123456', '/member');
    await page.goto('/member/memberships');

    // Chuyển sang tab Bảng giá gói tập
    await page.getByRole('button', { name: /Gói hội viên|Bảng giá/i }).first().click();

    // Bấm chọn mua gói đầu tiên khả dụng -> chọn chi nhánh -> mở PaymentModal
    const buyBtn = page.getByRole('button', { name: /Đăng ký ngay|Chọn gói/i }).first();
    await expect(buyBtn).toBeVisible();
    await buyBtn.click();

    // Nếu mở modal chọn chi nhánh, chọn chi nhánh đầu tiên
    const branchBtn = page.locator('.demo-acc').first();
    if (await branchBtn.isVisible({ timeout: 3_000 }).catch(() => false)) {
      await branchBtn.click();
    }

    // PaymentModal hiển thị -> bấm #pay-success để khởi tạo giao dịch
    await expect(page.locator('#pay-success')).toBeVisible();
    // Chặn mở tab sandbox bên ngoài để kiểm chứng API purchase + payment url đã tạo
    await page.route('**/api/payments/process', async (route) => {
      await route.continue();
    });

    const [processRes] = await Promise.all([
      page.waitForResponse((res) => res.url().includes('/api/payments/process') && res.request().method() === 'POST'),
      page.click('#pay-success'),
    ]);
    expect(processRes.ok()).toBeTruthy();

    // Kiểm tra Membership ở trạng thái Pending đã được tạo trên DB
    const listAfterPurchase = await apiGetMyMemberships(request, memberAuth.token);
    const pendingMs = listAfterPurchase.find((m) => m.status.toLowerCase() === 'pending');
    expect(pendingMs).toBeTruthy();

    // Xác nhận hoàn tất thanh toán (giả lập callback/counter settlement) để kích hoạt Active & cấp PtSessions
    const adminAuth = await apiLogin(request, 'admin@dfgym.vn', '123456');
    const settleRes = await request.post(`${process.env.E2E_API_URL ?? 'http://localhost:5111'}/api/payments/process`, {
      headers: { Authorization: `Bearer ${adminAuth.token}` },
      data: {
        membershipId: pendingMs!.id,
        method: 'VNPay',
        idempotencyKey: `E2E-SETTLE-${Date.now()}`,
        mockSuccess: true,
        useSandbox: false,
      },
    });
    expect(settleRes.ok()).toBeTruthy();

    await page.goto('/member/memberships');
    await expect(page.getByText(/Đang hiệu lực/i).first()).toBeVisible();
  });

  test('TC09: Hội viên gửi Freeze (FromDate = ngày mai) & Lễ tân duyệt cộng bù hạn gói', async ({
    page,
    request,
  }) => {
    const email = `tc09_freeze_${Date.now()}@dfgym.vn`;
    const memberAuth = await apiRegisterMember(request, {
      email,
      fullName: 'Hội Viên Bảo Lưu TC09',
      password: '123456',
      phone: '0906663344',
    });

    const [branches, plans, adminAuth] = await Promise.all([
      apiGetBranches(request),
      apiGetPlans(request),
      apiLogin(request, 'admin@dfgym.vn', '123456'),
    ]);
    const freezePlan = plans.find(
      (p) => p.planType.toUpperCase() === 'MEMBERSHIP' && p.isActive,
    );
    expect(freezePlan).toBeTruthy();
    const ms = await apiPurchaseMembershipAsAdmin(
      request,
      memberAuth.token,
      adminAuth.token,
      freezePlan!.id,
      branches[0].id,
    );
    const oldEndDate = ms.endDate.slice(0, 10);

    // 1. Hội viên mở /member/memberships gửi Freeze với FromDate = ngày mai (today + 1)
    await uiLogin(page, email, '123456', '/member');
    await page.goto('/member/memberships');

    const freezeBtn = page.locator(`#freeze-${ms.id}`);
    await expect(freezeBtn).toBeVisible();
    await freezeBtn.click();

    await page.fill('#freeze-start', tomorrowIsoDate());
    await page.fill('#freeze-days', '3');
    await page.fill('#freeze-reason', 'Đi công tác Hà Nội 3 ngày (E2E)');
    await page.click('#freeze-submit');
    await expect(page.getByText(/Đã gửi yêu cầu freeze/i)).toBeVisible();

    await uiLogout(page);

    // 2. Lễ tân vào /staff/freeze duyệt yêu cầu vừa gửi
    await uiLogin(page, 'letan@dfgym.vn', '123456', '/staff');
    await page.goto('/staff/freeze');

    // Lấy ID đơn pending mới nhất của hội viên để click #approve-{id}
    const approveBtn = page
      .locator('.card', { hasText: 'Hội Viên Bảo Lưu TC09' })
      .getByRole('button', { name: /Duyệt/i })
      .first();
    await expect(approveBtn).toBeVisible();
    await approveBtn.click();
    await expect(page.getByText(/Đã duyệt – hạn gói được cộng thêm/i)).toBeVisible();

    // 3. Kiểm tra hạn gói mới đã được cộng thêm 3 ngày
    const updatedMemberships = await apiGetMyMemberships(request, memberAuth.token);
    const updated = updatedMemberships.find((m) => m.id === ms.id);
    expect(updated).toBeTruthy();
    expect(updated!.endDate.slice(0, 10) > oldEndDate).toBeTruthy();
  });
});
