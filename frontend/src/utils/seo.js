// Shared by the React page and server/seo-server.js, so both emit the same URLs and text.
import { toSlug } from './slug.js';

export const SITE = 'https://zayna.me';

export const salonPath = (s) =>
  `/salons/${toSlug(s.city || '') || 'oman'}/${toSlug(s.name || '') || 'salon'}-${s.id}`;

const pick = (s, ar, key) => (ar ? s[`${key}Ar`] || s[key] : s[key] || s[`${key}Ar`]) || '';

// Only stored facts: no ratings, prices or quality claims.
export const salonIntro = (s, lang = 'en') => {
  const ar = lang.startsWith('ar');
  const name = pick(s, ar, 'name');
  const city = pick(s, ar, 'city') || (ar ? 'عُمان' : 'Oman');
  const parts = [ar ? `${name} مدرج في دليل زينة للصالونات في ${city}.` : `${name} is listed in the ZAYNA salon directory for ${city}.`];
  if (s.address) parts.push(ar ? `العنوان: ${s.address}.` : `Address: ${s.address}.`);
  if (s.isActive) parts.push(ar ? 'الحجز عبر الإنترنت متاح.' : 'Online booking is available.');
  else parts.push(ar ? 'الحجز عبر زينة غير متاح حالياً، يرجى التأكد من الصالون مباشرة.' : 'Booking through ZAYNA is not available yet, so confirm details with the salon.');
  return parts.join(' ');
};

export const salonTitle = (s, lang = 'en') => {
  const ar = lang.startsWith('ar');
  const city = pick(s, ar, 'city') || (ar ? 'عُمان' : 'Oman');
  return `${pick(s, ar, 'name')} – ${city} | ${ar ? 'زينة' : 'ZAYNA'}`;
};

export const salonDescription = (s, lang) => {
  const text = salonIntro(s, lang);
  return text.length > 155 ? `${text.slice(0, 154)}…` : text;
};

// Google writes a shared AM/PM once ("1:00 – 10:00 PM") and split shifts with commas.
const toRange = (text) => {
  if (/^open 24 hours$/i.test(text.trim())) return { opens: '00:00', closes: '23:59' };
  const parts = text.split('–').map((v) => v.trim().match(/^(\d{1,2}):(\d{2})\s*([AP]M)?$/i));
  if (parts.length !== 2 || !parts[0] || !parts[1]) return null;
  const clock = (m, meridiem) => `${String(meridiem ? (Number(m[1]) % 12) + (meridiem.toUpperCase() === 'PM' ? 12 : 0) : Number(m[1])).padStart(2, '0')}:${m[2]}`;
  return { opens: clock(parts[0], parts[0][3] || parts[1][3]), closes: clock(parts[1], parts[1][3]) };
};

// Unparseable hours (for example "Closed") are left out, never guessed.
export const openingSpec = (parsed) => {
  const spec = parsed.flatMap(({ day, hours }) => hours.split(',').map(toRange).filter(Boolean)
    .map((range) => ({ '@type': 'OpeningHoursSpecification', dayOfWeek: `https://schema.org/${day}`, ...range })));
  return spec.length ? spec : undefined;
};

// The API returns a phone only when the owner published it. No AggregateRating (rating source unverified).
export const salonSchema = (s) => ({
  '@context': 'https://schema.org',
  '@type': 'BeautySalon',
  '@id': SITE + salonPath(s),
  url: SITE + salonPath(s),
  name: s.name || s.nameAr,
  telephone: s.phone || undefined,
  image: s.photoURL || s.photoUrl || undefined,
  address: { '@type': 'PostalAddress', streetAddress: s.address || undefined, addressLocality: s.city || undefined, addressCountry: 'OM' },
  geo: s.lat != null && s.lng != null ? { '@type': 'GeoCoordinates', latitude: s.lat, longitude: s.lng } : undefined,
});

const km = (a, b) => {
  const rad = Math.PI / 180;
  const x = (b.lng - a.lng) * rad * Math.cos(((a.lat + b.lat) / 2) * rad);
  return 6371 * Math.hypot(x, (b.lat - a.lat) * rad);
};

// Straight-line distance, not driving distance. Salons without coordinates are skipped.
export const nearbySalons = (salon, all, limit = 6) => {
  const located = (s) => s?.id && (s.name || s.nameAr) && s.lat != null && s.lng != null;
  if (!located(salon)) return [];
  return all.filter((s) => located(s) && s.id !== salon.id)
    .map((s) => ({ ...s, km: km(salon, s) }))
    .sort((a, b) => a.km - b.km)
    .slice(0, limit);
};
