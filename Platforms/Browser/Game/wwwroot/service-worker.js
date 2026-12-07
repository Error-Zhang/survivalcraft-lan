const BASE = new URL(self.registration.scope);
const CACHE_PREFIX = `survivalcraft:${encodeURIComponent(BASE.href)}:`;
const CACHE_NAME = `${CACHE_PREFIX}20261207`;
const INDEX_URL = new URL("index.html", BASE);
const DASHBOARD_URL = new URL("dashboard.html", BASE);
const ASSETS = [
    INDEX_URL,
    DASHBOARD_URL,
    new URL("main.js", BASE),
    new URL("assets/logo.webp", BASE),
    new URL("favicon.webp", BASE)
];

async function precacheAssets() {
    // 首页只保留一个缓存地址，根目录导航通过回退规则读取它。
    const entries = await Promise.all(ASSETS.map(async (url) => {
        const response = await fetch(url, { cache: "reload" });
        if (!response.ok) {
            throw new Error(`无法预缓存 ${url.href}，HTTP ${response.status}`);
        }
        return { url, response };
    }));
    const cache = await caches.open(CACHE_NAME);
    for (const { url, response } of entries) {
        await cache.put(url.href, response);
    }
}

async function putInCache(request, response) {
    const cache = await caches.open(CACHE_NAME);
    await cache.put(request, response);
}

async function cacheFirst(event, url) {
    const { request } = event;
    const cachedResponse = await caches.match(request, { cacheName: CACHE_NAME });
    if (cachedResponse) {
        return cachedResponse;
    }

    if (request.mode === "navigate") {
        const page = url.pathname === DASHBOARD_URL.pathname ? DASHBOARD_URL : INDEX_URL;
        const cachedPage = await caches.match(page.href, { cacheName: CACHE_NAME });
        if (cachedPage) {
            return cachedPage;
        }
    }

    try {
        const preload = await event.preloadResponse?.catch(() => undefined);
        const response = preload ?? await fetch(request);
        if (response.status === 200 && !response.redirected) {
            event.waitUntil(putInCache(request, response.clone()).catch((error) => {
                console.warn("无法缓存游戏资源", error);
            }));
        }
        return response;
    } catch {
        return new Response("Network error happened", {
            status: 408,
            headers: { "Content-Type": "text/plain" }
        });
    }
}

self.addEventListener("install", (event) => {
    event.waitUntil((async () => {
        await precacheAssets();
        await self.skipWaiting();
    })());
});

self.addEventListener("activate", (event) => {
    event.waitUntil((async () => {
        if (self.registration.navigationPreload) {
            try {
                await self.registration.navigationPreload.enable();
            } catch (error) {
                console.warn("无法启用导航预加载", error);
            }
        }
        const names = await caches.keys();
        // CacheStorage 由同源页面共享，只清理当前作用域拥有的缓存。
        await Promise.all(names
            .filter((name) => name.startsWith(CACHE_PREFIX) && name !== CACHE_NAME)
            .map((name) => caches.delete(name)));
        await self.clients.claim();
    })());
});

self.addEventListener("fetch", (event) => {
    const url = new URL(event.request.url);
    if (event.request.method !== "GET" || url.origin !== BASE.origin || !url.pathname.startsWith(BASE.pathname)) {
        return;
    }
    event.respondWith(cacheFirst(event, url));
});
