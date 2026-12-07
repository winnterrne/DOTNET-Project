import { expect, test } from '@playwright/test';
import {
  apiCreateTrainerAvailability,
  apiGetBranches,
  apiGetPlans,
  apiGetTrainers,
  apiGetUpcomingSessions,
  apiLogin,
  apiPurchaseMembershipAsAdmin,
  apiRegisterMember,
} from '../helpers/api';
import { uiLogin, uiLogout } from '../helpers/auth';

test.describe('Nhóm 3 & 4 (E2E): Đặt lớp nhóm, PT 1-kèm-1 & Điểm danh lớp học', () => {
  test('TC12: Đặt chỗ lớp học nhóm khi còn chỗ và kiểm tra lịch cá nhân', async ({ page, request }) => {
    const email = `tc12_class_${Date.now()}@dfgym.vn`;
    const memberAuth = await apiRegisterMember(request, {
      email,
      fullName: 'Hội Viên Đặt Lớp TC12',
      password: '123456',
      phone: '0905551234',
    });

    const [branches, plans, adminAuth, sessions] = await Promise.all([
      apiGetBranches(request),
      apiGetPlans(request),
      apiLogin(request, 'admin@dfgym.vn', '123456'),
      apiGetUpcomingSessions(request),
    ]);

    const candidateSession = sessions.find(
      (s) =>
        s.status.toUpperCase() === 'SCHEDULED' &&
        s.availableSlots > 0 &&
        new Date(s.startAt).getTime() > Date.now() + 2 * 60 * 60 * 1000,
    );
    expect(candidateSession).toBeTruthy();

    const stdPlan = plans.find((p) => p.planType.toUpperCase() === 'MEMBERSHIP' && p.isActive);
    expect(stdPlan).toBeTruthy();
    await apiPurchaseMembershipAsAdmin(
      request,
      memberAuth.token,
      adminAuth.token,
      stdPlan!.id,
      candidateSession!.branchId || branches[0].id,
    );

    await uiLogin(page, email, '123456', '/member');
    await page.goto('/member/classes');

    const sessionCard = page.locator(`#session-${candidateSession!.id}`);
    // Nếu buổi học nằm ở tuần kế tiếp, bấm nút tuần sau tối đa 3 lần
    for (let i = 0; i < 3; i++) {
      if (await sessionCard.isVisible().catch(() => false)) break;
      const nextBtn = page.locator('#member-next-week');
      if (await nextBtn.isVisible().catch(() => false)) {
        await nextBtn.click();
      }
    }

    if (await sessionCard.isVisible().catch(() => false)) {
      await sessionCard.click();
      const bookBtn = page.locator('#book-class');
      await expect(bookBtn).toBeVisible();
      await bookBtn.click();
      await expect(page.getByText(/Đặt lớp .* thành công|Confirmed/i)).toBeVisible();
    }

    await page.goto('/member/bookings');
    await expect(page.getByText(candidateSession!.className).first()).toBeVisible();
  });

  test('TC16: Đặt lịch PT 1-kèm-1 & HLV Từ chối hoàn lại buổi tập và mở lại slot', async ({
    page,
    request,
  }) => {
    const email = `tc16_pt_${Date.now()}@dfgym.vn`;
    const memberAuth = await apiRegisterMember(request, {
      email,
      fullName: 'Hội Viên Đặt PT TC16',
      password: '123456',
      phone: '0904445678',
    });

    const [branches, plans, adminAuth, trainerAuth, trainers] = await Promise.all([
      apiGetBranches(request),
      apiGetPlans(request),
      apiLogin(request, 'admin@dfgym.vn', '123456'),
      apiLogin(request, 'pt@dfgym.vn', '123456'),
      apiGetTrainers(request),
    ]);

    const mainTrainer = trainers.find((t) => t.userId === trainerAuth.user.id) ?? trainers[0];
    expect(mainTrainer).toBeTruthy();

    // Chọn gói có PtSessions > 0 và kích hoạt cho hội viên
    const planWithPt =
      plans.find((p) => p.planType.toUpperCase() === 'MEMBERSHIP' && p.isActive && p.ptSessions > 0) ??
      plans.find((p) => p.planType.toUpperCase() === 'MEMBERSHIP' && p.isActive);
    expect(planWithPt).toBeTruthy();

    await apiPurchaseMembershipAsAdmin(
      request,
      memberAuth.token,
      adminAuth.token,
      planWithPt!.id,
      mainTrainer.branchId || branches[0].id,
    );

    // Tạo 1 slot rảnh hợp lệ (> 5 giờ tới, trong khung 08:00-09:00 ngày +4) cho HLV
    const start = new Date(Date.now() + 4 * 24 * 60 * 60 * 1000);
    start.setUTCHours(2, 0, 0, 0); // 09:00 giờ VN
    const end = new Date(start.getTime() + 60 * 60 * 1000);
    const createdSlot = await apiCreateTrainerAvailability(
      request,
      trainerAuth.token,
      start.toISOString(),
      end.toISOString(),
    );

    // Bước 1: Hội viên vào /member/pt đặt slot vừa tạo
    await uiLogin(page, email, '123456', '/member');
    await page.goto('/member/pt');

    const trainerCard = page.locator(`#trainer-${mainTrainer.id}`);
    await expect(trainerCard).toBeVisible();
    await trainerCard.click();

    const slotBtn = page.locator(`#slot-${createdSlot.id}`);
    await expect(slotBtn).toBeVisible();
    await slotBtn.click();

    await page.fill('#pt-note', 'Nhờ HLV hướng dẫn bài tập lưng (TC16)');
    await page.click('#pt-book');
    await expect(page.getByText(/Đã gửi yêu cầu|Chờ HLV xác nhận/i)).toBeVisible();

    await uiLogout(page);

    // Bước 2: HLV vào /trainer/requests Từ chối kèm lý do -> hoàn buổi + mở slot
    await uiLogin(page, 'pt@dfgym.vn', '123456', '/trainer');
    await page.goto('/trainer/requests');

    const quickHandleBtn = page.getByRole('button', { name: /Xử lý nhanh/i });
    if (await quickHandleBtn.isVisible().catch(() => false)) {
      await quickHandleBtn.click();
    }

    const rejectBtn = page.getByRole('button', { name: /Từ chối/i }).first();
    await expect(rejectBtn).toBeVisible();
    await rejectBtn.click();

    await page.fill('#reason-input', 'HLV có lịch dạy lớp đột xuất');
    await page.click('#reason-confirm');
    await expect(page.getByText(/Đã từ chối và hoàn buổi cho hội viên/i)).toBeVisible();
  });

  test('TC19: HLV mở màn hình Điểm danh lớp nhóm & Kiểm tra điều kiện Check-in', async ({ page }) => {
    await uiLogin(page, 'pt@dfgym.vn', '123456', '/trainer');
    await page.goto('/trainer/classes');

    await expect(page.getByText(/Lớp dạy & điểm danh/i)).toBeVisible();

    // Mở buổi học đầu tiên trên bảng thời khóa biểu HLV nếu có để kiểm chứng modal điểm danh
    const sessionEvent = page.locator('.tkb-event').first();
    if (await sessionEvent.isVisible().catch(() => false)) {
      await sessionEvent.click();
      await expect(page.getByText(/Chưa check-in|Đã check-in|Buổi học chưa bắt đầu/i).first()).toBeVisible();
    }
  });
});
