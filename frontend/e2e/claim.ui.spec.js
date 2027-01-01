// Claim UI with responses shaped like backend/SALON_CLAIMS_API.md, intercepted in the browser.
// This checks the screens only. It says nothing about the real backend: see claim.real.spec.js.
import { test, expect } from '@playwright/test';

const ID = '11111111-1111-1111-1111-111111111111';
const PROFILE = `/salons/muscat/rose-${ID}`;
const LABELS = {
  en: { cta: 'Claim this salon', signIn: 'Sign in', phone: 'Phone number', submit: 'Submit claim', saved: 'I have saved the code', cancel: 'Cancel this claim', pending: 'Pending', approved: 'Approved', rejected: 'Rejected', cancelled: 'Cancelled', code: 'Code given on the call', verify: 'Record verification', approve: 'Approve', reject: 'Reject claim', reason: 'Reason for rejection (shown to the claimant)', dashboard: 'Sign in to your dashboard', fallback: 'Continue on WhatsApp' },
  ar: { cta: 'طالِب بملكية هذا الصالون', signIn: 'تسجيل الدخول', phone: 'رقم الهاتف', submit: 'إرسال الطلب', saved: 'حفظت الرمز', cancel: 'إلغاء هذا الطلب', pending: 'قيد المراجعة', approved: 'مقبول', rejected: 'مرفوض', cancelled: 'ملغى', code: 'الرمز المذكور في المكالمة', verify: 'تسجيل التحقق', approve: 'موافقة', reject: 'رفض الطلب', reason: 'سبب الرفض (يظهر لمقدم الطلب)', dashboard: 'سجّل الدخول إلى لوحتك', fallback: 'المتابعة عبر واتساب' },
};
const claim = (status, extra = {}) => ({ id: 'c1', publicSalonId: ID, listingName: 'Rose', listingPhone: '+96824000000', businessName: 'Rose', claimantName: 'Huda', claimantPhone: '+96890000000', status, verificationStatus: 'Unverified', verificationMethod: 'None', createdAt: '2026-12-30T10:00:00', expiresAt: '2027-01-13T10:00:00', ...extra });

