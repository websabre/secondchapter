// Checks the built site (run `npm run build` first). Uses only Node's built-in test runner.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, existsSync } from 'node:fs';

const read = (p) => readFileSync(new URL(`../dist/${p}`, import.meta.url), 'utf8');
const html = read('index.html');
const consent = JSON.parse(readFileSync(new URL('../../../packages/contracts/consent/waitlist.v1.json', import.meta.url), 'utf8'));
const decode = (s) => s.replace(/&#39;/g, "'").replace(/&quot;/g, '"').replace(/&amp;/g, '&');

test('one page with every M1 section', () => {
  for (const id of ['hero', 'problem', 'how', 'charter', 'privacy', 'faq', 'waitlist', 'app-badge']) {
    assert.match(html, new RegExp(`id="${id}"`), `missing section #${id}`);
  }
  const charter = html.slice(html.indexOf('id="charter"'), html.indexOf('id="faq"'));
  assert.equal((charter.match(/<li\b/g) ?? []).length, 10, 'ten charter promises');
  assert.match(html, /href="\/privacy"/, 'footer links the privacy policy');
});

test('every translated string renders in English and Telugu', () => {
  const en = html.match(/data-t="en"/g)?.length ?? 0;
  const te = html.match(/data-t="te"/g)?.length ?? 0;
  assert.ok(en > 40, `expected many English strings, got ${en}`);
  assert.equal(te, en, 'Telugu and English string counts differ');
  assert.match(html, /lang="te"[^>]*>[^<]*[ఀ-౿]/, 'Telugu script present');
});

test('consent wording on the form is exactly the shared contract text', () => {
  const text = decode(html);
  assert.ok(text.includes(consent.text.en), 'English consent text differs from packages/contracts');
  assert.ok(text.includes(consent.text.te), 'Telugu consent text differs from packages/contracts');
  assert.match(html, new RegExp(`data-consent-version="${consent.version}"`));
});

test('form fields have labels and a captcha widget', () => {
  for (const id of ['wl-name', 'wl-phone', 'wl-city']) {
    assert.match(html, new RegExp(`<label for="${id}"`), `label for ${id}`);
  }
  assert.match(html, /id="wl-consent"[^>]*type="checkbox"/);
  assert.match(html, /class="cf-turnstile" data-sitekey="[^"]+"/);
  assert.match(html, /role="status" aria-live="polite"/);
});

test('share card meta for WhatsApp uses absolute URLs', () => {
  assert.match(html, /<meta property="og:image" content="https?:\/\/[^"]+\/og\.png"/);
  assert.match(html, /<meta property="og:image:width" content="1200"/);
  assert.match(html, /href="https:\/\/wa\.me\/\?text=/);
  assert.ok(existsSync(new URL('../dist/og.png', import.meta.url)));
});

test('Turnstile is not loaded with the first screen (lazy-loaded by waitlist.js)', () => {
  assert.doesNotMatch(html, /<script[^>]+challenges\.cloudflare\.com/);
  assert.match(readFileSync(new URL('../public/waitlist.js', import.meta.url), 'utf8'), /turnstile\/v0\/api\.js/);
});

test('language toggle has an accessible label', () => {
  assert.match(html, /id="lang-toggle"[^>]*aria-label="Read this page in Telugu"/s);
});

test('no inline executable scripts; third-party scripts only from Cloudflare', () => {
  const inline = [...html.matchAll(/<script(?![^>]*\bsrc=)[^>]*>/g)].filter((m) => !/type="application\/(ld\+)?json"/.test(m[0]));
  assert.equal(inline.length, 0, 'inline <script> would need unsafe-inline in the CSP');
  const external = [...html.matchAll(/<script[^>]+src="(https?:\/\/[^"]+)"/g)].map((m) => new URL(m[1]).host);
  for (const host of external) {
    assert.ok(['challenges.cloudflare.com', 'static.cloudflareinsights.com'].includes(host), `unexpected script host ${host}`);
  }
  assert.doesNotMatch(html, /<link[^>]+rel="stylesheet"[^>]+href="https?:\/\//, "external stylesheet");
});

test('Cloudflare headers: strict CSP that allows only Turnstile and the API', () => {
  const headers = read('_headers');
  assert.match(headers, /script-src 'self' https:\/\/challenges\.cloudflare\.com/);
  assert.match(headers, /frame-src https:\/\/challenges\.cloudflare\.com/);
  assert.match(headers, /connect-src 'self' https?:\/\/[^\s;]+/);
  assert.match(headers, /frame-ancestors 'none'/);
  assert.doesNotMatch(headers, /unsafe-inline|unsafe-eval/);
});

test('privacy page exists and is clearly marked as a draft', () => {
  const privacy = read('privacy/index.html');
  assert.match(privacy, /Draft for review/);
});

test('privacy page states the decided app facts', () => {
  const privacy = read('privacy/index.html');
  assert.match(privacy, /delete the document as soon as they decide/);
  assert.match(privacy, /record of that payment/);
  assert.match(privacy, /European Union/);
  assert.match(privacy, /internal moderation notes/);
});

// Slice W (docs/ui/screens/W-promo-site.md): the app's design system on the web.
const css = readFileSync(new URL(`../dist/${html.match(/href="\/(_astro\/[^"]+\.css)"/)[1]}`, import.meta.url), 'utf8');

test('uses the app tokens; the old brown palette is gone', () => {
  assert.match(css, /--color-primary:\s*#0e5e5a/i);
  assert.match(css, /--color-accent:\s*#8f5400/i);
  for (const old of ['#8a3b12', '#fffaf5', '#d9cfc6']) {
    assert.ok(!html.includes(old) && !css.toLowerCase().includes(old), `old colour ${old} still used`);
  }
  assert.match(read('favicon.svg'), /#0e5e5a/);
});

test('the Reveal Ladder shows four rungs and the consent rule', () => {
  const ladder = html.slice(html.indexOf('id="ladder"'), html.indexOf('</ol>', html.indexOf('id="ladder"')));
  assert.equal((ladder.match(/<li\b/g) ?? []).length, 4);
  assert.match(html, /Each step opens only when you both say yes/);
});

test('city options carry both languages for the switch; the list shows one at a time', () => {
  const options = [...html.matchAll(/<option[^>]*>/g)].map((m) => m[0]);
  assert.equal(options.length, 4);
  for (const o of options) assert.match(o, /data-en="[^"]+" data-te="[^"]+"/);
  assert.doesNotMatch(html, /Choose your city \/ /, 'no more "English / Telugu" option text');
  assert.match(readFileSync(new URL('../public/lang-toggle.js', import.meta.url), 'utf8'), /option\[data-en\]/);
});

test('no inline style attributes (the CSP has no unsafe-inline for styles)', () => {
  assert.doesNotMatch(html, /\sstyle="/);
});

test('every icon is hidden from screen readers', () => {
  const svgs = [...html.matchAll(/<svg\b[^>]*>/g)].map((m) => m[0]);
  assert.ok(svgs.length > 20);
  for (const svg of svgs) assert.match(svg, /aria-hidden="true"/);
});

test('step titles carry no number; the number is a separate marker', () => {
  assert.doesNotMatch(html, /data-t="en">\d\. /);
});

test('form errors are a banner with a state, and the script marks the field at fault', () => {
  assert.match(html, /id="wl-status-box" class="status-box[^"]*" data-state=""/);
  const script = readFileSync(new URL('../public/waitlist.js', import.meta.url), 'utf8');
  assert.match(script, /aria-invalid/);
  assert.doesNotMatch(script, /text-red-700/, 'no Tailwind class from a file Tailwind does not scan');
});

test('link colour is a base style, so button-styled links keep their own text colour', () => {
  const rule = css.indexOf('a{color:var(--color-primary)}');
  const base = css.indexOf('@layer base{');
  const components = css.indexOf('@layer components');
  assert.ok(base >= 0 && rule > base && rule < components, 'the link colour must sit inside @layer base');
});
