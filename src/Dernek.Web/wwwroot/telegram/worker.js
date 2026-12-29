const shell = 'dernek-telegram-shell-v15';
const telegramSdk = 'https://telegram.org/js/telegram-web-app.js';
const files = ['/telegram/miniapp.html', '/telegram/field.js?v=15', '/telegram/miniapp.js?v=9', '/telegram/miniapp.css?v=10', '/_content/Dernek.Client/fonts/material-symbols-outlined-fallback.woff2'];
self.addEventListener('install', event => {
    event.waitUntil((async () => {
        const cache = await caches.open(shell);
        await cache.addAll(files.map(path => new Request(path, { cache: 'reload' })));
        // SDK erişilemiyorsa yerel uygulama dosyaları yine çevrimdışı açılabilsin.
        try { await cache.add(new Request(telegramSdk, { mode: 'cors', credentials: 'omit' })); } catch {}
        await self.skipWaiting();
    })());
});
self.addEventListener('activate', event => {
    event.waitUntil(caches.keys().then(keys => Promise.all(keys
        .filter(key => key.startsWith('dernek-telegram-shell-') && key !== shell)
        .map(key => caches.delete(key)))).then(() => self.clients.claim()));
});
self.addEventListener('fetch', event => {
    const url = new URL(event.request.url);
    if (event.request.method !== 'GET') return;
    if (url.href === telegramSdk && event.request.mode === 'cors') {
        event.respondWith((async () => {
            const cache = await caches.open(shell);
            try {
                const response = await fetch(event.request);
                if (!response.ok) return await cache.match(telegramSdk) || response;
                try { await cache.put(telegramSdk, response.clone()); } catch {}
                return response;
            } catch {
                return await cache.match(telegramSdk) || Response.error();
            }
        })());
        return;
    }
    if (url.origin !== self.location.origin) return;
    const navigation = event.request.mode === 'navigate' && /^\/telegram\/[a-z0-9-]+\/?$/i.test(url.pathname);
    const asset = files.find(path => path === url.pathname + url.search) ||
        (url.pathname === files[0] ? files[0] : null);
    if (!navigation && !asset) return;
    event.respondWith(fetch(event.request, { cache: 'no-cache' }).catch(async () => {
        const cache = await caches.open(shell);
        return await cache.match(navigation ? files[0] : asset) || Response.error();
    }));
});
