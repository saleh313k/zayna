import { test } from 'node:test';
import assert from 'node:assert/strict';
import { bookingPath, listingCity, listingName } from '../src/utils/directory.js';

test('Arabic falls back to English and the reverse', () => {
  assert.equal(listingName({ name: 'Rose', nameAr: 'وردة' }, 'ar'), 'وردة');
  assert.equal(listingName({ name: 'Rose', nameAr: null }, 'ar'), 'Rose');
  assert.equal(listingName({ name: null, nameAr: 'وردة' }, 'en'), 'وردة');
  assert.equal(listingCity({ city: null, cityAr: null }, 'en'), '');
});

test('booking link opens the claimed salon when there is one', () => {
  assert.equal(bookingPath({ salonId: 'abc' }), '/book?salonId=abc');
  assert.equal(bookingPath({ salonId: null }), '/book');
});
