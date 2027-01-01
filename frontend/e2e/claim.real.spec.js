// The complete claim journey against the REAL API: register, verify, claim, admin approval, dashboard.
// Creates data: development database only. See e2e/README.md.
import { readFileSync } from 'node:fs';
import { test, expect } from '@playwright/test';

const { API_LOG, ADMIN_TOKEN, LISTING_ID } = process.env;
const PASSWORD = 'E2e-passw0rd!';

test.skip(!API_LOG || !ADMIN_TOKEN || !LISTING_ID, 'Needs API_LOG, ADMIN_TOKEN and LISTING_ID (an unclaimed listing)');

test('claim journey from public profile to salon dashboard', async ({ browser }, info) => {
  // A listing can only be approved once: run one project per LISTING_ID.
  const email = `claimant-${info.project.name}-${Date.now().toString(36)}@example.com`;
  const context = async (init) => {
    const c = await browser.newContext();
    await c.addInitScript(init.script, init.arg);
    const page = await c.newPage();
    page.on('dialog', (d) => d.accept());
    return page;
  };
  const owner = await context({ script: () => { if (!localStorage.getItem('language')) localStorage.setItem('language', 'en'); } });

  await owner.goto(`/salons/muscat/salon-${LISTING_ID}`);
  await owner.getByRole('link', { name: 'Claim this salon' }).first().click();
  await owner.getByRole('link', { name: 'Create an account' }).click();
  await owner.getByLabel('Full name').fill('E2E Claimant');
  await owner.getByLabel('Email').fill(email);
  await owner.getByLabel('Password', { exact: true }).fill(PASSWORD);
  await owner.getByRole('checkbox').check();
  await owner.getByRole('button', { name: 'Create account' }).click();
  await expect(owner.getByText('Welcome to Zayna')).toBeVisible();

  let link;
  await expect.poll(() => {
    link = readFileSync(API_LOG, 'utf8').match(new RegExp(`verification link for ${email.replace(/[.]/g, '\\.')}: (\\S+)`))?.[1];
    return Boolean(link);
  }, { timeout: 20_000 }).toBe(true);
  const url = new URL(link);
  await owner.goto(url.pathname + url.hash);
  await expect(owner.getByText(/verified/i).first()).toBeVisible();

  await owner.goto(`/claim/${LISTING_ID}`);
  await owner.getByLabel('Phone number').fill('+96890000000');
  await owner.getByRole('button', { name: 'Submit claim' }).click();
  await expect(owner.getByTestId('claim-status')).toHaveText('Pending');

  const admin = await context({
    script: (token) => {
      localStorage.setItem('language', 'en');
      localStorage.setItem('token', token);
      localStorage.setItem('user', JSON.stringify({ userId: 'admin', role: 0 }));
    },
    arg: ADMIN_TOKEN,
  });
  await admin.goto('/admin/claims');
  await admin.getByRole('listitem').filter({ hasText: 'E2E Claimant' }).first().getByRole('button', { name: 'Details' }).click();
  await admin.getByRole('dialog').getByRole('button', { name: 'Approve', exact: true }).click();
  await expect(admin.getByRole('dialog')).toHaveCount(0);

  // The old session ends with the role change; sign in again and land on the dashboard.
  await owner.goto('/login');
  await owner.getByLabel('Email').fill(email);
  await owner.getByLabel('Password', { exact: true }).fill(PASSWORD);
  await owner.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(owner).toHaveURL(/\/salon\/dashboard/);
});
