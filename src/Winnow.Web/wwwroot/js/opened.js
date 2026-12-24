// Opening a video from Winnow marks it as watched (spec 003, FR-005). The link stays a plain link to the video, so a phone still opens it in
// its app; this only reports the click. keepalive lets the report finish when the page goes to the background.
(function () {
  function report(event) {
    var link = event.target.closest && event.target.closest('a[data-opens]');
    if (!link || (event.type === 'auxclick' && event.button !== 1)) { return; }
    var id = link.dataset.opens;
    var token = document.querySelector('meta[name="csrf-token"]');
    fetch('/items/' + encodeURIComponent(id) + '/watched', {
      method: 'POST',
      keepalive: true,
      credentials: 'same-origin',
      headers: { 'HX-Request': 'true', 'RequestVerificationToken': token ? token.content : '' },
      body: new URLSearchParams({ watched: 'true' })
    }).then(function (response) {
      if (!response.ok) { return; }
      document.querySelectorAll('input[data-watched="' + id + '"]').forEach(function (box) { box.checked = true; });
    }).catch(function () { /* the owner can still set the mark by hand */ });
  }
  document.addEventListener('click', report);
  document.addEventListener('auxclick', report);
})();