// role: null = signed out, 0 = admin, 3 = customer
const open = async (page, { lang, role = 3, claims = [], conflict = false, missing = false, claimed = false }) => {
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
    const isPost = request.method() === 'POST';
    const pending = () => state.claims.some((c) => c.status === 'Pending');
    if (request.method() === 'OPTIONS') return reply(204, {});
    if (path === `/publicsalons/${ID}`) return reply(200, { id: ID, name: 'Rose', address: 'Muscat', phone: '+96824000000' });
    if (path === '/publicsalons') return reply(200, []);
    if (/claim/.test(path) && missing) return route.fulfill({ status: 404, headers: cors, body: '' });
    if (path === `/publicsalons/${ID}/claim-status`) return reply(200, { success: true, claimed, pending: pending(), claimable: !claimed && !pending() });
    if (path === '/claims/mine') return signedIn ? reply(200, { success: true, claims: state.claims }) : reply(401, {});
    if (path === `/publicsalons/${ID}/claims` && isPost) {
      state.posts.push(request.postDataJSON());
      state.claims = [claim('Pending')];
      if (conflict) return reply(409, { success: false, code: 'CLAIM_ALREADY_ACTIVE', message: 'dup' });
      return reply(201, { success: true, claimId: 'c1', status: 'Pending', verificationCode: '123456', expiresAt: '2027-01-13T10:00:00' });
    }
    if (path === '/claims/c1/cancel') { state.claims = [claim('Cancelled')]; return reply(200, { success: true }); }
    if (path === '/admin/claims') return reply(200, { success: true, claims: state.claims, total: state.claims.length });
    if (path === '/admin/claims/c1') return reply(200, { success: true, claim: state.claims[0], verificationAttempts: 0, history: [] });
    const action = path.match(/^\/admin\/claims\/c1\/(verify|approve|reject)$/)?.[1];
    if (action) {
      const body = request.postDataJSON() || {};
      state.posts.push({ action, ...body });
      if (action === 'verify' && body.code !== '123456') return reply(400, { success: false, code: 'CODE_INVALID' });
      if (action === 'verify') state.claims = [claim('Pending', { verificationStatus: 'Verified', verificationMethod: 'BusinessPhoneCall' })];
      else state.claims = [claim(action === 'approve' ? 'Approved' : 'Rejected')];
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

    test('customer submits, is shown the code once, then cancels', async ({ page }) => {
      const state = await open(page, { lang });
      page.on('dialog', (d) => d.accept());
      await page.goto(`/claim/${ID}`);
      await page.getByLabel(L.phone).fill('+96890000000');
      await page.getByRole('button', { name: L.submit }).click();
      await expect(page.getByTestId('verification-code')).toHaveText('123456');
      expect(state.posts[0]).toMatchObject({ name: 'Huda', phone: '+96890000000', businessName: 'Rose' });
      await noSidewaysScroll(page);
      expect(await page.evaluate(() => JSON.stringify([localStorage, sessionStorage]))).not.toContain('123456');
      await page.getByRole('button', { name: L.saved }).click();
      await expect(page.getByTestId('claim-status')).toHaveText(L.pending);
      await expect(page.getByText('123456')).toHaveCount(0);
      await page.getByRole('button', { name: L.cancel }).click();
      await expect(page.getByTestId('claim-status')).toHaveText(L.cancelled);
    });

    test('a conflicting claim is explained', async ({ page }) => {
      await open(page, { lang, conflict: true });
      await page.goto(`/claim/${ID}`);
      await page.getByLabel(L.phone).fill('+96890000000');
      await page.getByRole('button', { name: L.submit }).click();
      await expect(page.getByTestId('claim-status')).toHaveText(L.pending);
    });

    test('claimed salons have no claim button', async ({ page }) => {
      await open(page, { lang, claimed: true });
      await page.goto(PROFILE);
      await expect(page.getByRole('heading', { name: 'Rose' }).first()).toBeVisible();
      await expect(page.getByRole('link', { name: L.cta })).toHaveCount(0);
    });

    test('rejected claims show the reason', async ({ page }) => {
      await open(page, { lang, claims: [claim('Rejected', { decisionReason: 'Phone did not match' })] });
      await page.goto('/claims');
      await expect(page.getByTestId('claim-status')).toHaveText(L.rejected);
      await expect(page.getByText('Phone did not match')).toBeVisible();
    });

    test('approved claims ask for a new sign-in', async ({ page }) => {
      await open(page, { lang, claimed: true, claims: [claim('Approved')] });
      await page.goto(`/claim/${ID}`);
      await expect(page.getByTestId('claim-status')).toHaveText(L.approved);
      await page.getByRole('button', { name: L.dashboard }).click();
      await expect(page).toHaveURL(/\/login/);
    });

    test('without claim endpoints the WhatsApp fallback is shown', async ({ page }) => {
      await open(page, { lang, role: null, missing: true });
      await page.goto(`/claim/${ID}`);
      await expect(page.getByRole('button', { name: L.fallback })).toBeVisible();
    });

    test('admin verifies the code, then approves', async ({ page }) => {
      const state = await open(page, { lang, role: 0, claims: [claim('Pending')] });
      page.on('dialog', (d) => d.accept());
      await page.goto('/admin/claims/c1');
      const approve = page.getByRole('button', { name: L.approve, exact: true });
      await expect(approve).toBeDisabled();
      await page.getByLabel(L.code).fill('000000');
      await page.getByRole('button', { name: L.verify }).click();
      await expect(approve).toBeDisabled();
      await page.getByLabel(L.code).fill('123456');
      await page.getByRole('button', { name: L.verify }).click();
      await approve.click();
      await expect(page.getByTestId('claim-status')).toHaveText(L.approved);
      expect(state.posts.map((p) => p.action)).toEqual(['verify', 'verify', 'approve']);
      await noSidewaysScroll(page);
    });

    test('admin must give a reason to reject', async ({ page }) => {
      const state = await open(page, { lang, role: 0, claims: [claim('Pending')] });
      await page.goto('/admin/claims/c1');
      const reject = page.getByRole('button', { name: L.reject });
      await expect(reject).toBeDisabled();
      await page.getByLabel(L.reason).fill('No match');
      await reject.click();
      await expect(page.getByTestId('claim-status')).toHaveText(L.rejected);
      expect(state.posts).toEqual([{ action: 'reject', reason: 'No match' }]);
    });

    test('customers cannot open the admin claim screens', async ({ page }) => {
      await open(page, { lang });
      for (const path of ['/admin/claims', '/admin/claims/c1']) {
        await page.goto(path);
        await expect(page).not.toHaveURL(/\/admin\//);
      }
    });
  });
}
