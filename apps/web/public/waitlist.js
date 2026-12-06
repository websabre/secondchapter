// Waitlist form: posts JSON to the API with the Turnstile token. No cookies, no tracking.
// The pure helpers are exported for tests (tests/waitlist.test.mjs).
(function (root) {
  'use strict';

  /** Builds the request body the API expects. */
  function buildPayload(fields, lang, consentVersion, captchaToken) {
    return {
      name: (fields.name || '').trim(),
      phone: (fields.phone || '').trim(),
      city: fields.city || '',
      language: lang === 'te' ? 'te' : 'en',
      consent: fields.consent === true,
      consentVersion: Number(consentVersion),
      captchaToken: captchaToken || '',
    };
  }

  /** Quick checks before sending, mirroring the API so people get instant feedback. */
  function validate(payload) {
    if (!payload.name || payload.name.length > 80) return 'invalid_name';
    var digits = payload.phone.replace(/[\s\-().+]/g, '');
    if (digits.length === 12 && digits.indexOf('91') === 0) digits = digits.slice(2);
    else if (digits.length === 11 && digits[0] === '0') digits = digits.slice(1);
    if (!/^[6-9]\d{9}$/.test(digits)) return 'invalid_phone';
    if (!payload.city) return 'invalid_city';
    if (!payload.consent) return 'consent_required';
    return null;
  }

  /** Maps an API response to a message key. */
  function outcome(status, body) {
    if (status === 202) return 'done';
    if (body && typeof body.code === 'string') return body.code;
    if (status === 429) return 'rate_limited';
    return 'generic';
  }

  root.SCWaitlist = { buildPayload: buildPayload, validate: validate, outcome: outcome };

  if (typeof document === 'undefined') return; // loaded by tests

  var form = document.getElementById('waitlist-form');
  if (!form) return;
  var status = document.getElementById('wl-status');
  var submit = document.getElementById('wl-submit');
  var messages = JSON.parse(document.getElementById('wl-messages').textContent);
  var share = document.getElementById('share-whatsapp');

  // Turnstile is ~250 KB; load it only when the form is close to the screen or someone starts typing,
  // so it never slows the first screen on a 4G phone.
  var turnstileRequested = false;
  function loadTurnstile() {
    if (turnstileRequested) return;
    turnstileRequested = true;
    var s = document.createElement('script');
    s.src = 'https://challenges.cloudflare.com/turnstile/v0/api.js';
    s.async = true;
    document.head.appendChild(s);
  }
  form.addEventListener('focusin', loadTurnstile);
  if ('IntersectionObserver' in root) {
    new IntersectionObserver(function (entries, observer) {
      if (entries.some(function (e) { return e.isIntersecting; })) {
        loadTurnstile();
        observer.disconnect();
      }
    }, { rootMargin: '300px' }).observe(form);
  } else {
    loadTurnstile();
  }

  function lang() {
    return document.documentElement.dataset.lang === 'te' ? 'te' : 'en';
  }

  // Which field each validation problem belongs to: it is marked invalid and focused (slice W).
  var fieldFor = { invalid_name: 'wl-name', invalid_phone: 'wl-phone', invalid_city: 'wl-city', consent_required: 'wl-consent' };
  var box = document.getElementById('wl-status-box');

  function clearInvalid() {
    var marked = form.querySelectorAll('[aria-invalid="true"]');
    for (var i = 0; i < marked.length; i++) marked[i].removeAttribute('aria-invalid');
  }

  // state: 'error', 'done' or 'busy'; the banner's colour and icon follow it (global.css .status-box).
  function say(key, state) {
    var m = messages[lang()];
    status.textContent = m[key] || m.generic;
    if (box) box.dataset.state = state;
    clearInvalid();
    var id = state === 'error' && fieldFor[key];
    if (id) {
      var input = document.getElementById(id);
      input.setAttribute('aria-invalid', 'true');
      input.setAttribute('aria-errormessage', 'wl-status');
      input.focus();
    }
  }

  form.addEventListener('input', function (event) {
    if (event.target.getAttribute('aria-invalid') === 'true') event.target.removeAttribute('aria-invalid');
  });

  function syncShare() {
    if (share) share.href = share.dataset['href' + (lang() === 'te' ? 'Te' : 'En')];
  }
  syncShare();
  document.getElementById('lang-toggle').addEventListener('click', function () {
    setTimeout(syncShare, 0);
  });

  form.addEventListener('submit', function (event) {
    event.preventDefault();
    var tokenInput = form.querySelector('[name="cf-turnstile-response"]');
    var payload = buildPayload(
      {
        name: form.elements.name.value,
        phone: form.elements.phone.value,
        city: form.elements.city.value,
        consent: form.elements.consent.checked,
      },
      lang(),
      form.dataset.consentVersion,
      tokenInput ? tokenInput.value : ''
    );

    var problem = validate(payload);
    if (problem) {
      say(problem, 'error');
      return;
    }

    submit.disabled = true;
    say('sending', 'busy');
    fetch(form.dataset.api + '/v1/waitlist', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
    })
      .then(function (response) {
        return response
          .json()
          .catch(function () {
            return null;
          })
          .then(function (body) {
            return outcome(response.status, body);
          });
      })
      .catch(function () {
        return 'generic';
      })
      .then(function (key) {
        if (key === 'done') {
          form.reset();
          say('done', 'done');
        } else {
          say(key, 'error');
        }
        submit.disabled = false;
        if (root.turnstile && key !== 'done') root.turnstile.reset();
      });
  });
})(typeof window !== 'undefined' ? window : globalThis);
