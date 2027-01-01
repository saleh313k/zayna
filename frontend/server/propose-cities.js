// Read-only: proposes a city from each address and writes files for review. Changes nothing.
import { writeFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';

const CITIES = [
  ['Muscat', 'مسقط', ['muscat', 'مسقط', 'seeb', 'sib', 'السيب', 'bawshar', 'bousher', 'بوشر', 'muttrah', 'mutrah', 'مطرح']],
  ['Sohar', 'صحار', ['sohar', 'صحار']],
  ['Salalah', 'صلالة', ['salalah', 'صلالة']],
  ['Nizwa', 'نزوى', ['nizwa', 'نزوى']],
  ['Sur', 'صور', ['sur', 'صور']],
  ['Barka', 'بركاء', ['barka', 'بركاء']],
];

// Reads from the end of the address; street names are skipped so "Sohar St" is not a city.
export const cityFromAddress = (address = '') => {
  for (const part of address.split(/[,،]/).reverse()) {
    const words = part.toLowerCase().replace(/\d+/g, ' ').trim().split(/\s+/);
    if (words.some((w) => ['st', 'street', 'road', 'way', 'شارع'].includes(w))) continue;
    const hit = CITIES.find(([name, , aliases]) => (name === 'Muscat' ? words.some((w) => aliases.includes(w)) : aliases.includes(words.join(' '))));
    if (hit) return { city: hit[0], cityAr: hit[1] };
  }
  return null;
};

if (import.meta.url === pathToFileURL(process.argv[1] || '').href) {
  const api = process.env.API_URL || 'http://localhost:5000/api';
  const salons = (await (await fetch(`${api}/publicSalons`)).json()).filter((s) => !s.city);
  const rows = salons.map((s) => ({ ...s, ...cityFromAddress(s.address || '') , found: cityFromAddress(s.address || '') }));
  const cell = (v) => `"${String(v ?? '').replace(/"/g, '""').replace(/^[=+@-]/, "'$&")}"`;
  const csv = rows.map((r) => [r.id, r.name, r.address, r.found?.city].map(cell).join(','));
  const sql = rows.filter((r) => r.found && /^[0-9a-f-]{36}$/i.test(r.id))
    .map((r) => `UPDATE PublicSalons SET City = N'${r.found.city}', CityAr = N'${r.found.cityAr}' WHERE Id = '${r.id}' AND ISNULL(City, '') = '';`);
  writeFileSync('city-proposals.csv', `\ufeffid,name,address,proposedCity\n${csv.join('\n')}\n`);
  writeFileSync('city-proposals.sql', `\ufeff-- Review city-proposals.csv and back up the database before running.\nBEGIN TRANSACTION;\n${sql.join('\n')}\nCOMMIT;\n`);
  const totals = rows.reduce((t, r) => ({ ...t, [r.found?.city || 'blank']: (t[r.found?.city || 'blank'] || 0) + 1 }), {});
  console.log(totals);
}
