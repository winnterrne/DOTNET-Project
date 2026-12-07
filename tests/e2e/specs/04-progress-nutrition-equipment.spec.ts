import { expect, test } from '@playwright/test';
import { apiGetEquipments, apiLogin, apiRegisterMember } from '../helpers/api';
import { uiLogin, uiLogout } from '../helpers/auth';

test.describe('Nhóm 5 (E2E): InBody, AI Dinh dưỡng, Recomposition & Thiết bị', () => {
  test('TC21 & TC23: Ghi nhận mốc InBody (BMI=23.5), chặn số âm & AI Recomposition', async ({
    page,
    request,
  }) => {
    const email = `tc21_inbody_${Date.now()}@dfgym.vn`;
    await apiRegisterMember(request, {
      email,
      fullName: 'Hội Viên InBody TC21',
      password: '123456',
      phone: '0903331122',
    });

    await uiLogin(page, email, '123456', '/member');
    await page.goto('/member/progress');

    // Bước 1: Thử nhập cân nặng âm (-5) -> bị chặn báo lỗi
    await page.click('#add-metric');
    await page.fill('#metric-weight', '-5');
    await page.fill('#metric-height', '175');
    await page.click('#metric-save');
    await expect(page.getByText(/cân nặng hợp lệ/i)).toBeVisible();

    // Bước 2: Nhập mốc đo đầu tiên hợp lệ (72 kg / 175 cm -> BMI = 23.5)
    await page.fill('#metric-weight', '72');
    await page.fill('#metric-height', '175');
    const numberInputs = page.locator('.modal input[type="number"]');
    await numberInputs.nth(2).fill('22'); // % mỡ
    await numberInputs.nth(3).fill('33'); // cơ nạc
    await page.click('#metric-save');

    await expect(page.getByText('23.5').first()).toBeVisible();
    await expect(page.getByText(/Khởi điểm/i)).toBeVisible();

    // TC23 Bước 1: Khi mới có 1 mốc đo -> báo cần thêm mốc tiếp theo
    await expect(page.getByText(/1 mốc đo|thêm mốc/i).first()).toBeVisible();

    // TC23 Bước 2: Thêm mốc đo thứ 2 (mỡ giảm 19.5%, cơ tăng 34.2 kg) -> phân tích giảm mỡ tăng cơ
    await page.click('#add-metric');
    await page.fill('#metric-weight', '71');
    const modalInputs2 = page.locator('.modal input[type="number"]');
    await modalInputs2.nth(2).fill('19.5');
    await modalInputs2.nth(3).fill('34.2');
    await page.click('#metric-save');

    await expect(page.getByText(/Body Recomposition AI \(2 mốc đo\)/i)).toBeVisible();
    await expect(page.getByText(/Mỡ -2\.5%|Cơ \+1\.2 kg/i).first()).toBeVisible();
  });

  test('TC22: AI gợi ý chế độ dinh dưỡng & Chặn tài khoản chưa có InBody', async ({ page, request }) => {
    // 1. Tài khoản chưa có mốc InBody -> nút tạo thực đơn bị disable và hiển thị nhắc nhập InBody
    const freshEmail = `tc22_noinbody_${Date.now()}@dfgym.vn`;
    await apiRegisterMember(request, {
      email: freshEmail,
      fullName: 'Chưa Đo InBody TC22',
      password: '123456',
    });

    await uiLogin(page, freshEmail, '123456', '/member');
    await page.goto('/member/nutrition-ai');
    await expect(page.getByText(/Bạn cần có ít nhất 1 mốc đo chỉ số cơ thể/i)).toBeVisible();
    await expect(page.getByRole('button', { name: /Tạo thực đơn 5 bữa/i })).toBeDisabled();

    // 2. Tạo mốc InBody qua API rồi tải lại trang để sinh thực đơn 5 bữa
    const loginRes = await apiLogin(request, freshEmail, '123456');
    const apiUrl = process.env.E2E_API_URL ?? 'http://localhost:5111';
    const bmRes = await request.post(`${apiUrl}/api/body-measurements`, {
      headers: { Authorization: `Bearer ${loginRes.token}` },
      data: { weight: 72, height: 175, bodyFat: 22, muscleMass: 33 },
    });
    expect(bmRes.ok()).toBeTruthy();

    await page.reload();
    await page.getByPlaceholder(/Dị ứng hải sản/i).fill('Hải sản');
    const generateBtn = page.getByRole('button', { name: /Tạo thực đơn 5 bữa/i });
    await expect(generateBtn).toBeEnabled();
    await generateBtn.click();

    await expect(page.getByText(/Thực đơn 5 bữa trong ngày/i)).toBeVisible({ timeout: 20_000 });
    await expect(page.getByText(/Lời khuyên dinh dưỡng:/i)).toBeVisible();
  });

  test('TC24: Phản ánh sự cố thiết bị & Lễ tân cập nhật Đang sửa -> Đã khắc phục', async ({
    page,
    request,
  }) => {
    const adminAuth = await apiLogin(request, 'admin@dfgym.vn', '123456');
    const staffAuth = await apiLogin(request, 'letan@dfgym.vn', '123456');
    const equipments = await apiGetEquipments(request, staffAuth.token);
    const activeEq = equipments.find((e) => e.status === 'active');
    expect(activeEq).toBeTruthy();
    expect(adminAuth.token).toBeTruthy();

    const issueText = `Băng tải bị kẹt E2E ${Date.now()}`;

    // Bước 1: Hội viên gửi báo hỏng thiết bị
    await uiLogin(page, 'hoivien@dfgym.vn', '123456', '/member');
    await page.goto('/member/equipment');
    await page.getByRole('button', { name: /Gửi phản ánh mới/i }).click();
    await page.selectOption('#eq-select', activeEq!.id);
    await page.fill('#eq-desc', issueText);
    await page.click('#eq-submit');
    await expect(page.getByText(/Đã gửi phản ánh thành công/i)).toBeVisible();

    await uiLogout(page);

    // Bước 2 & 3: Lễ tân chuyển Đang xử lý -> Đã khắc phục và kiểm tra EquipmentIssueLogs
    await uiLogin(page, 'letan@dfgym.vn', '123456', '/staff');
    await page.goto('/staff/equipment');

    const row = page.locator('tr', { hasText: issueText });
    await expect(row).toBeVisible();
    await row.getByRole('button', { name: /Cập nhật/i }).click();

    // Mặc định UpdateReportModal chọn in_progress khi đang pending -> Lưu
    await page.click('#report-save');
    await expect(row).toContainText(/Đang xử lý/i);

    // Mở lại để chuyển sang Đã khắc phục (resolved)
    await row.getByRole('button', { name: /Cập nhật/i }).click();
    await page.getByRole('button', { name: /Đã khắc phục|Đã xử lý/i }).click();
    await page.fill('textarea[placeholder*="dây curoa"]', 'Đã thay dây curoa và kiểm tra an toàn');
    await page.click('#report-save');

    await expect(row).toContainText(/Đã khắc phục|Hoàn tất/i);
    await row.getByRole('button', { name: /Nhật ký/i }).click();
    await expect(page.getByText(/Đã thay dây curoa và kiểm tra an toàn/i)).toBeVisible();
  });
});
