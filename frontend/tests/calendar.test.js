import { test } from 'node:test';
import assert from 'node:assert/strict';
import { loadRange, weekOf } from '../src/utils/calendar.js';

test('weekOf returns Sunday to Saturday across a year boundary', () => {
  const week = weekOf(new Date(2026, 11, 31)); // Thursday
  assert.equal(week[0], '2026-12-27');
  assert.equal(week[6], '2027-01-02');
});

test('loadRange pages newest-first until it passes the range', async () => {
  const pages = [['2027-03-01', '2027-01-10'], ['2027-01-05', '2027-01-03'], ['2027-01-01', '2026-12-01'], ['2026-01-01']];
  const asked = [];
  const result = await loadRange(async (page) => {
    asked.push(page);
    return { bookings: pages[page - 1].map((bookingDate) => ({ bookingDate })), total: 500 };
  }, '2027-01-03', '2027-01-09');
  assert.deepEqual(asked, [1, 2, 3]);
  assert.deepEqual(result.bookings.map((b) => b.bookingDate), ['2027-01-05', '2027-01-03']);
  assert.equal(result.truncated, false);
});

test('loadRange reports truncation instead of silently showing a partial week', async () => {
  const result = await loadRange(async () => ({ bookings: [{ bookingDate: '2030-01-01' }], total: 100000 }), '2027-01-03', '2027-01-09');
  assert.equal(result.truncated, true);
});
