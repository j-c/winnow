// A live update redraws a gist while its owner may be writing a reason. Keep what is not saved yet, and the focus and cursor: on a phone the
// keyboard would close in the middle of a sentence. (hx-preserve is no help here: when an update and the answer to a tap arrive together, it
// moves the field into the one that is not shown.)
(function () {
  var kept = [];
  document.body.addEventListener('htmx:sseBeforeMessage', function () {
    kept = Array.prototype.map.call(document.querySelectorAll('textarea[id]'), function (field) {
      return {
        id: field.id, value: field.value, changed: field.value !== field.defaultValue,
        focused: field === document.activeElement, start: field.selectionStart, end: field.selectionEnd
      };
    });
  });
  document.body.addEventListener('htmx:sseMessage', function () {
    kept.forEach(function (old) {
      var field = document.getElementById(old.id);
      if (!field) { return; }
      if (old.changed) {
        field.value = old.value;
        saveWhenLeft(field);
      }
      if (old.focused && document.activeElement !== field) {
        field.focus({ preventScroll: true });
        field.setSelectionRange(old.start, old.end);
      }
    });
    kept = [];
  });

  // Browsers report a change only for what was typed since the field got the focus, not for text that a script put back. Without this, words
  // that were finished before the update would stay on the screen and never be saved.
  function saveWhenLeft(field) {
    var reported = false;
    field.addEventListener('change', function () { reported = true; });
    field.addEventListener('blur', function () {
      if (!reported && field.isConnected) { field.dispatchEvent(new Event('change', { bubbles: true })); }
    }, { once: true });
  }
})();
