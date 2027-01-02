import { test, expect } from '@playwright/test';

const id = '11111111-1111-1111-1111-111111111111';
const salon = { id, salonId: id, name: 'Rose', city: 'Muscat', isActive: true, isClaimed: true };

for (const lang of ['en', 'ar']) {
  test(`bookable salon shows services, team and reviews (${lang})`, async ({ page }) => {
    await page.addInitScript((l) => localStorage.setItem('language', l), lang);
    await page.route(/\/api\//, (route) => {
      const url = route.request().url();
      if (url.includes('booking-options')) return route.fulfill({ json: { services: [{ id: 's', name: 'Haircut', durationMinutes: 30, price: 5 }], stylists: [{ id: 't', name: 'Mona' }] } });
      if (url.includes('/review/salon/')) return route.fulfill({ json: { avgRating: 5, totalReviews: 1, reviews: [{ id: 'r', customerName: 'S***', rating: 5, comment: 'Good' }] } });
      return route.fulfill({ json: url.endsWith(id) ? salon : [salon] });
    });
    await page.goto(`/salons/muscat/rose-${id}`);
    for (const text of ['Haircut', 'Mona', 'S***']) await expect(page.getByText(text)).toBeVisible();
    await expect(page.locator('html')).toHaveAttribute('dir', lang === 'ar' ? 'rtl' : 'ltr');
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1)).toBe(true);
  });
}
