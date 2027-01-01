import { test, expect } from '@playwright/test';
import { ADMIN_TOKEN, API_LOG, API_URL, PASSWORD, newPage as openPage, respectRateLimit, verificationLink } from './helpers.js';

const run = Date.now().toString(36);

test.describe.configure({ mode: 'serial' });
test.skip(!API_LOG || !ADMIN_TOKEN, 'Needs API_LOG and ADMIN_TOKEN (see e2e/README.md)');
respectRateLimit(test);

const tomorrow = () => {
  const d = new Date(Date.now() + 86_400_000);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
};

const newPage = async (browser, errors) => {
  const page = await openPage(browser);
  page.on('pageerror', (e) => errors.push(e.message));
  return page;
};

const fillAccount = async (page, name, email) => {
  await page.getByLabel('Full name').fill(name);
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password', { exact: true }).fill(PASSWORD);
  await page.getByRole('checkbox').check();
  await page.getByRole('button', { name: 'Create account' }).click();
};

const saved = async (page) => {
  await expect(page.getByText('Saved').first()).toBeVisible();
  await expect(page.getByRole('dialog')).toHaveCount(0);
};

let owner;
let customer;
let salonName;
const errors = [];

test.beforeAll(async ({ browser }, info) => {
  salonName = `E2E Salon ${info.project.name} ${run}`;
  owner = await newPage(browser, errors);
  customer = await newPage(browser, errors);
});

test.afterEach(() => { expect(errors, 'uncaught page errors').toEqual([]); });

test('salon owner registers and verifies email', async ({}, info) => {
  const email = `owner-${info.project.name}-${run}@example.com`;
  await owner.goto('/register');
  await owner.getByRole('button', { name: /salon owner/i }).click();
  await owner.getByRole('button', { name: 'Next' }).click();
  await expect(owner.getByText('14-day free trial')).toBeVisible();
  await owner.locator('#salonName').fill(salonName);
  await owner.locator('#contactPhone').fill('+96890000000');
  await owner.locator('#city').fill('Muscat');
  await owner.locator('#addressLine').fill('Al Khuwair');
  await owner.getByRole('button', { name: 'Next' }).click();
  await fillAccount(owner, 'E2E Owner', email);
  await expect(owner.getByText('Your salon was submitted')).toBeVisible();
  await owner.goto(await verificationLink(email));
  await expect(owner.getByText(/verified/i).first()).toBeVisible();
});

test('admin approves the salon', async ({ request }) => {
  const headers = { Authorization: `Bearer ${ADMIN_TOKEN}` };
  const list = await request.get(`${API_URL}/admin/salons?status=pending&pageSize=50`, { headers, ignoreHTTPSErrors: true });
  expect(list.ok()).toBeTruthy();
  const salon = (await list.json()).salons.find((s) => s.name === salonName);
  expect(salon, 'new salon is pending approval').toBeTruthy();
  const approved = await request.put(`${API_URL}/admin/salons/${salon.id}/verification`, { headers, data: { isVerified: true }, ignoreHTTPSErrors: true });
  expect(approved.ok()).toBeTruthy();
});

test('owner sets up profile, branch, hours, service, stylist and a day off', async () => {
  await owner.goto('/salon/settings');
  await owner.locator('#p-about').fill('Created by the end-to-end test');
  await owner.getByRole('button', { name: 'Save' }).click();
  await expect(owner.getByText('Saved').first()).toBeVisible();

  await owner.goto('/salon/branches');
  await owner.getByRole('button', { name: 'Add branch' }).click();
  await owner.locator('#br-name').fill('Main branch');
  await owner.locator('#br-address').fill('Way 1');
  await owner.locator('#br-city').fill('Muscat');
  await owner.getByRole('dialog').getByRole('button', { name: 'Save' }).click();
  await saved(owner);

  await owner.getByRole('button', { name: 'Working hours' }).last().click();
  const dialog = owner.getByRole('dialog');
  for (const closed of await dialog.getByRole('checkbox').all()) await closed.uncheck();
  for (const open of await dialog.getByLabel(/Opens$/).all()) await open.fill('09:00');
  for (const close of await dialog.getByLabel(/Closes$/).all()) await close.fill('21:00');
  await dialog.getByRole('button', { name: 'Save' }).click();
  await saved(owner);

  await owner.goto('/salon/services');
  await owner.getByRole('button', { name: 'Add service' }).click();
  await owner.locator('#svc-name').fill('Haircut');
  await owner.locator('#svc-duration').fill('30');
  await owner.locator('#svc-price').fill('5');
  await owner.getByRole('dialog').getByRole('button', { name: 'Save' }).click();
  await saved(owner);

  await owner.goto('/salon/stylists');
  await owner.getByRole('button', { name: 'Add stylist' }).click();
  await owner.locator('#st-name').fill('Mona');
  await owner.locator('#st-branch').selectOption({ label: 'Main branch' });
  await owner.getByRole('dialog').getByRole('checkbox', { name: 'Haircut' }).check();
  await owner.getByRole('dialog').getByRole('button', { name: 'Save' }).click();
  await saved(owner);

  await owner.getByRole('button', { name: 'Days off' }).click();
  await owner.locator('#off-date').fill('2030-01-15');
  await owner.getByRole('button', { name: 'Add day off' }).click();
  await owner.getByRole('dialog').getByRole('button', { name: 'Remove' }).click();
  await expect(owner.getByRole('dialog').getByRole('button', { name: 'Remove' })).toHaveCount(0);
  await owner.keyboard.press('Escape');
});

