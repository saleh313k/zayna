// Static contract check: every HTTP call in src/services must match a route declared by a backend controller.
// It checks method + path only (not request bodies) and does not replace testing against a running API.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { readFileSync, readdirSync } from 'node:fs';

const dir = (p) => new URL(p, import.meta.url).pathname;
const services = dir('../src/services/');

// BACKEND_REF=origin/agent/backend checks against another branch's controllers without merging it.
const ref = process.env.BACKEND_REF;
const CONTROLLERS = 'backend/ZAYNA.API/Controllers/';
const git = (...args) => execFileSync('git', args, { cwd: dir('../../'), encoding: 'utf8' });
const files = ref
  ? git('ls-tree', '--name-only', ref, CONTROLLERS).split('\n').filter(Boolean).map((f) => f.slice(CONTROLLERS.length))
  : readdirSync(dir(`../../${CONTROLLERS}`));
const sourceOf = (file) => (ref ? git('show', `${ref}:${CONTROLLERS}${file}`) : readFileSync(dir(`../../${CONTROLLERS}${file}`), 'utf8'));

const norm = (p) => `/${p}`.toLowerCase().replace(/\/+/g, '/').replace(/(.)\/$/, '$1');
const routes = files.flatMap((file) =>
  // One file may declare several controllers, each with its own [Route].
  sourceOf(file).split(/(?=\[Route\(")/).flatMap((source) => {
    const name = file.replace('Controller.cs', '');
    const base = (source.match(/\[Route\("([^"]+)"\)\]/)?.[1] || '').replace('[controller]', name).replace(/^api(\/|$)/, '');
    return [...source.matchAll(/\[Http(Get|Post|Put|Delete)(?:\("([^"]*)")?/g)].map(([, method, sub = '']) => ({
      method: method.toLowerCase(),
      pattern: new RegExp(`^${norm(`${base}/${sub}`).replace(/\{[^}]+\}/g, '[^/]+')}$`),
    }));
  }));

const calls = readdirSync(services).flatMap((file) =>
  [...readFileSync(services + file, 'utf8').matchAll(/api\.(get|post|put|delete)\(\s*(['"`])(.*?)\2/g)]
    .map(([, method, , path]) => ({ file, method, path: norm(path.replace(/\$\{[^}]+\}/g, 'x')) })));

// Called by the frontend but not in THIS branch's backend. Keep the list short and explain each entry.
const AWAITING = new Set(ref ? [] : [
  // On agent/backend, not yet merged into this branch.
  'get /booking/x/reschedule-slots', 'put /booking/x/reschedule',
  'get /publicsalons/x/claim-status', 'post /publicsalons/x/claims', 'get /claims/mine', 'post /claims/x/cancel',
  'get /admin/claims', 'get /admin/claims/x', 'post /admin/claims/x/verify', 'post /admin/claims/x/approve', 'post /admin/claims/x/reject',
]);

test('every service call matches a backend route', () => {
  assert.ok(routes.length > 40 && calls.length > 30, `parsed ${routes.length} routes, ${calls.length} calls`);
  const missing = calls.filter((c) => !AWAITING.has(`${c.method} ${c.path}`) && !routes.some((r) => r.method === c.method && r.pattern.test(c.path)));
  assert.deepEqual(missing.map((c) => `${c.file}: ${c.method.toUpperCase()} ${c.path}`), []);
});
