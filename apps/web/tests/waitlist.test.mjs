// Unit tests for the waitlist form helpers in public/waitlist.js (no browser needed).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import vm from 'node:vm';

const source = readFileSync(new URL('../public/waitlist.js', import.meta.url), 'utf8');
const sandbox = {};
vm.runInNewContext(source, { globalThis: sandbox });
const { buildPayload, validate, outcome } = sandbox.SCWaitlist;

const good = { name: ' Lakshmi ', phone: '98765 43210', city: 'hyderabad', consent: true };

test('builds the API payload', () => {
  const p = buildPayload(good, 'te', '1', 'tok');
  assert.deepEqual({ ...p }, {
    name: 'Lakshmi', phone: '98765 43210', city: 'hyderabad', language: 'te', consent: true, consentVersion: 1, captchaToken: 'tok',
  });
  assert.equal(buildPayload(good, 'fr', '1', '').language, 'en');
});

test('validates like the API', () => {
  const v = (over) => validate(buildPayload({ ...good, ...over }, 'en', '1', 't'));
  assert.equal(v({}), null);
  assert.equal(v({ name: '  ' }), 'invalid_name');
  assert.equal(v({ phone: '12345' }), 'invalid_phone');
  assert.equal(v({ phone: '5876543210' }), 'invalid_phone');
  assert.equal(v({ phone: '+91 98765-43210' }), null);
  assert.equal(v({ phone: '098765 43210' }), null);
  assert.equal(v({ city: '' }), 'invalid_city');
  assert.equal(v({ consent: false }), 'consent_required');
});

test('maps API responses to messages', () => {
  assert.equal(outcome(202, { status: 'received' }), 'done');
  assert.equal(outcome(400, { code: 'invalid_phone' }), 'invalid_phone');
  assert.equal(outcome(429, null), 'rate_limited');
  assert.equal(outcome(500, null), 'generic');
});
