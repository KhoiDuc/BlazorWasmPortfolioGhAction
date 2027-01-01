// Detect a newer deploy (wwwroot/version.json, written by CI) and reload.
// Checked when the tab becomes visible again, not on a timer, so a reload
// never interrupts someone mid-task. sessionStorage blocks a second reload
// for 10 minutes: GitHub Pages caches up to 600s, so an eager reload can
// still fetch the old files and would otherwise loop.
// ponytail: visibilitychange + visibility only; add a timer or a "new version" toast if users keep the tab focused for hours.
(function () {
    var FILE = 'version.json', RELOAD_BLOCK_MS = 10 * 60 * 1000, STORE_KEY = 'version-reload-at';
    var running = null, checking = false;

    function readVersion() {
        return fetch(FILE, { cache: 'no-store' })
            .then(function (r) { return r.ok ? r.json() : null; })
            .then(function (v) { return v && v.sha ? v.sha : null; })
            .catch(function () { return null; });
    }

    function lastReloadAt() {
        try { return Number(sessionStorage.getItem(STORE_KEY)) || 0; } catch (e) { return 0; }
    }

    function markReloaded() {
        try { sessionStorage.setItem(STORE_KEY, String(Date.now())); } catch (e) { }
    }

    function check() {
        if (checking) return;
        checking = true;
        readVersion().then(function (latest) {
            checking = false;
            if (!running || !latest || latest === running || Date.now() - lastReloadAt() < RELOAD_BLOCK_MS) return;
            markReloaded();
            location.reload();
        });
    }

    readVersion().then(function (sha) {
        running = sha;
        var el = document.getElementById('app-version');
        if (el && sha) el.textContent = sha.slice(0, 7);
    });

    document.addEventListener('visibilitychange', function () {
        if (!document.hidden) check();
    });
})();
