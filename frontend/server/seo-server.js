// Serves /sitemap.xml and pre-filled HTML for salon pages from the live public API.
import http from 'node:http';
import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';
import { SITE, salonPath, salonIntro, salonTitle, salonDescription, salonSchema, nearbySalons } from '../src/utils/seo.js';

const esc = (v) => String(v).replace(/[&<>"']/g, (c) => `&#${c.charCodeAt(0)};`);
const valid = (s) => s?.id && (s.name || s.nameAr);

export const sitemap = (salons) => {
  const paths = ['/', '/salons', '/terms', '/privacy', ...salons.filter(valid).map(salonPath)];
  const urls = [...new Set(paths)].map((p) => `<url><loc>${esc(SITE + p)}</loc></url>`).join('');
  return `<?xml version="1.0" encoding="UTF-8"?><urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">${urls}</urlset>`;
};

export const renderSalon = (template, s, nearby = [], services = []) => {
  const title = esc(salonTitle(s));
  const desc = esc(salonDescription(s));
  const url = esc(SITE + salonPath(s));
  const meta = (attr, key, value) => `<meta ${attr}="${key}" content="${value}" data-rh="true">`;
  const head = [
    meta('name', 'description', desc), `<link rel="canonical" href="${url}" data-rh="true">`,
    meta('property', 'og:title', title), meta('property', 'og:description', desc), meta('property', 'og:url', url),
    meta('name', 'twitter:card', 'summary'), meta('name', 'twitter:title', title), meta('name', 'twitter:description', desc),
    `<script type="application/ld+json" data-rh="true">${JSON.stringify(salonSchema(s)).replace(/</g, '\\u003c')}</script>`,
  ].join('');
  const body = `<main><h1>${esc(s.name || s.nameAr)}</h1><p>${esc(salonIntro(s))}</p>`
    + (s.nameAr ? `<p lang="ar" dir="rtl">${esc(salonIntro(s, 'ar'))}</p>` : '')
    + (s.openingHours ? `<h2>Opening hours</h2><ul>${s.openingHours.split(';').map((h) => `<li>${esc(h.trim())}</li>`).join('')}</ul>` : '')
    + (services.length ? `<h2>Services and prices</h2><ul>${services.map((v) => `<li>${esc(v.name || v.nameAr)}: ${Number(v.price).toFixed(3)} OMR</li>`).join('')}</ul>` : '')
    + (s.lat != null && s.lng != null ? `<a href="https://www.google.com/maps/dir/?api=1&amp;destination=${Number(s.lat)},${Number(s.lng)}">Directions</a> ` : '')
    + (nearby.length ? `<h2>Nearby salons</h2><ul>${nearby.map((n) => `<li><a href="${esc(salonPath(n))}">${esc(n.name || n.nameAr)}</a></li>`).join('')}</ul>` : '')
    + '<a href="/salons">All salons</a></main>';
  // Replacer functions keep "$" in salon data literal.
  return template
    .replace(/<title>.*?<\/title>/s, () => `<title>${title}</title>`)
    .replace('</head>', () => `${head}</head>`)
    .replace('<div id="root"></div>', () => `<div id="root">${body}</div>`);
};

export const createServer = ({ template, api }) => {
  // The full list is reused for five minutes so each salon page does not download it again.
  let cache = { until: 0, salons: [] };
  const allSalons = async () => {
    if (Date.now() < cache.until) return cache.salons;
    const r = await fetch(`${api}/publicSalons`, { signal: AbortSignal.timeout(10000) });
    if (!r.ok) throw new Error(`API ${r.status}`);
    cache = { salons: await r.json(), until: Date.now() + 300000 };
    return cache.salons;
  };

  const servicesOf = async (salon) => {
    if (!salon.isActive || !salon.salonId) return [];
    try {
      const r = await fetch(`${api}/catalog/salons/${salon.salonId}/booking-options`, { signal: AbortSignal.timeout(5000) });
      return r.ok ? (await r.json()).services || [] : [];
    } catch {
      return []; // the page is still useful without prices
    }
  };

  return http.createServer(async (req, res) => {
  const send = (status, type, body, headers = {}) => {
    res.writeHead(status, { 'Content-Type': `${type}; charset=utf-8`, 'Cache-Control': 'no-cache', ...headers });
    res.end(body);
  };
  const shell = (status) => send(status, 'text/html', status === 404
    ? template.replace('</head>', '<meta name="robots" content="noindex" data-rh="true"></head>')
    : template);
  try {
    const { pathname, search } = new URL(req.url, SITE);
    if (pathname === '/sitemap.xml') return send(200, 'application/xml', sitemap(await allSalons()));
    const id = pathname.match(/^\/salons\/[^/]+\/[^/]*?([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})\/?$/i)?.[1];
    if (!id) return shell(404);
    const r = await fetch(`${api}/publicSalons/${id}`, { signal: AbortSignal.timeout(5000) });
    if (r.status === 404) return shell(404);
    if (!r.ok) throw new Error(`API ${r.status}`);
    const salon = await r.json();
    if (!valid(salon)) return shell(404);
    if (pathname !== salonPath(salon)) return send(301, 'text/html', '', { Location: salonPath(salon) + search });
    // A page without neighbour links is better than no page.
    const nearby = nearbySalons(salon, await allSalons().catch(() => []));
    return send(200, 'text/html', renderSalon(template, salon, nearby, await servicesOf(salon)));
  } catch (error) {
    console.error(error.message);
    return shell(503); // temporary: crawlers retry, visitors still get the app
  }
  });
};

if (import.meta.url === pathToFileURL(process.argv[1] || '').href) {
  createServer({
    template: readFileSync(process.env.TEMPLATE || 'dist/index.html', 'utf8'),
    api: process.env.API_URL || 'http://api:8080/api',
  }).listen(Number(process.env.PORT) || 3000);
}
