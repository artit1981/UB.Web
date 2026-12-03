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
