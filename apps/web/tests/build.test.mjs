// Checks the built site (run `npm run build` first). Uses only Node's built-in test runner.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, existsSync } from 'node:fs';

const html = readFileSync(new URL('../dist/index.html', import.meta.url), 'utf8');

test('page is a single static index.html', () => {
  assert.ok(existsSync(new URL('../dist/index.html', import.meta.url)));
});

test('every translated string renders in English and Telugu', () => {
  const en = html.match(/data-t="en"/g)?.length ?? 0;
  const te = html.match(/data-t="te"/g)?.length ?? 0;
  assert.ok(en > 10, `expected many English strings, got ${en}`);
  assert.equal(te, en, 'Telugu and English string counts differ');
  assert.match(html, /lang="te"[^>]*>[^<]*[ఀ-౿]/, 'Telugu script present');
});

test('language toggle has an accessible label', () => {
  assert.match(html, /id="lang-toggle"[^>]*aria-label="Read this page in Telugu"/s);
});

test('no inline scripts, no third-party origins', () => {
  const inline = [...html.matchAll(/<script(?![^>]*\bsrc=)[^>]*>/g)].filter((m) => !/type="application\/ld\+json"/.test(m[0]));
  assert.equal(inline.length, 0, 'inline <script> would need unsafe-inline in the CSP');
  assert.doesNotMatch(html, /<(script|link)[^>]+(src|href)="https?:\/\//, 'external script or stylesheet');
});

test('Cloudflare headers ship a strict CSP', () => {
  const headers = readFileSync(new URL('../dist/_headers', import.meta.url), 'utf8');
  assert.match(headers, /Content-Security-Policy: default-src 'self'; script-src 'self';/);
  assert.match(headers, /frame-ancestors 'none'/);
});
