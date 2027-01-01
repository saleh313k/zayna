// Salon claim journey against the REAL API (backend/SALON_CLAIMS_API.md). Creates accounts, claims and a salon:
// development database only. See e2e/README.md.
import { test, expect } from '@playwright/test';
import { ADMIN_TOKEN, API_LOG, API_URL, PASSWORD, newPage, respectRateLimit, verificationLink } from './helpers.js';

test.describe.configure({ mode: 'serial' });
test.skip(!API_LOG || !ADMIN_TOKEN, 'Needs API_LOG and ADMIN_TOKEN (see e2e/README.md)');
respectRateLimit(test);

const run = Date.now().toString(36);
const api = { ignoreHTTPSErrors: true };
let listing; // an unclaimed directory listing
let admin;

test.beforeAll(async ({ browser, request }) => {
  const all = await (await request.get(`${API_URL}/publicsalons`, api)).json();
  const wanted = process.env.LISTING_ID;
  for (const candidate of wanted ? all.filter((s) => s.id === wanted) : all) {
    const status = await (await request.get(`${API_URL}/publicsalons/${candidate.id}/claim-status`, api)).json();
    if (status.claimable) { listing = candidate; break; }
  }
  expect(listing, 'an unclaimed directory listing is needed').toBeTruthy();
  admin = await newPage(browser, { token: ADMIN_TOKEN, role: 0 });
});

const profile = () => `/salons/muscat/salon-${listing.id}`;

// From the public profile: discover the button, register, verify the email and reach the form.
const newClaimant = async (browser, tag, info) => {
  const email = `claim-${tag}-${info.project.name}-${run}@example.com`;
  const page = await newPage(browser);
  await page.goto(profile());
  await page.getByRole('link', { name: 'Claim this salon' }).click();
  await expect(page.getByRole('main').getByRole('link', { name: 'Sign in' })).toBeVisible();
  await page.getByRole('link', { name: 'Create an account' }).click();
  await page.getByLabel('Full name').fill(`E2E ${tag} ${run}`);
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password', { exact: true }).fill(PASSWORD);
  await page.getByRole('checkbox').check();
  await page.getByRole('button', { name: 'Create account' }).click();
  await expect(page.getByText('Welcome to Zayna')).toBeVisible();
  await page.goto(await verificationLink(email));
  await expect(page.getByText(/verified/i).first()).toBeVisible();
  await page.goto(`/claim/${listing.id}`);
  return { page, email, name: `E2E ${tag} ${run}` };
};

const submit = async (page) => {
  await page.getByLabel('Phone number').fill('+968 9000 0000');
  await page.getByRole('button', { name: 'Submit claim' }).click();
  const code = await page.getByTestId('verification-code').innerText();
  expect(code).toMatch(/^\d{6}$/);
  await page.getByRole('button', { name: 'I have saved the code' }).click();
  await expect(page.getByTestId('claim-status')).toHaveText('Pending');
  return code;
};

const openAsAdmin = async (claimantName) => {
  await admin.goto('/admin/claims');
  await admin.getByRole('listitem').filter({ hasText: claimantName }).getByRole('link', { name: 'Details' }).click();
};

test('claim endpoints reject anonymous visitors and non-admins', async ({ browser, request }, info) => {
  expect((await request.get(`${API_URL}/admin/claims`, api)).status()).toBe(401);
  expect((await request.post(`${API_URL}/publicsalons/${listing.id}/claims`, { ...api, data: {} })).status()).toBe(401);
  const { page } = await newClaimant(browser, 'auth', info);
  const token = await page.evaluate(() => localStorage.getItem('token'));
  const response = await request.get(`${API_URL}/admin/claims`, { ...api, headers: { Authorization: `Bearer ${token}` } });
  expect(response.status()).toBe(403);
  await page.goto('/admin/claims');
  await expect(page).not.toHaveURL(/\/admin\//);
});

test('a pending claim blocks the button and can be cancelled', async ({ browser }, info) => {
  const { page } = await newClaimant(browser, 'cancel', info);
  await submit(page);
  const visitor = await newPage(browser);
  await visitor.goto(profile());
  await expect(visitor.getByText('A claim for this salon is being reviewed.')).toBeVisible();
  await expect(visitor.getByRole('link', { name: 'Claim this salon' })).toHaveCount(0);
  await page.getByRole('button', { name: 'Cancel this claim' }).click();
  await expect(page.getByTestId('claim-status')).toHaveText('Cancelled');
});

test('admin rejects with a reason and the claimant sees it', async ({ browser }, info) => {
  const { page, name } = await newClaimant(browser, 'reject', info);
  await submit(page);
  await openAsAdmin(name);
  await admin.getByLabel('Reason for rejection (shown to the claimant)').fill('E2E: details did not match');
  await admin.getByRole('button', { name: 'Reject claim' }).click();
  await expect(admin.getByTestId('claim-status')).toHaveText('Rejected');
  await page.reload();
  await expect(page.getByTestId('claim-status')).toHaveText('Rejected');
  await expect(page.getByText('E2E: details did not match')).toBeVisible();
});

test('verify, approve, sign in again and reach the salon dashboard', async ({ browser }, info) => {
  const { page, email, name } = await newClaimant(browser, 'owner', info);
  const code = await submit(page);

  await openAsAdmin(name);
  await expect(admin.getByRole('button', { name: 'Approve', exact: true })).toBeDisabled();
  await admin.getByLabel('Code given on the call').fill(code === '000000' ? '111111' : '000000');
  await admin.getByRole('button', { name: 'Record verification' }).click();
  await expect(admin.getByText('The verification code is not correct.')).toBeVisible();
  await admin.getByLabel('Code given on the call').fill(code);
  await admin.getByRole('button', { name: 'Record verification' }).click();
  await admin.getByRole('button', { name: 'Approve', exact: true }).click();
  await expect(admin.getByTestId('claim-status')).toHaveText('Approved');

  // The role changed, so the old session must end.
  await page.goto('/claims');
  await expect(page).toHaveURL(/\/login/);
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password', { exact: true }).fill(PASSWORD);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page).toHaveURL(/\/salon\/dashboard/);
  await expect(page.getByText(listing.name).first()).toBeVisible();

  const visitor = await newPage(browser);
  await visitor.goto(profile());
  await expect(visitor.getByRole('heading', { name: listing.name }).first()).toBeVisible();
  await expect(visitor.getByRole('link', { name: 'Claim this salon' })).toHaveCount(0);
});
