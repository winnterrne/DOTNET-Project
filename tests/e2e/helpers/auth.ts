import { expect, type Page } from '@playwright/test';

export async function uiLogin(
  page: Page,
  email: string,
  password: string,
  expectedPathPrefix: string,
): Promise<void> {
  await page.goto('/login');
  await page.fill('#login-email', email);
  await page.fill('#login-password', password);
  await page.click('#login-submit');
  await page.waitForURL((url) => url.pathname.startsWith(expectedPathPrefix), { timeout: 15_000 });
  await expect(page).toHaveURL(new RegExp(`^.*${expectedPathPrefix}`));
}

export async function uiLogout(page: Page): Promise<void> {
  const logoutBtn = page.getByRole('button', { name: /Đăng xuất/i });
  if (await logoutBtn.isVisible().catch(() => false)) {
    await logoutBtn.click();
    await page.waitForURL((url) => url.pathname.includes('/login'), { timeout: 10_000 });
    return;
  }
  await page.evaluate(() => {
    localStorage.clear();
    sessionStorage.clear();
  });
  await page.goto('/login');
}
