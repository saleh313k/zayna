import { test, expect } from '@playwright/test';

const words = {
  en: { takeOver: 'Take over', release: 'Return to assistant', tabs: ['Connection', 'Assistant', 'Statistics'], made: 'Booking made', failed: 'Could not load. Try again' },
  ar: { takeOver: 'تولَّ المحادثة', release: 'إعادة للمساعد', tabs: ['الربط', 'المساعد', 'الإحصائيات'], made: 'تم إنشاء حجز', failed: 'تعذر التحميل. حاول مرة أخرى' },
};

async function open(page, lang, overrides = {}) {
  let human = false;
  const sent = [];
  const now = new Date().toISOString();
  await page.addInitScript((language) => {
    localStorage.setItem('language', language);
    localStorage.setItem('token', 'mock');
    localStorage.setItem('user', JSON.stringify({ userId: 'u', role: 1, fullName: 'Owner', token: 'mock' }));
  }, lang);
  await page.route('**/api/**', async (route) => {
    const path = new URL(route.request().url()).pathname;
    if (!path.startsWith('/api/owner/whatsapp')) return route.fulfill({ json: { success: true, data: [], items: [], notifications: [], unreadCount: 0, count: 0 } });
    const p = path.replace('/api/owner/whatsapp', '');
    if (overrides[p]) return route.fulfill(overrides[p]);
    if (route.request().method() !== 'GET') sent.push(p);
    let json = { success: true };
    if (p === '') json = { success: true, metaConfigured: false, aiConfigured: true, salonVerified: true, retentionDays: 90, connection: { connected: true, needsReconnect: true, displayPhoneNumber: '+968 9000 0000', verifiedName: 'Salon', assistantEnabled: true, language: 'auto', customInstructions: '', businessInfo: '', allowBooking: true, allowCancel: true, allowReschedule: true } };
    else if (p === '/conversations') json = { success: true, hasMore: false, conversations: [{ id: 'c1', contactName: 'سارة', human, unreadCount: 1, lastMessageAt: now }] };
    else if (p.endsWith('/messages')) json = { success: true, human, canReply: true, messages: [{ id: 'm1', author: 0, type: 'text', text: 'أريد قص شعر غداً', status: 0, createdAt: now }, { id: 'm2', author: 1, type: 'text', text: 'Booked! ZN-1', status: 4, bookingEvent: 'created', createdAt: now }] };
    else if (p === '/stats') json = { success: true, activeConversations: 1, waitingForStaff: 0, received: 1, sentByAssistant: 1, sentByStaff: 0, bookingsCreated: 1 };
    else if (p.endsWith('/takeover')) human = true;
    else if (p.endsWith('/release')) human = false;
    return route.fulfill({ json });
  });
  await page.goto('/salon/whatsapp');
  return sent;
}

async function noOverflow(page) {
  expect(await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)).toBeLessThanOrEqual(1);
  expect(await page.locator('body').innerText()).not.toMatch(/whatsapp\.\w+/);
}

for (const lang of ['en', 'ar']) {
  test(`inbox, takeover, reply and tabs (${lang})`, async ({ page }) => {
    const errors = [];
    page.on('pageerror', (e) => errors.push(e.message));
    const sent = await open(page, lang);
    const w = words[lang];
    await page.getByRole('button', { name: /سارة/ }).click();
    await expect(page.getByText(w.made)).toBeVisible();
    await noOverflow(page);
    await page.getByRole('button', { name: w.takeOver }).click();
    await page.getByRole('button', { name: w.release }).click();
    await expect(page.getByRole('button', { name: w.takeOver })).toBeVisible();
    await page.locator('section input[dir=auto]').fill('hello');
    await page.locator('section form button[type=submit]').click();
    await expect.poll(() => sent.join()).toContain('/conversations/c1/reply');
    for (const tab of w.tabs) {
      await page.getByRole('button', { name: tab, exact: true }).click();
      await noOverflow(page);
    }
    expect(errors).toEqual([]);
  });

  test(`a server failure is shown, not a blank page (${lang})`, async ({ page }) => {
    await open(page, lang, { '/conversations': { status: 500, json: { success: false, message: 'x' } } });
    await expect(page.getByRole('button', { name: words[lang].failed })).toBeVisible();
  });
}
