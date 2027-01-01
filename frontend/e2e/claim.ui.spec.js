// Claim UI against the PROPOSED contract (BACKEND_REQUESTS.md) with intercepted responses.
// This checks the screens only. It says nothing about the real backend: see claim.real.spec.js.
import { test, expect } from '@playwright/test';

const ID = '11111111-1111-1111-1111-111111111111';
const PROFILE = `/salons/muscat/rose-${ID}`;
const LABELS = {
  en: { cta: 'Claim this salon', signIn: 'Sign in', phone: 'Phone number', submit: 'Submit claim', pending: 'Pending', approved: 'Approved', rejected: 'Rejected', details: 'Details', approve: 'Approve', reject: 'Reject claim', reason: 'Reason for rejection (shown to the claimant)', dashboard: 'Sign in to your dashboard', duplicate: 'You already have a claim for this salon.', fallback: 'Continue on WhatsApp' },
  ar: { cta: 'طالِب بملكية هذا الصالون', signIn: 'تسجيل الدخول', phone: 'رقم الهاتف', submit: 'إرسال الطلب', pending: 'قيد المراجعة', approved: 'مقبول', rejected: 'مرفوض', details: 'التفاصيل', approve: 'موافقة', reject: 'رفض الطلب', reason: 'سبب الرفض (يظهر لمقدم الطلب)', dashboard: 'سجّل الدخول إلى لوحتك', duplicate: 'لديك طلب مسبق لهذا الصالون.', fallback: 'المتابعة عبر واتساب' },
};
const claim = (status, extra = {}) => ({ id: 'c1', publicSalonId: ID, salonName: 'Rose', status, contactName: 'Huda', claimantEmail: 'h@example.com', contactPhone: '+96890000000', createdAt: '2026-12-30T10:00:00', ...extra });

// role: null = signed out, 0 = admin, 3 = customer
const open = async (page, { lang, role = 3, claims = [], create, missing = false }) => {
  const state = { claims, posts: [] };
  const signedIn = role !== null;
  await page.addInitScript(([l, r]) => {
    localStorage.setItem('language', l);
    if (r !== null && !sessionStorage.getItem('seeded')) {
      localStorage.setItem('token', 't');
      localStorage.setItem('user', JSON.stringify({ userId: 'u', role: r, fullName: 'Huda', isEmailVerified: true }));
      sessionStorage.setItem('seeded', '1');
    }
  }, [lang, role]);
  await page.route(/\/api\//, async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname.split('/api')[1].toLowerCase();
    const cors = { 'access-control-allow-origin': '*', 'access-control-allow-headers': '*', 'access-control-allow-methods': '*' };
    const reply = (status, body) => route.fulfill({ status, headers: cors, contentType: 'application/json', body: JSON.stringify(body) });
    if (request.method() === 'OPTIONS') return reply(204, {});
    if (path === `/publicsalons/${ID}`) return reply(200, { id: ID, name: 'Rose', address: 'Muscat' });
    if (path === '/publicsalons') return reply(200, []);
    if (path.includes('salon-claims') && missing) return route.fulfill({ status: 404, headers: cors, body: '' });
    if (path === '/salon-claims/mine') return signedIn ? reply(200, { success: true, claims: state.claims }) : reply(401, {});
    if (path === '/salon-claims') {
      state.posts.push(request.postDataJSON());
      if (create === 'duplicate') { state.claims = [claim('Pending')]; return reply(409, { success: false, code: 'CLAIM_EXISTS', message: 'dup' }); }
      state.claims = [claim('Pending')];
      return reply(201, { success: true, claim: state.claims[0] });
    }
    if (path === '/admin/salon-claims') {
      const wanted = new URL(request.url()).searchParams.get('status');
      const list = state.claims.filter((c) => c.status.toLowerCase() === wanted);
      return reply(200, { success: true, claims: list, total: list.length });
    }
    const decision = path.match(/^\/admin\/salon-claims\/c1\/(approve|reject)$/);
    if (decision) {
      state.posts.push({ decision: decision[1], ...(request.postDataJSON() || {}) });
      state.claims = [claim(decision[1] === 'approve' ? 'Approved' : 'Rejected')];
      return reply(200, { success: true });
    }
    return reply(200, { success: true, count: 0 });
  });
  return state;
};

