// Guards bilingual support: every static t('key') exists in English AND Arabic.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';

const root = new URL('../src/', import.meta.url).pathname;
const flatten = (obj, prefix = '') =>
  Object.entries(obj).flatMap(([k, v]) =>
    v && typeof v === 'object' && !Array.isArray(v) ? flatten(v, `${prefix}${k}.`) : [`${prefix}${k}`]);
const keysOf = (lang) => new Set(flatten(JSON.parse(readFileSync(join(root, `i18n/${lang}.json`), 'utf8'))));

const used = new Set(
  readdirSync(root, { recursive: true })
    .filter((f) => /\.(jsx?|tsx?)$/.test(f))
    .flatMap((f) => [...readFileSync(join(root, f), 'utf8').matchAll(/(?<![\w.])t\(\s*(['"])([\w.-]+)\1/g)].map((m) => m[2])));

for (const lang of ['en', 'ar']) {
  test(`every used translation key exists in ${lang}.json`, () => {
    const keys = keysOf(lang);
    assert.deepEqual([...used].filter((k) => !keys.has(k)), []);
  });
}