test('customer registers, verifies, signs out and signs in again', async ({}, info) => {
  const email = `customer-${info.project.name}-${run}@example.com`;
  await customer.goto('/register');
  await customer.getByRole('button', { name: /customer/i }).click();
  await customer.getByRole('button', { name: 'Next' }).click();
  await fillAccount(customer, 'E2E Customer', email);
  await expect(customer.getByText('Welcome to Zayna')).toBeVisible();
  await customer.goto(await verificationLink(email));
  await expect(customer.getByText(/verified/i).first()).toBeVisible();

  await customer.goto('/dashboard');
  await customer.getByRole('button', { name: 'Account menu' }).click();
  await customer.getByRole('button', { name: 'Logout' }).click();
  await customer.goto('/dashboard');
  await expect(customer).toHaveURL(/\/login/);

  await customer.getByLabel('Email').fill(email);
  await customer.getByLabel('Password', { exact: true }).fill('wrong-password');
  await customer.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(customer.getByText('The email or password is incorrect.')).toBeVisible();
  await customer.getByLabel('Password', { exact: true }).fill(PASSWORD);
  await customer.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(customer).toHaveURL(/\/dashboard/);
});

const book = async () => {
  await customer.goto('/book');
  await customer.locator('.card').filter({ hasText: salonName }).getByRole('link', { name: 'Book now' }).click();
  await customer.getByRole('button', { name: /Haircut/ }).click();
  await customer.getByRole('button', { name: /Mona/ }).click();
  await customer.locator('#booking-date').fill(tomorrow());
  await customer.getByRole('button', { name: /^\d{2}:\d{2}$/ }).first().click();
  await customer.getByRole('button', { name: 'Next' }).click();
  await customer.getByRole('button', { name: /Confirm booking|Send booking request/ }).click();
  await expect(customer).toHaveURL(/\/booking\//);
};

test('customer books and cancels', async () => {
  await book();
  await customer.getByRole('button', { name: 'Cancel booking' }).click();
  await customer.getByRole('button', { name: 'Yes, cancel booking' }).click();
  await expect(customer.getByText('Cancelled').first()).toBeVisible();
});

test('owner sees a new booking in the list and calendar, then cancels it', async () => {
  await book();
  await owner.goto('/salon/appointments');
  await owner.getByRole('button', { name: /^Upcoming/ }).click();
  const row = owner.getByRole('row').filter({ hasText: 'E2E Customer' }).filter({ hasNotText: 'Cancelled' });
  await expect(row).toHaveCount(1);
  if (await row.getByRole('button', { name: 'Confirm' }).count()) {
    await row.getByRole('button', { name: 'Confirm' }).click();
    await expect(row.getByText('Confirmed')).toBeVisible();
  }

  await owner.getByRole('button', { name: 'Calendar' }).click();
  if (new Date().getDay() === 6) await owner.getByRole('button', { name: 'Next week' }).click(); // tomorrow is next week
  await owner.getByRole('button', { name: /E2E Customer/ }).click();
  await owner.getByRole('dialog').getByRole('button', { name: 'Cancel', exact: true }).click();
  await expect(owner.getByRole('dialog').getByRole('button', { name: 'Cancel', exact: true })).toHaveCount(0);
});

const move = async (scope, page) => {
  await scope.getByRole('button', { name: 'Reschedule' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: /^\d{2}:\d{2}$/ }).last().click();
  await dialog.getByRole('button', { name: 'Move to this time' }).click();
  await expect(dialog).toHaveCount(0);
};

test('customer and owner reschedule a booking', async () => {
  await book();
  const id = customer.url().split('/').pop();
  await move(customer.getByRole('main'), customer);
  await expect(customer.getByText(/Booking moved/).first()).toBeVisible();

  await owner.goto('/salon/appointments');
  await owner.getByRole('button', { name: /^Upcoming/ }).click();
  const row = owner.getByRole('row').filter({ hasText: 'E2E Customer' }).filter({ has: owner.getByRole('button', { name: 'Reschedule' }) });
  await move(row, owner);

  await customer.goto(`/booking/${id}`);
  await customer.getByRole('button', { name: 'Cancel booking' }).click();
  await customer.getByRole('button', { name: 'Yes, cancel booking' }).click();
  await expect(customer.getByText('Cancelled').first()).toBeVisible();
});

test('Arabic pages are right-to-left and do not scroll sideways', async () => {
  for (const [page, paths] of [[customer, ['/', '/salons', '/book', '/dashboard', '/profile']],
    [owner, ['/salon/dashboard', '/salon/appointments', '/salon/branches', '/salon/services', '/salon/stylists', '/salon/settings']]]) {
    await page.evaluate(() => localStorage.setItem('language', 'ar'));
    for (const path of paths) {
      await page.goto(path);
      await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
      await page.waitForLoadState('networkidle');
      expect(await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth), path).toBeLessThanOrEqual(2);
    }
  }
});
