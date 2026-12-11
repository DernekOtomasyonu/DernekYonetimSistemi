const shell = 'dernek-telegram-shell-v4';
const telegramSdk = 'https://telegram.org/js/telegram-web-app.js';
const files = ['/telegram/miniapp.html', '/telegram/field.js'];
self.addEventListener('install', event => {
    event.waitUntil((async () => {
        const cache = await caches.open(shell);
        await cache.addAll(files);
        // SDK erişilemiyorsa yerel uygulama dosyaları yine çevrimdışı açılabilsin.
        try { await cache.add(new Request(telegramSdk, { mode: 'cors', credentials: 'omit' })); } catch {}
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
    if (!navigation && !files.includes(url.pathname)) return;
    event.respondWith(fetch(event.request).catch(async () => {
        const cache = await caches.open(shell);
        return await cache.match(navigation ? files[0] : url.pathname) || Response.error();
    }));
});
