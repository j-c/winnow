// When the live stream drops, find out whether the session has ended: an htmx-style HEAD request gets
// 401 + HX-Redirect to the login page if so, and we follow it. Otherwise htmx's own reconnect carries on.
(function () {
  var checking = false;
  document.body.addEventListener('htmx:sseError', function () {
    if (checking) { return; }
    checking = true;
    fetch(location.pathname + location.search, { method: 'HEAD', headers: { 'HX-Request': 'true' }, credentials: 'same-origin' })
      .then(function (response) {
        var target = response.headers.get('HX-Redirect');
        if (response.status === 401 && target) { location.assign(target); }
      })
      .catch(function () { /* offline: htmx retries */ })
      .finally(function () { setTimeout(function () { checking = false; }, 5000); });
  });
})();