const noSidewaysScroll = async (page) =>
  expect(await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)).toBeLessThanOrEqual(2);

for (const lang of ['en', 'ar']) {
  const L = LABELS[lang];
  test.describe(`claim UI (${lang}, mocked API)`, () => {
    test('profile button leads signed-out visitors to sign in', async ({ page }) => {
      await open(page, { lang, role: null });
      await page.goto(PROFILE);
      await page.getByRole('link', { name: L.cta }).first().click();
      await expect(page).toHaveURL(`/claim/${ID}`);
      await expect(page.locator('html')).toHaveAttribute('dir', lang === 'ar' ? 'rtl' : 'ltr');
      await noSidewaysScroll(page);
      await page.getByRole('main').getByRole('link', { name: L.signIn }).click();
      await expect(page).toHaveURL(/\/login/);
    });

    test('customer submits a claim and sees the server status', async ({ page }) => {
      const state = await open(page, { lang });
      await page.goto(`/claim/${ID}`);
      await page.getByLabel(L.phone).fill('+96890000000');
      await page.getByRole('button', { name: L.submit }).click();
      await expect(page.getByTestId('claim-status')).toHaveText(L.pending);
      expect(state.posts[0]).toMatchObject({ publicSalonId: ID, contactName: 'Huda', contactPhone: '+96890000000', position: 'Owner' });
      await noSidewaysScroll(page);
    });

    test('a duplicate claim is explained and the existing one shown', async ({ page }) => {
      await open(page, { lang, create: 'duplicate' });
      await page.goto(`/claim/${ID}`);
      await page.getByLabel(L.phone).fill('+96890000000');
      await page.getByRole('button', { name: L.submit }).click();
      await expect(page.getByTestId('claim-status')).toHaveText(L.pending);
    });

    test('rejected claims show the reason', async ({ page }) => {
      await open(page, { lang, claims: [claim('Rejected', { rejectionReason: 'Phone did not match' })] });
      await page.goto('/claims');
      await expect(page.getByTestId('claim-status')).toHaveText(L.rejected);
      await expect(page.getByText('Phone did not match')).toBeVisible();
    });

    test('approved claims ask for a new sign-in', async ({ page }) => {
      await open(page, { lang, claims: [claim('Approved')] });
      await page.goto(`/claim/${ID}`);
      await expect(page.getByTestId('claim-status')).toHaveText(L.approved);
      await page.getByRole('button', { name: L.dashboard }).click();
      await expect(page).toHaveURL(/\/login/);
    });

    test('without claim endpoints the honest WhatsApp fallback is shown', async ({ page }) => {
      await open(page, { lang, role: null, missing: true });
      await page.goto(`/claim/${ID}`);
      await expect(page.getByRole('button', { name: L.fallback })).toBeVisible();
    });

    test('admin approves a pending claim', async ({ page }) => {
      const state = await open(page, { lang, role: 0, claims: [claim('Pending')] });
      page.on('dialog', (d) => d.accept());
      await page.goto('/admin/claims');
      await page.getByRole('button', { name: L.details }).click();
      await page.getByRole('dialog').getByRole('button', { name: L.approve, exact: true }).click();
      await expect(page.getByRole('dialog')).toHaveCount(0);
      expect(state.posts).toEqual([{ decision: 'approve' }]);
      await noSidewaysScroll(page);
    });

    test('admin must give a reason to reject', async ({ page }) => {
      const state = await open(page, { lang, role: 0, claims: [claim('Pending')] });
      await page.goto('/admin/claims');
      await page.getByRole('button', { name: L.details }).click();
      const reject = page.getByRole('dialog').getByRole('button', { name: L.reject });
      await expect(reject).toBeDisabled();
      await page.getByLabel(L.reason).fill('No match');
      await reject.click();
      await expect(page.getByRole('dialog')).toHaveCount(0);
      expect(state.posts).toEqual([{ decision: 'reject', reason: 'No match' }]);
    });

    test('customers cannot open the admin claim list', async ({ page }) => {
      await open(page, { lang });
      await page.goto('/admin/claims');
      await expect(page).not.toHaveURL(/\/admin\//);
    });
  });
}
