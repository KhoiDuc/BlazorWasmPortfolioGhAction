// Run: node tests/version-check.test.js
// Harness for wwwroot/js/version-check.js: stubs fetch / sessionStorage / DOM, then asserts the reload rules.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');

const src = fs.readFileSync(path.join(__dirname, '..', 'wwwroot', 'js', 'version-check.js'), 'utf8');

function boot(latest) {
    const store = {};
    let fetches = 0;
    const el = { textContent: '' };
    const ctx = {
        fetch: () => Promise.resolve({ ok: true, json: () => Promise.resolve({ sha: latest[fetches++] ?? null }) }),
        sessionStorage: { getItem: k => store[k] ?? null, setItem: (k, v) => { store[k] = v; } },
        document: { hidden: false, getElementById: () => el, addEventListener: (_, h) => { ctx.show = () => { ctx.document.hidden = false; h(); }; } },
        location: { reload: () => { ctx.reloaded = true; } },
        Date, Promise,
    };
    vm.runInNewContext(src, ctx);
    return { ctx, el, store, flush: () => new Promise(r => setTimeout(r, 0)) };
}

(async () => {
    // Footer shows the first 7 chars of the running sha.
    let t = boot(['aaa1111222']);
    await t.flush();
    assert.equal(t.el.textContent, 'aaa1111');
    console.log('ok footer sha');

    // Same sha again: no reload.
    t = boot(['aaa1111222', 'aaa1111222']);
    await t.flush();
    t.ctx.show();
    await t.flush();
    assert.equal(t.ctx.reloaded, undefined);
    console.log('ok same sha no reload');

    // Different sha: reload, and stamp sessionStorage.
    t = boot(['aaa1111222', 'bbb2222333', 'bbb2222333', 'bbb2222333']);
    await t.flush();
    t.ctx.show();
    await t.flush();
    assert.equal(t.ctx.reloaded, true);
    assert.ok(Number(t.store['version-reload-at']) > 0);
    console.log('ok new sha reloads');

    // Within the 10 min block: no second reload.
    t.ctx.reloaded = false;
    t.ctx.show();
    await t.flush();
    assert.equal(t.ctx.reloaded, false);
    console.log('ok reload blocked for 10 min');

    // Block expired: reloads again.
    t.store['version-reload-at'] = String(Date.now() - 11 * 60 * 1000);
    t.ctx.show();
    await t.flush();
    assert.equal(t.ctx.reloaded, true);
    console.log('ok reload allowed after 10 min');

    // Hidden tab never reloads (no visibilitychange fired while hidden).
    t = boot(['aaa1111222', 'bbb2222333']);
    await t.flush();
    assert.equal(t.ctx.reloaded, undefined);
    console.log('ok hidden tab untouched');

    // Server returns garbage (404 / bad json): nothing happens.
    t = boot([undefined]);
    await t.flush();
    assert.equal(t.el.textContent, '');
    t.ctx.show();
    await t.flush();
    assert.equal(t.ctx.reloaded, undefined);
    console.log('ok missing version is ignored');
})();
