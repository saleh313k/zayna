// Rescheduling and loyalty history screens with intercepted API responses (screens only).
import { test, expect } from '@playwright/test';

const L = {
  en: { move: 'Reschedule', confirm: 'Move to this time', done: 'Booking moved', show: 'Show history', taken: 'That time is no longer available. Please choose another.' },
  ar: { move: 'تغيير الموعد', confirm: 'نقل إلى هذا الوقت', done: 'تم تغيير الموعد', show: 'عرض السجل', taken: 'لم يعد هذا الوقت متاحاً. يرجى اختيار وقت آخر.' },
};
const named = { id: 'a', name: 'Glow' };
const booking = { id: 'b1', bookingNumber: 'ZN-1', status: 1, paymentType: 1, totalAmount: 5, bookingDate: '2030-01-10', startTime: '10:00', endTime: '10:30', canCancel: true, canReschedule: true, allowedStatuses: [], salon: named, branch: named, stylist: named, service: named };

const open = async (page, lang, { takenOnce = false } = {}) => {
  const state = { puts: [] };
  await page.addInitScript((l) => {
    localStorage.setItem('language', l);
    localStorage.setItem('token', 't');
    localStorage.setItem('user', JSON.stringify({ userId: 'u', role: 3, isEmailVerified: true }));
  }, lang);
  await page.route(/\/api\//, async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname.split('/api')[1];
    const headers = { 'access-control-allow-origin': '*', 'access-control-allow-headers': '*', 'access-control-allow-methods': '*' };
    const reply = (status, body) => route.fulfill({ status, headers, contentType: 'application/json', body: JSON.stringify(body) });
    if (request.method() === 'OPTIONS') return reply(204, {});
    if (path.endsWith('/reschedule-slots')) return reply(200, { success: true, slots: ['11:00:00'] });
    if (path.endsWith('/reschedule')) {
      state.puts.push(request.postDataJSON());
      if (takenOnce && state.puts.length === 1) return reply(409, { success: false, code: 'SLOT_UNAVAILABLE' });
      return reply(200, { success: true, booking });
    }
    if (path === '/booking/b1') return reply(200, { success: true, booking });
    if (path === '/customer/me') return reply(200, { success: true, profile: { fullName: 'Aisha', email: 'a@x.om', loyaltyPoints: 10, hasPassword: true } });
    if (path === '/customer/me/export') return reply(200, { loyaltyHistory: [{ Points: 10, TransactionType: 'Earned', Description: 'Visit ZN-1', CreatedAt: '2026-12-01T10:00:00' }] });
    return reply(200, { success: true, review: null, count: 0 });
  });
  return state;
};

for (const lang of ['en', 'ar']) {
  test(`customer reschedules, including a taken slot (${lang}, mocked API)`, async ({ page }) => {
    const state = await open(page, lang, { takenOnce: true });
    await page.goto('/booking/b1');
    await page.getByRole('button', { name: L[lang].move }).click();
    const dialog = page.getByRole('dialog');
    await dialog.getByRole('button', { name: '11:00' }).click();
    await dialog.getByRole('button', { name: L[lang].confirm }).click();
    await expect(dialog.getByRole('alert')).toHaveText(L[lang].taken);
    await dialog.getByRole('button', { name: '11:00' }).click();
    await dialog.getByRole('button', { name: L[lang].confirm }).click();
    await expect(page.getByText(L[lang].done)).toBeVisible();
    await expect(dialog).toHaveCount(0);
    expect(state.puts[1]).toEqual({ bookingDate: '2030-01-10', startTime: '11:00:00' });
  });

  test(`loyalty history (${lang}, mocked API)`, async ({ page }) => {
    await open(page, lang);
    await page.goto('/profile');
    await page.getByRole('button', { name: L[lang].show }).click();
    await expect(page.getByText('Visit ZN-1')).toBeVisible();
    await expect(page.getByText('+10')).toBeVisible();
  });
}
