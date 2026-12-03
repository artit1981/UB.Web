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

// Per-user favourites / recent menus, stored in the browser.
window.ubNav = {
    load: function (key) {
        try { return window.localStorage.getItem(key); } catch (e) { return null; }
    },
    save: function (key, value) {
        try { window.localStorage.setItem(key, value); } catch (e) { /* storage full / disabled */ }
    }
};
