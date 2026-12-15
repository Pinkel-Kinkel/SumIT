// Phone and tablet: sign in to Moodle on the PC's sign-in page, shown here as a live picture.
// A tap clicks the same spot on the PC; typed text and keys go to the field that has focus there.
(function () {
  if (!document.documentElement.classList.contains('remote')) return;
  let ov = null, timer = null, last = null, waiting = false;

  function sendMsg(m) { window.chrome.webview.postMessage(m); }
  function requestFrame() { if (!ov || waiting) return; waiting = true; sendMsg({ type: 'moodleLoginFrame' }); setTimeout(() => { waiting = false; }, 4000); }

  function close() {
    if (!ov) return;
    clearInterval(timer); timer = null; ov.remove(); ov = null; last = null;
  }

  function open() {
    if (ov) return;
    ov = document.createElement('div');
    ov.id = 'remoteLogin';
    ov.dir = 'rtl';
    ov.innerHTML =
      '<div class="rl-head"><b>התחברות ל-Moodle</b><small id="rlHost"></small><button type="button" class="rl-x" aria-label="סגור">×</button></div>' +
      '<div class="rl-stage"><img id="rlImg" alt="דף הכניסה ל-Moodle במחשב"><div class="rl-wait" id="rlWait">טוען את דף הכניסה מהמחשב…</div></div>' +
      '<div class="rl-bar"><input id="rlText" type="text" autocomplete="off" autocapitalize="off" spellcheck="false" placeholder="לחץ על שדה בדף, ואז הקלד כאן">' +
      '<button type="button" id="rlEye" aria-label="הצג או הסתר" title="הצג או הסתר">👁</button>' +
      '<button type="button" id="rlSend" class="rl-main">הקלד</button></div>' +
      '<div class="rl-keys"><button type="button" data-key="Enter">Enter ↵</button><button type="button" data-key="Backspace">מחק ⌫</button><button type="button" data-key="Tab">Tab</button>' +
      '<button type="button" data-scroll="-300">גלול למעלה</button><button type="button" data-scroll="300">גלול למטה</button></div>' +
      '<p class="rl-note">הסיסמה עוברת ישירות לדף הכניסה במחשב שלך ולא נשמרת ב-SumIT.</p>';
    document.body.appendChild(ov);
    const img = ov.querySelector('#rlImg'), input = ov.querySelector('#rlText');
    ov.querySelector('.rl-x').onclick = close;
    img.onclick = (e) => {
      if (!last) return;
      const r = img.getBoundingClientRect();
      sendMsg({ type: 'moodleLoginTap', x: (e.clientX - r.left) / r.width * last.w, y: (e.clientY - r.top) / r.height * last.h });
      setTimeout(requestFrame, 350);
    };
    const typeIt = () => { const t = input.value; if (!t) return; sendMsg({ type: 'moodleLoginType', text: t }); input.value = ''; setTimeout(requestFrame, 250); };
    ov.querySelector('#rlSend').onclick = typeIt;
    input.onkeydown = (e) => { if (e.key === 'Enter' && !e.isComposing) { e.preventDefault(); if (input.value) typeIt(); else sendMsg({ type: 'moodleLoginKey', key: 'Enter' }); } };
    ov.querySelector('#rlEye').onclick = () => { input.type = input.type === 'password' ? 'text' : 'password'; input.focus(); };
    ov.querySelectorAll('[data-key]').forEach((b) => b.onclick = () => { sendMsg({ type: 'moodleLoginKey', key: b.dataset.key }); setTimeout(requestFrame, 350); });
    ov.querySelectorAll('[data-scroll]').forEach((b) => b.onclick = () => { if (!last) return; sendMsg({ type: 'moodleLoginScroll', x: last.w / 2, y: last.h / 2, dy: Number(b.dataset.scroll) }); setTimeout(requestFrame, 300); });
    requestFrame();
    timer = setInterval(requestFrame, 1200);
  }

  window.chrome.webview.addEventListener('message', (e) => {
    const m = e.data || {};
    if (m.type === 'moodleLoginFrame' && ov) {
      waiting = false; last = m;
      ov.querySelector('#rlImg').src = m.image;
      ov.querySelector('#rlWait').hidden = true;
      ov.querySelector('#rlHost').textContent = m.host || '';
    } else if (m.type === 'moodle' && ov && m.state === 'ready') {
      close();
      if (window.toast) toast('מחובר ל-Moodle');
    } else if (m.type === 'moodle' && ov && m.state === 'error') {
      close();
    }
  });

  window.openRemoteMoodleLogin = open;
})();
