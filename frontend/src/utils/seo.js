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

const to24h = (v = '') => {
  const m = v.trim().match(/^(\d{1,2}):(\d{2})\s*([AP]M)?$/i);
  if (!m) return null;
  const h = m[3] ? (Number(m[1]) % 12) + (m[3].toUpperCase() === 'PM' ? 12 : 0) : Number(m[1]);
  return `${String(h).padStart(2, '0')}:${m[2]}`;
};

// Unparseable hours (for example "Closed") are left out, never guessed.
export const openingSpec = (parsed) => {
  const spec = parsed.flatMap(({ day, hours }) => {
    const [opens, closes] = hours.split('–').map(to24h);
    return opens && closes ? [{ '@type': 'OpeningHoursSpecification', dayOfWeek: `https://schema.org/${day}`, opens, closes }] : [];
  });
  return spec.length ? spec : undefined;
};

// No phone (shown to signed-in visitors only) and no AggregateRating (rating source unverified).
export const salonSchema = (s) => ({
  '@context': 'https://schema.org',
  '@type': 'BeautySalon',
  '@id': SITE + salonPath(s),
  url: SITE + salonPath(s),
  name: s.name || s.nameAr,
  image: s.photoURL || s.photoUrl || undefined,
  address: { '@type': 'PostalAddress', streetAddress: s.address || undefined, addressLocality: s.city || undefined, addressCountry: 'OM' },
  geo: s.lat != null && s.lng != null ? { '@type': 'GeoCoordinates', latitude: s.lat, longitude: s.lng } : undefined,
});
