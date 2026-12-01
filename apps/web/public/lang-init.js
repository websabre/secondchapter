// Runs before first paint: pick the saved language, else Telugu if the browser prefers it.
(function () {
  var supported = ['en', 'te'];
  var lang = 'en';
  try {
    var saved = localStorage.getItem('sc-lang');
    if (supported.indexOf(saved) >= 0) {
      lang = saved;
    } else if ((navigator.language || '').toLowerCase().indexOf('te') === 0) {
      lang = 'te';
    }
  } catch (e) {
    /* storage blocked: keep English */
  }
  document.documentElement.lang = lang;
  document.documentElement.dataset.lang = lang;
})();
