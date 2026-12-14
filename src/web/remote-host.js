// Browser bridge for phone and tablet access over Tailscale (replaces WebView2 when opened over HTTP/HTTPS).
(function () {
  'use strict';

  // Desktop WebView2 already provides window.chrome.webview.
  if (window.chrome && window.chrome.webview) return;
  // Local file:// previews and ?demo=1 runs do not connect to a remote host.
  if (location.protocol !== 'http:' && location.protocol !== 'https:') return;
  if (new URLSearchParams(location.search).has('demo')) return;

  document.documentElement.classList.add('remote');

  function makeClientId() {
    if (window.crypto && typeof crypto.randomUUID === 'function') return crypto.randomUUID();
    if (window.crypto && typeof crypto.getRandomValues === 'function') {
      const buf = new Uint8Array(16);
      crypto.getRandomValues(buf);
      return Array.from(buf, (b) => b.toString(16).padStart(2, '0')).join('');
    }
    return Date.now().toString(36) + Math.random().toString(36).slice(2) + Math.random().toString(36).slice(2);
  }

  const clientId = makeClientId();
  const listeners = [];
  const queue = [];

  let es = null;
  let esOpen = false;
  let openedOnce = false;
  let initialFlushed = false;
  let redirecting = false;
  let retryDelay = 1000;
  let retryTimer = null;
  let flushTimer = null;
  let offlineTimer = null;
  let sendChain = Promise.resolve();
  let recvChain = Promise.resolve();

  function goPair() {
    if (redirecting) return;
    redirecting = true;
    clearTimeout(retryTimer);
    clearTimeout(flushTimer);
    clearTimeout(offlineTimer);
    if (es) { try { es.close(); } catch (e) { } es = null; }
    location.replace('/pair');
  }

  function setReconnectingBanner(show) {
    let el = document.getElementById('remoteReconnectBar');
    if (!show) {
      if (el) el.remove();
      return;
    }
    if (el || !document.body) return;
    el = document.createElement('div');
    el.id = 'remoteReconnectBar';
    el.className = 'remote-banner';
    el.setAttribute('role', 'status');
    el.setAttribute('aria-live', 'polite');
    el.textContent = 'מתחבר מחדש למחשב...';
    document.body.appendChild(el);
  }

  // Mobile browsers often block window.open() from an async SSE callback; offer a one-tap link when that happens.
  function showOpenFallback(url) {
    if (!document.body) return;
    let bar = document.getElementById('remoteOpenFallback');
    if (bar) bar.remove();
    bar = document.createElement('div');
    bar.id = 'remoteOpenFallback';
    bar.className = 'remote-open-bar';
    bar.setAttribute('role', 'alert');

    const text = document.createElement('span');
    text.className = 'grow';
    text.textContent = 'הדפדפן חסם פתיחה אוטומטית של הדף';

    const link = document.createElement('a');
    link.href = url;
    link.target = '_blank';
    link.rel = 'noopener noreferrer';
    link.className = 'remote-open-link';
    link.textContent = 'פתח עכשיו';
    link.onclick = () => { setTimeout(() => bar.remove(), 150); };

    const close = document.createElement('button');
    close.type = 'button';
    close.className = 'ghost small';
    close.setAttribute('aria-label', 'סגור');
    close.textContent = '✕';
    close.onclick = () => bar.remove();

    bar.append(text, link, close);
    document.body.appendChild(bar);
  }

  // A summary opens inside the app, full screen, instead of a browser window with an address bar.
  // The phone's back button (or the round button) closes it and returns to where the student was.
  function closeViewer(fromHistory) {
    const ov = document.getElementById('remoteViewer');
    if (!ov) return;
    ov.remove();
    if (window.sumitSummaryChat && window.sumitSummaryChat.isOpen()) window.sumitSummaryChat.close();
    document.documentElement.style.overflow = '';
    if (!fromHistory && history.state && history.state.remoteViewer) history.back();
  }

  function openInApp(url) {
    closeViewer(true);
    const ov = document.createElement('div');
    ov.id = 'remoteViewer';
    ov.style.cssText = 'position:fixed;inset:0;z-index:2147483000;background:#0b1019;';
    const frame = document.createElement('iframe');
    frame.src = url;
    frame.title = 'סיכום';
    frame.style.cssText = 'border:0;width:100%;height:100%;display:block;background:#0b1019;';
    const back = document.createElement('button');
    back.type = 'button';
    back.setAttribute('aria-label', 'חזרה');
    back.textContent = '→';
    back.style.cssText = 'position:fixed;left:16px;bottom:calc(16px + env(safe-area-inset-bottom));width:48px;height:48px;border-radius:50%;border:1px solid rgba(255,255,255,.18);background:rgba(19,27,43,.88);color:#edf1f8;font-size:22px;line-height:1;box-shadow:0 4px 14px rgba(0,0,0,.35);cursor:pointer;z-index:1;';
    back.onclick = () => closeViewer(false);
    ov.append(frame, back);
    // Ask the AI about this summary (same chat as on the PC), when the app knows which course it belongs to.
    if (window.sumitSummaryChat && window.sumitSummaryChat.available()) {
      const ask = document.createElement('button');
      ask.type = 'button';
      ask.textContent = 'שאל את ה-AI';
      ask.style.cssText = 'position:fixed;right:16px;bottom:calc(16px + env(safe-area-inset-bottom));height:48px;padding:0 20px;border-radius:24px;border:0;background:#6ea0ff;color:#0b1019;font:600 16px system-ui,sans-serif;box-shadow:0 4px 14px rgba(0,0,0,.35);cursor:pointer;z-index:1;';
      ask.onclick = () => { if (window.sumitSummaryChat.isOpen()) window.sumitSummaryChat.close(); else window.sumitSummaryChat.open(); };
      ov.append(ask);
    }
    document.body.appendChild(ov);
    document.documentElement.style.overflow = 'hidden';
    history.pushState({ remoteViewer: true }, '');
  }

  window.addEventListener('popstate', () => closeViewer(true));

  function handleRemoteOpen(msg) {
    const url = typeof msg.url === 'string' ? msg.url.trim() : '';
    if (!url || !/^(?:\/(?!\/)|https?:\/\/)/i.test(url)) return;
    if (!msg.external && /^\/files\/.+\.html?(?:[?#]|$)/i.test(url)) { openInApp(url); return; }
    const w = window.open(url, '_blank');
    if (w) {
      if (msg.external) { try { w.opener = null; } catch (e) { } }
      return;
    }
    showOpenFallback(url);
  }

  function deliver(msg) {
    if (msg && msg.type === 'remoteOpen') {
      handleRemoteOpen(msg);
      return;
    }
    const event = { data: msg };
    for (const fn of listeners.slice()) {
      try { fn(event); } catch (e) { console.error(e); }
    }
  }

  async function postOne(msg) {
    if (redirecting) return;
    try {
      const res = await fetch('/api/msg?client=' + encodeURIComponent(clientId), {
        method: 'POST',
        credentials: 'same-origin',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(msg)
      });
      if (res.status === 401) goPair();
      else if (!res.ok) chatSendFailed(msg, res.status === 413 ? 'התמונות גדולות מדי. נסה פחות תמונות או תמונה קטנה יותר.' : 'השאלה לא הגיעה למחשב. נסה שוב.');
    } catch (e) {
      // Transient network error; SSE reconnection handles offline state.
      chatSendFailed(msg, 'אין חיבור למחשב כרגע. נסה שוב בעוד רגע.');
    }
  }

  // A question that never reached the PC must not leave the chat waiting forever.
  function chatSendFailed(msg, text) {
    if (msg && msg.type === 'summaryChat') deliver({ type: 'summaryChatResult', requestId: msg.requestId, path: msg.path, error: true, text: text });
  }

  function flushQueue(force) {
    if (!esOpen && !force) return;
    if (force) initialFlushed = true;
    while (queue.length) {
      const msg = queue.shift();
      sendChain = sendChain.then(() => postOne(msg));
    }
  }

  function scheduleReconnect() {
    if (redirecting) return;
    clearTimeout(retryTimer);
    const delay = retryDelay;
    retryDelay = Math.min(10000, retryDelay * 2);
    retryTimer = setTimeout(connectEvents, delay);
  }

  async function checkAuthAndReconnect() {
    if (redirecting) return;
    try {
      // Any non-HTML route returns 401 when the pairing cookie is missing or revoked.
      const res = await fetch('/remote-host.js', { cache: 'no-store', credentials: 'same-origin' });
      if (res.status === 401) {
        goPair();
        return;
      }
    } catch (e) {
      // Offline or unreachable; keep retrying.
    }
    scheduleReconnect();
  }

  function connectEvents() {
    if (redirecting) return;
    clearTimeout(retryTimer);
    if (es) { try { es.close(); } catch (e) { } es = null; }

    es = new EventSource('/api/events?client=' + encodeURIComponent(clientId));

    // If a reverse proxy buffers SSE headers until the first message, flush ready after a brief wait.
    if (!openedOnce && !initialFlushed) {
      clearTimeout(flushTimer);
      flushTimer = setTimeout(() => {
        if (!esOpen && !redirecting) flushQueue(true);
      }, 600);
    }

    es.onopen = () => {
      // After a drop (PC asleep, app restarted) ask again for settings, courses and jobs.
      if (openedOnce) queue.push({ type: 'ready' });
      esOpen = true;
      openedOnce = true;
      initialFlushed = true;
      retryDelay = 1000;
      clearTimeout(flushTimer);
      clearTimeout(offlineTimer);
      setReconnectingBanner(false);
      flushQueue(false);
    };

    es.onmessage = (ev) => {
      if (!ev.data) return;
      const data = ev.data;
      // Big messages arrive gzip-packed ("gz:<base64>"); a chain keeps every message in the order it was sent.
      recvChain = recvChain.then(async () => {
        let text = data;
        if (text.startsWith('gz:')) {
          const bin = Uint8Array.from(atob(text.slice(3)), (c) => c.charCodeAt(0));
          text = await new Response(new Blob([bin]).stream().pipeThrough(new DecompressionStream('gzip'))).text();
        }
        let msg;
        try { msg = JSON.parse(text); } catch (e) { return; }
        deliver(msg);
      }).catch((e) => console.error(e));
    };

    es.onerror = () => {
      esOpen = false;
      if (es) { try { es.close(); } catch (e) { } es = null; }
      if (openedOnce) {
        clearTimeout(offlineTimer);
        offlineTimer = setTimeout(() => { if (!esOpen && !redirecting) setReconnectingBanner(true); }, 2500);
      }
      checkAuthAndReconnect();
    };
  }

  function postMessage(msg) {
    if (redirecting) return;
    queue.push(msg);
    if (esOpen || initialFlushed) flushQueue(true);
  }

  window.chrome = window.chrome || {};
  window.chrome.webview = {
    postMessage,
    addEventListener(type, fn) {
      if (type === 'message' && typeof fn === 'function' && !listeners.includes(fn)) listeners.push(fn);
    },
    removeEventListener(type, fn) {
      if (type !== 'message') return;
      const idx = listeners.indexOf(fn);
      if (idx >= 0) listeners.splice(idx, 1);
    }
  };

  window.addEventListener('online', () => {
    if (!esOpen && !redirecting) {
      retryDelay = 1000;
      connectEvents();
    }
  });

  document.addEventListener('visibilitychange', () => {
    if (!document.hidden && !esOpen && !redirecting) {
      retryDelay = 1000;
      connectEvents();
    }
  });

  window.addEventListener('beforeunload', () => {
    if (es) { try { es.close(); } catch (e) { } es = null; }
  });

  connectEvents();
})();
