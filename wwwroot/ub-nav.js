// Ctrl+K (or Cmd+K) focuses the global menu search in the top bar.
document.addEventListener('keydown', function (e) {
    if ((e.ctrlKey || e.metaKey) && (e.key === 'k' || e.key === 'K')) {
        var el = document.getElementById('ub-global-search');
        if (el) {
            e.preventDefault();
            el.focus();
            el.select();
        }
    }
});

// Opens the native date picker of a hidden <input type="date"> (used by DateInput).
window.ubShowPicker = function (el) {
    if (!el) return;
    try { if (el.showPicker) { el.showPicker(); return; } } catch (e) { /* fall through */ }
    el.focus(); el.click();
};
