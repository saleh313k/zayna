import { test, expect } from '@playwright/test';

const id = '11111111-1111-1111-1111-111111111111';
const listing = { id, name: 'Rose', city: 'Muscat', isActive: false, isClaimed: false, salonId: null, phone: null, whatsAppNumber: null, categories: [] };

const open = async (page, lang, path, json) => {
  await page.addInitScript((l) => {
    localStorage.setItem('language', l);
    if (location.pathname.startsWith('/salon/')) {
      localStorage.setItem('token', 'e2e');
      localStorage.setItem('user', JSON.stringify({ userId: 'e2e', role: 1 }));
    }
  }, lang);
  await page.route(/\/api\//, json);
  await page.goto(path);
};

for (const [label, fields, calls, chats] of [
  ['unclaimed, no numbers', {}, 0, 0],
  ['phone enabled', { phone: '+96890000000' }, 2, 0],
  ['phone and WhatsApp null', { phone: null, whatsAppNumber: null, isClaimed: true }, 0, 0],
  ['WhatsApp confirmed', { whatsAppNumber: '+96891111111' }, 0, 1],
]) {
  test(`salon page: ${label}`, async ({ page }) => {
    const salon = { ...listing, ...fields };
    await open(page, 'en', `/salons/muscat/rose-${id}`, (r) => r.fulfill({ json: r.request().url().endsWith(id) ? salon : [salon] }));
    await expect(page.getByRole('heading', { level: 1 })).toContainText('Rose');
    await expect(page.locator('a[href^="tel:"]')).toHaveCount(calls);
    await expect(page.getByRole('link', { name: 'Message on WhatsApp' })).toHaveCount(chats);
    const schema = (await page.locator('script[type="application/ld+json"]').allTextContents()).join('');
    expect(schema.includes('telephone')).toBe(calls > 0);
  });
}

for (const lang of ['en', 'ar']) {
  test(`owner publishes contacts (${lang})`, async ({ page }) => {
    let sent;
    const salon = { name: 'Rose', phone: '+96890000000', isVerified: true, showPhonePublicly: false, whatsAppNumber: null };
    await open(page, lang, '/salon/settings', (r) => {
      if (r.request().method() === 'PUT') sent = r.request().postDataJSON();
      return r.fulfill({ json: { success: true, salon } });
    });
    await page.locator('input[name="showPhonePublicly"]').check();
    await page.locator('#p-whatsapp').fill('+968 9111 1111');
    await page.locator('input[name="confirmWhatsAppNumber"]').check();
    await page.locator('form button[type="submit"]').click();
    await expect.poll(() => sent).toMatchObject({ showPhonePublicly: true, whatsAppNumber: '+968 9111 1111', confirmWhatsAppNumber: true });
    await expect(page.locator('html')).toHaveAttribute('dir', lang === 'ar' ? 'rtl' : 'ltr');
  });
}

for (const path of ['/salons', '/']) {
  for (const phone of ['+96890000000', null]) {
    test(`cards on ${path} with phone ${phone}`, async ({ page }) => {
      await open(page, 'en', path, (r) => r.fulfill({ json: [{ ...listing, phone }] }));
      await expect(page.getByText('Rose').first()).toBeVisible();
      await expect(page.locator('a[href="tel:+96890000000"]')).toHaveCount(phone ? 1 : 0);
    });
  }
}

for (const [label, status, date, shown] of [['active', 1, '2099-01-01', 1], ['cancelled', 4, '2099-01-01', 0], ['past', 1, '2020-01-01', 0]]) {
  test(`booking details phone: ${label}`, async ({ page }) => {
    await page.addInitScript(() => {
      localStorage.setItem('token', 'e2e');
      localStorage.setItem('user', JSON.stringify({ userId: 'e2e', role: 3 }));
    });
    const booking = { id: 'b', status, bookingDate: date, startTime: '10:00', endTime: '11:00', price: 5, totalPrice: 5,
      salon: { id: 's', name: 'Rose', phone: '+96890000000' }, branch: {}, stylist: { name: 'Mona' }, service: { name: 'Haircut' } };
    await page.route(/\/api\//, (r) => r.fulfill({ json: { success: true, booking } }));
    await page.goto('/booking/b');
    await expect(page.getByText('Haircut').first()).toBeVisible();
    await expect(page.locator('a[href="tel:+96890000000"]')).toHaveCount(shown);
  });
}
