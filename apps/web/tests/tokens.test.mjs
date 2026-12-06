// Slice W: every text and background pair the site uses meets WCAG AA (the same pairs as the app's tokens_test).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

const css = readFileSync(new URL('../src/styles/global.css', import.meta.url), 'utf8');
const token = (name) => {
  const m = css.match(new RegExp(`--color-${name}:\\s*(#[0-9a-fA-F]{6})`));
  assert.ok(m, `token ${name} missing`);
  return m[1];
};
const lum = (hex) => {
  const [r, g, b] = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255).map((c) => (c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
};
const ratio = (a, b) => {
  const [hi, lo] = [lum(a), lum(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
};

// [text, background, minimum]: body text 4.5:1; input borders 3:1.
const pairs = [
  ['ink', 'bg', 4.5], ['ink', 'surface', 4.5], ['ink', 'muted', 4.5],
  ['ink-muted', 'bg', 4.5], ['ink-muted', 'surface', 4.5], ['ink-muted', 'muted', 4.5],
  ['on-primary', 'primary', 4.5], ['primary', 'bg', 4.5], ['primary', 'surface', 4.5], ['primary', 'muted', 4.5],
  ['primary', 'primary-container', 4.5], ['ink', 'primary-container', 4.5],
  ['on-primary-container', 'primary-container', 4.5], ['on-accent-container', 'accent-container', 4.5],
  ['error', 'surface', 4.5], ['error', 'muted', 4.5], ['on-error-container', 'error-container', 4.5],
  ['on-success-container', 'success-container', 4.5], ['outline', 'surface', 3],
];

for (const [fg, bg, min] of pairs) {
  test(`${fg} on ${bg} is at least ${min}:1`, () => {
    const r = ratio(token(fg), token(bg));
    assert.ok(r >= min, `${fg} on ${bg} is ${r.toFixed(2)}:1`);
  });
}
