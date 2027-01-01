// Directory fields (backend/SALON_CLAIMS_API.md) with intercepted responses: screens only.
import { test, expect } from '@playwright/test';

const ID = '11111111-1111-1111-1111-111111111111';
const entry = { id: ID, name: 'Rose', nameAr: 'وردة', city: 'Muscat', cityAr: 'مسقط', address: 'Way 1', phone: '+96824000000' };

const open = async (page, lang, extra) => {
  await page.addInitScript((l) => localStorage.setItem('language', l), lang);
  await page.route(/\/api\//, (route) => {
    const path = new URL(route.request().url()).pathname.split('/api')[1].toLowerCase();
    let body = { success: true, salons: [] };
    if (path === '/publicsalons') body = [{ ...entry, ...extra }];
    if (path === `/publicsalons/${ID}`) body = { ...entry, ...extra };
    if (path.endsWith('/claim-status')) body = { success: true, claimed: false, pending: false, claimable: true };
    return route.fulfill({ status: 200, headers: { 'access-control-allow-origin': '*', 'access-control-allow-headers': '*' }, contentType: 'application/json', body: JSON.stringify(body) });
  });
};

for (const [lang, name, claim] of [['en', 'Rose', 'Claim this salon'], ['ar', 'وردة', 'طالِب بملكية هذا الصالون']]) {
  test(`unclaimed listing offers a claim; claimed and bookable does not (${lang}, mocked API)`, async ({ page }) => {
    await open(page, lang, { isClaimed: false, isActive: false, salonId: null });
    await page.goto('/salons');
    await expect(page.getByRole('heading', { name })).toBeVisible();
    await expect(page.getByRole('link', { name: claim })).toBeVisible();

    await page.unrouteAll();
    await open(page, lang, { isClaimed: true, isActive: true, salonId: 's1' });
    for (const path of ['/salons', `/salons/muscat/rose-${ID}`]) {
      await page.goto(path);
      await expect(page.getByRole('heading', { name }).first()).toBeVisible();
      await expect(page.getByRole('link', { name: claim })).toHaveCount(0);
      await expect(page.locator('a[href="/book?salonId=s1"]').first()).toBeVisible();
    }
  });
}
