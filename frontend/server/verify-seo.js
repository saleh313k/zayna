// Read-only check of the SEO service against a real API. Usage: node server/verify-seo.js
const api = process.env.API_URL || 'http://localhost:5000/api';
const seo = process.env.SEO_URL || 'http://localhost:3001';
const get = (url) => fetch(url, { redirect: 'manual' });
const salons = await (await get(`${api}/publicSalons`)).json();
const xml = await (await get(`${seo}/sitemap.xml`)).text();
const paths = [...xml.matchAll(/<loc>https:\/\/zayna\.me(\/salons\/[^<]+\/[^<]+)<\/loc>/g)].map((m) => m[1]);
const failures = [];
for (const path of paths) {
  const res = await get(seo + path);
  const html = await res.text();
  if (res.status !== 200 || !html.includes(`href="https://zayna.me${path}"`) || !html.includes('<h1>')) failures.push(`${res.status} ${path}`);
}
const missing = await get(`${seo}/salons/x/x-00000000-0000-0000-0000-000000000000`);
const moved = paths[0] ? await get(`${seo}/salons/old/old-${paths[0].slice(-36)}`) : null;
const count = (key) => salons.filter((s) => !s?.[key]).length;
console.log({ apiRecords: salons.length, sitemapSalons: paths.length, pageFailures: failures.length, examples: failures.slice(0, 5),
  unknownSalonStatus: missing.status, oldUrlStatus: moved?.status,
  without: { name: count('name'), city: count('city'), address: count('address'), openingHours: count('openingHours') } });
process.exit(failures.length || missing.status !== 404 || !paths.length ? 1 : 0);
