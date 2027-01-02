import test from 'node:test';
import assert from 'node:assert/strict';
import { salonPath, salonTitle, salonDescription, salonSchema, openingSpec, nearbySalons } from '../src/utils/seo.js';
import { sitemap, renderSalon } from '../server/seo-server.js';
import { cityFromAddress } from '../server/propose-cities.js';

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

test('schema publishes a phone only when the API returns one, and never ratings', () => {
  const json = JSON.stringify(salonSchema(a));
  const html = renderSalon('<head><title>x</title></head><div id="root"></div>', a);
  assert.doesNotMatch(json + html, /aggregateRating/);
  assert.match(html, /lang="ar" dir="rtl"/);
  assert.match(html, /rel="canonical" href="https:\/\/zayna\.me\/salons\/muscat\/rose-salon-/);
});

test('opening hours are converted or omitted', () => {
  assert.equal(openingSpec([{ day: 'Monday', hours: '9:00 AM–10:00 PM' }])[0].closes, '22:00');
  assert.equal(openingSpec([{ day: 'Friday', hours: 'Closed' }]), undefined);
});

test('shared AM/PM and split shifts are read correctly', () => {
  const spec = openingSpec([{ day: 'Friday', hours: '1:00 – 10:00 PM' }, { day: 'Monday', hours: '10:00 AM – 2:00 PM, 3:30 – 11:00 PM' }]);
  assert.deepEqual(spec.map((x) => `${x.opens}-${x.closes}`), ['13:00-22:00', '10:00-14:00', '15:30-23:00']);
});

test('city comes only from a named place in the address', () => {
  assert.equal(cityFromAddress('Al Nuzha St, Sib 122, Oman').city, 'Muscat');
  assert.equal(cityFromAddress('Mutrah muscat Al khoud, مسقط 112, Oman').city, 'Muscat');
  assert.equal(cityFromAddress('Sohar St, Oman'), null);
});

test('nearby salons are ordered by distance and skip unlocated ones', () => {
  const at = (id, lat) => ({ id, name: id, lat, lng: 58.4 });
  assert.deepEqual(nearbySalons(at('me', 23.6), [at('far', 23.7), at('me', 23.6), at('near', 23.61), { id: 'none', name: 'none' }]).map((s) => s.id), ['near', 'far']);
});

test('schema telephone follows the public phone field', () => {
  assert.equal(salonSchema(a).telephone, a.phone);
  assert.doesNotMatch(JSON.stringify(salonSchema({ ...a, phone: null })), /telephone/);
});
