import { readFileSync } from 'node:fs';
import { expect } from '@playwright/test';

export const PASSWORD = 'E2e-passw0rd!';
export const { API_LOG, ADMIN_TOKEN, API_URL = 'https://localhost:7001/api' } = process.env;

// The API allows 10 sign-in/claim requests per minute per address. Start each test in a fresh window.
export const respectRateLimit = (test) => test.beforeEach(async ({}, info) => {
  if (process.env.E2E_NO_THROTTLE) return;
  info.setTimeout(info.timeout + 70_000);
  await new Promise((done) => setTimeout(done, 61_000));
});

// The development API logs: "DEV ONLY - email verification link for <email>: <url>"
export const verificationLink = async (email) => {
  let link;
  await expect.poll(() => {
    const escaped = email.replace(/[.+]/g, '\\$&');
    link = readFileSync(API_LOG, 'utf8').match(new RegExp(`verification link for ${escaped}: (\\S+)`))?.[1];
    return Boolean(link);
  }, { message: `no verification link for ${email} in ${API_LOG}`, timeout: 20_000 }).toBe(true);
  const url = new URL(link);
  return url.pathname + url.hash; // open it on the frontend under test
};

export const newPage = async (browser, { language = 'en', token, role } = {}) => {
  const context = await browser.newContext();
  await context.addInitScript(([l, t, r]) => {
    if (!localStorage.getItem('language')) localStorage.setItem('language', l);
    if (t) {
      localStorage.setItem('token', t);
      localStorage.setItem('user', JSON.stringify({ userId: 'e2e', role: r }));
    }
  }, [language, token, role]);
  const page = await context.newPage();
  page.on('dialog', (d) => d.accept());
  return page;
};
