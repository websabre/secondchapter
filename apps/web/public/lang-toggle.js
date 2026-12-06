// Telugu/English toggle. Remembers the choice on this device only (no cookies, no tracking).
(function () {
  var button = document.getElementById('lang-toggle');
  if (!button) return;

  function apply(lang) {
    var root = document.documentElement;
    root.lang = lang;
    root.dataset.lang = lang;
    button.setAttribute('aria-label', button.dataset['label' + (lang === 'te' ? 'Te' : 'En')]);
    // <option> can hold only text, so options carry both languages as data attributes (slice W).
    var options = document.querySelectorAll('option[data-en]');
    for (var i = 0; i < options.length; i++) {
      options[i].textContent = options[i].dataset[lang === 'te' ? 'te' : 'en'];
    }
    try {
      localStorage.setItem('sc-lang', lang);
    } catch (e) {
      /* storage blocked: choice lasts for this page view */
    }
  }

  apply(document.documentElement.dataset.lang === 'te' ? 'te' : 'en');
  button.addEventListener('click', function () {
    apply(document.documentElement.dataset.lang === 'te' ? 'en' : 'te');
  });
})();
