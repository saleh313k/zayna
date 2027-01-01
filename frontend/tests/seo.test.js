import test from 'node:test';
import assert from 'node:assert/strict';
import { salonPath, salonTitle, salonDescription, salonSchema, openingSpec } from '../src/utils/seo.js';
import { sitemap, renderSalon } from '../server/seo-server.js';

const a = { id: '11111111-1111-1111-1111-111111111111', name: 'Rose Salon', nameAr: 'صالون الورد', city: 'Muscat', address: 'Al Khuwair', phone: '+96890000000', rating: 4.8 };
const b = { id: '22222222-2222-2222-2222-222222222222', name: 'Pearl', city: 'Sohar' };

test('URLs, titles and descriptions are unique and not empty', () => {
  for (const fn of [salonPath, salonTitle, salonDescription]) {
    const values = [a, b].map((s) => fn(s));
    assert.equal(new Set(values).size, 2);
    assert.ok(values.every(Boolean));
  }
  assert.equal(salonPath({ id: a.id, name: 'صالون' }), `/salons/oman/salon-${a.id}`);
});

test('sitemap holds public pages only', () => {
  const xml = sitemap([a, b, { id: 'x' }]);
  assert.equal(xml.match(/<loc>/g).length, 6);
  assert.doesNotMatch(xml, /admin|login|dashboard|lastmod/);
});

test('schema and HTML do not publish ratings or phone numbers', () => {
  const json = JSON.stringify(salonSchema(a));
  const html = renderSalon('<head><title>x</title></head><div id="root"></div>', a);
  assert.doesNotMatch(json + html, /aggregateRating|96890000000/);
  assert.match(html, /lang="ar" dir="rtl"/);
  assert.match(html, /rel="canonical" href="https:\/\/zayna\.me\/salons\/muscat\/rose-salon-/);
});

test('opening hours are converted or omitted', () => {
  assert.equal(openingSpec([{ day: 'Monday', hours: '9:00 AM–10:00 PM' }])[0].closes, '22:00');
  assert.equal(openingSpec([{ day: 'Friday', hours: 'Closed' }]), undefined);
});
