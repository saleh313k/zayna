// Static contract check: every HTTP call in src/services must match a route declared by a backend controller.
// It checks method + path only (not request bodies) and does not replace testing against a running API.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, readdirSync } from 'node:fs';

const dir = (p) => new URL(p, import.meta.url).pathname;
const controllers = dir('../../backend/ZAYNA.API/Controllers/');
const services = dir('../src/services/');

const norm = (p) => `/${p}`.toLowerCase().replace(/\/+/g, '/').replace(/(.)\/$/, '$1');
const routes = readdirSync(controllers).flatMap((file) => {
  const source = readFileSync(controllers + file, 'utf8');
  const name = file.replace('Controller.cs', '');
  const base = (source.match(/\[Route\("([^"]+)"\)\]/)?.[1] || '').replace('[controller]', name).replace(/^api\//, '');
  return [...source.matchAll(/\[Http(Get|Post|Put|Delete)(?:\("([^"]*)")?/g)].map(([, method, sub = '']) => ({
    method: method.toLowerCase(),
    pattern: new RegExp(`^${norm(`${base}/${sub}`).replace(/\{[^}]+\}/g, '[^/]+')}$`),
  }));
});

const calls = readdirSync(services).flatMap((file) =>
  [...readFileSync(services + file, 'utf8').matchAll(/api\.(get|post|put|delete)\(\s*(['"`])(.*?)\2/g)]
    .map(([, method, , path]) => ({ file, method, path: norm(path.replace(/\$\{[^}]+\}/g, 'x')) })));

// Called by the frontend but not in THIS branch's backend. Keep the list short and explain each entry.
const AWAITING = new Set([
  // On agent/backend, not yet merged here.
  'get /booking/x/reschedule-slots', 'put /booking/x/reschedule',
  // Proposed in BACKEND_REQUESTS.md; the backend has not built them. The UI handles their absence.
  'get /salon-claims/mine', 'post /salon-claims', 'get /admin/salon-claims',
  'post /admin/salon-claims/x/approve', 'post /admin/salon-claims/x/reject',
]);

test('every service call matches a backend route', () => {
  assert.ok(routes.length > 40 && calls.length > 30, `parsed ${routes.length} routes, ${calls.length} calls`);
  const missing = calls.filter((c) => !AWAITING.has(`${c.method} ${c.path}`) && !routes.some((r) => r.method === c.method && r.pattern.test(c.path)));
  assert.deepEqual(missing.map((c) => `${c.file}: ${c.method.toUpperCase()} ${c.path}`), []);
});
