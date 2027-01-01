// Week maths and data loading for the owner calendar.
import { parseLocalDate, toIsoDate } from './bookingFormat.js';

export const addDays = (date, n) => new Date(date.getFullYear(), date.getMonth(), date.getDate() + n);

// Weeks start on Sunday (Oman). Returns the seven ISO dates of the week containing `date`.
export const weekOf = (date) => {
  const start = addDays(date, -date.getDay());
  return Array.from({ length: 7 }, (_, i) => toIsoDate(addDays(start, i)));
};

export const shiftWeek = (isoDate, weeks) => addDays(parseLocalDate(isoDate), weeks * 7);

const MAX_PAGES = 20; // 1,000 bookings

// The API has no date-range filter. `scope=all` is ordered newest date first, so read pages
// until they are older than the requested range.
export const loadRange = async (getPage, from, to) => {
  const found = [];
  for (let page = 1; page <= MAX_PAGES; page += 1) {
    const { bookings = [], total = 0 } = await getPage(page);
    found.push(...bookings.filter((b) => b.bookingDate >= from && b.bookingDate <= to));
    const oldest = bookings[bookings.length - 1]?.bookingDate;
    if (!oldest || oldest < from || page * 50 >= total) return { bookings: found, truncated: false };
  }
  return { bookings: found, truncated: true };
};
