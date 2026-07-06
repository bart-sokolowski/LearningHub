// Theme handling — loaded in <head> so the attribute is set before first paint
(function () {
    var saved = null;
    try { saved = localStorage.getItem('theme'); } catch (e) { /* private mode */ }
    document.documentElement.setAttribute('data-theme', saved === 'dark' ? 'dark' : 'light');
})();

window.toggleTheme = function () {
    var current = document.documentElement.getAttribute('data-theme');
    var next = current === 'dark' ? 'light' : 'dark';
    document.documentElement.setAttribute('data-theme', next);
    try { localStorage.setItem('theme', next); } catch (e) { /* private mode */ }
    return next;
};

window.getTheme = function () {
    return document.documentElement.getAttribute('data-theme') || 'light';
};
