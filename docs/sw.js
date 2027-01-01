// 残留清理者站点 · Service Worker
// 策略：页面请求 网络优先（断网回缓存，再断回 offline.html）；
//       静态资源 缓存优先并后台更新。缓存名带日期，发版时改 CACHE 即可让旧缓存失效。
const CACHE = 'rc-site-20270101e';
const OFFLINE = 'offline.html';

const PRECACHE = [
  './',
  'index.html',
  'docs.html',
  'changelog.html',
  'doc-basics.html',
  'doc-scan.html',
  'doc-quarantine.html',
  'doc-guard.html',
  'doc-cli.html',
  'doc-rules.html',
  'doc-search.html',
  'doc-troubleshoot.html',
  'doc-paths.html',
  'doc-apps.html',
  'guide-360.html',
  'guide-2345.html',
  'guide-tencent-kingsoft.html',
  'doc.css',
  'doc.js',
  'search-index.js',
  'manifest.webmanifest',
  'app-icon-64.png',
  'app-icon-512.png',
  'shot-qs.png',
  'shot-qs-png.png',
  'offline.html'
];

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches.open(CACHE)
      .then((cache) => Promise.all(
        PRECACHE.map((url) => cache.add(new Request(url, { cache: 'reload' })).catch(() => null))
      ))
      .then(() => self.skipWaiting())
  );
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(keys.filter((k) => k !== CACHE).map((k) => caches.delete(k))))
      .then(() => self.clients.claim())
  );
});

self.addEventListener('fetch', (event) => {
  const req = event.request;
  if (req.method !== 'GET') return;

  const url = new URL(req.url);
  if (url.origin !== self.location.origin) return; // 外链一律走网络

  if (req.mode === 'navigate') {
    event.respondWith(
      fetch(req)
        .then((res) => {
          const copy = res.clone();
          caches.open(CACHE).then((c) => c.put(req, copy)).catch(() => {});
          return res;
        })
        .catch(() => caches.match(req).then((hit) => hit || caches.match(OFFLINE)))
    );
    return;
  }

  event.respondWith(
    caches.match(req).then((hit) => {
      const network = fetch(req)
        .then((res) => {
          if (res && res.ok) {
            const copy = res.clone();
            caches.open(CACHE).then((c) => c.put(req, copy)).catch(() => {});
          }
          return res;
        })
        .catch(() => hit);
      return hit || network;
    })
  );
});
