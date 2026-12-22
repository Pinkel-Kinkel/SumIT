// Phone and tablet: sign in to Moodle on the PC's sign-in page.
// The usual way is a simple form here (user name, password, a button): the PC fills the same fields on its sign-in
// page and presses its button, so the session lands in the PC's Moodle. When the page is not a plain form (a code,
// another step), "show the page itself" shows a live picture of the PC page: a tap clicks the same spot there and
// typed text and keys go to the field that has focus.
(function () {
  if (!document.documentElement.classList.contains('remote')) return;
  let ov = null, timer = null, last = null, waiting = false, mode = 'form', infoTimer = null, sent = false, looks = 0;

  function sendMsg(m) { window.chrome.webview.postMessage(m); }
  function requestFrame() { if (!ov || mode !== 'page' || waiting) return; waiting = true; sendMsg({ type: 'moodleLoginFrame' }); setTimeout(() => { waiting = false; }, 4000); }
  const $o = (sel) => ov && ov.querySelector(sel);

  function close() {
    if (!ov) return;
    clearInterval(timer); timer = null; clearTimeout(infoTimer); ov.remove(); ov = null; last = null; sent = false;
  }

  function setMode(m) {
    mode = m;
    $o('.rl-form').hidden = m !== 'form';
    $o('.rl-page').hidden = m !== 'page';
    clearInterval(timer); timer = null;
    if (m === 'page') { requestFrame(); timer = setInterval(requestFrame, 1200); }
    else sendMsg({ type: 'moodleLoginInfo' });
  }

  function status(text, kind) { const s = $o('#rlStatus'); if (!s) return; s.textContent = text || ''; s.className = 'rl-status' + (kind ? ' ' + kind : ''); s.hidden = !text; }

  function open() {
    if (ov) return;
    ov = document.createElement('div');
    ov.id = 'remoteLogin';
    ov.dir = 'rtl';
    ov.innerHTML =
      '<div class="rl-head"><b>התחברות ל-Moodle</b><button type="button" class="rl-x" aria-label="סגור">×</button></div>' +
      '<form class="rl-form" autocomplete="on">' +
      '<div class="rl-card">' +
      '<div class="rl-icon">🎓</div>' +
      '<h2>כניסה ל-Moodle</h2>' +
      '<p class="rl-sub">עם המשתמש והסיסמה של <span id="rlHost">המכללה</span></p>' +
      '<label>שם משתמש<input id="rlUser" name="username" type="text" autocomplete="username" autocapitalize="off" spellcheck="false" dir="ltr" required></label>' +
      '<label>סיסמה<span class="rl-pass"><input id="rlPass" name="password" type="password" autocomplete="current-password" dir="ltr" required>' +
      '<button type="button" id="rlEye" aria-label="הצג סיסמה">הצג</button></span></label>' +
      '<button type="submit" class="rl-main" id="rlGo">התחבר</button>' +
      '<div id="rlStatus" class="rl-status" hidden></div>' +
      '<p class="rl-note">הסיסמה עוברת ישירות לדף הכניסה במחשב שלך ולא נשמרת ב-SumIT.</p>' +
      '</div>' +
      '<button type="button" class="rl-link" id="rlShowPage">הכניסה מבקשת משהו אחר? הצג את דף הכניסה עצמו</button>' +
      '</form>' +
      '<div class="rl-page" hidden>' +
      '<div class="rl-stage"><img id="rlImg" alt="דף הכניסה ל-Moodle במחשב"><div class="rl-wait" id="rlWait">טוען את דף הכניסה מהמחשב…</div></div>' +
      '<div class="rl-bar"><input id="rlText" type="text" autocomplete="off" autocapitalize="off" spellcheck="false" placeholder="לחץ על שדה בתמונה, ואז הקלד כאן">' +
      '<button type="button" id="rlSend" class="rl-main">שלח</button></div>' +
      '<div class="rl-keys"><button type="button" data-key="Enter">Enter</button><button type="button" data-key="Backspace">מחק</button><button type="button" data-key="Tab">Tab</button>' +
      '<button type="button" data-scroll="-300">▲</button><button type="button" data-scroll="300">▼</button>' +
      '<button type="button" class="rl-link" id="rlBack">חזרה לטופס הפשוט</button></div>' +
      '</div>';
    document.body.appendChild(ov);

    // Closed before signing in: the PC stops waiting too, so its window and Moodle are free again.
    $o('.rl-x').onclick = () => { if (S.moodle !== 'ready') sendMsg({ type: 'moodleLoginCancel' }); close(); };
    const user = $o('#rlUser'), pass = $o('#rlPass');
    $o('#rlEye').onclick = () => { const show = pass.type === 'password'; pass.type = show ? 'text' : 'password'; $o('#rlEye').textContent = show ? 'הסתר' : 'הצג'; pass.focus(); };
    $o('.rl-form').onsubmit = (e) => {
      e.preventDefault();
      if (!user.value.trim() || !pass.value) { status('צריך למלא שם משתמש וסיסמה', 'err'); return; }
      sent = true; looks = 0;
      $o('#rlGo').disabled = true;
      status('מתחבר…', 'busy');
      sendMsg({ type: 'moodleLoginSubmit', user: user.value.trim(), pass: pass.value });
      pass.value = '';
      // If Moodle does not report "connected" soon, read the page again for an error message.
      clearTimeout(infoTimer);
      infoTimer = setTimeout(() => { if (ov) sendMsg({ type: 'moodleLoginInfo' }); }, 6000);
    };
    $o('#rlShowPage').onclick = () => setMode('page');
    $o('#rlBack').onclick = () => setMode('form');

    const img = $o('#rlImg'), input = $o('#rlText');
    img.onclick = (e) => {
      if (!last) return;
      const r = img.getBoundingClientRect();
      sendMsg({ type: 'moodleLoginTap', x: (e.clientX - r.left) / r.width * last.w, y: (e.clientY - r.top) / r.height * last.h });
      setTimeout(requestFrame, 350);
    };
    const typeIt = () => { const t = input.value; if (!t) return; sendMsg({ type: 'moodleLoginType', text: t }); input.value = ''; setTimeout(requestFrame, 250); };
    $o('#rlSend').onclick = typeIt;
    input.onkeydown = (e) => { if (e.key === 'Enter' && !e.isComposing) { e.preventDefault(); if (input.value) typeIt(); else sendMsg({ type: 'moodleLoginKey', key: 'Enter' }); } };
    ov.querySelectorAll('[data-key]').forEach((b) => b.onclick = () => { sendMsg({ type: 'moodleLoginKey', key: b.dataset.key }); setTimeout(requestFrame, 350); });
    ov.querySelectorAll('[data-scroll]').forEach((b) => b.onclick = () => { if (!last) return; sendMsg({ type: 'moodleLoginScroll', x: last.w / 2, y: last.h / 2, dy: Number(b.dataset.scroll) }); setTimeout(requestFrame, 300); });

    looks = 0;
    setMode('form');
  }

  window.chrome.webview.addEventListener('message', (e) => {
    const m = e.data || {};
    if (!ov) return;
    if (m.type === 'moodleLoginFrame') {
      waiting = false; last = m;
      $o('#rlImg').src = m.image;
      $o('#rlWait').hidden = true;
    } else if (m.type === 'moodleLoginInfo') {
      if (m.host) $o('#rlHost').textContent = m.host;
      const user = $o('#rlUser');
      if (m.user && !user.value) user.value = m.user;
      if (m.submitted) return;
      $o('#rlGo').disabled = false;
      if (m.error) status(m.error, 'err');
      else if (sent && m.form) status('עדיין בדף הכניסה. בדוק את הפרטים ונסה שוב.', 'err');
      else if (!m.form && sent) {
        // No password box any more and still not connected: HIT is asking for something else, usually the SMS code.
        if (!m.submitted && ++looks >= 2) { sent = false; setMode('page'); if (window.toast) toast('אם קיבלת קוד ב-SMS, הקש אותו בדף שמוצג כאן'); return; }
        status('מתחבר…', 'busy');
      }
      else if (!m.form && looks < 6) {   // the PC is still on its way to the sign-in page
        looks++; status('פותח את דף הכניסה במחשב…', 'busy');
        clearTimeout(infoTimer); infoTimer = setTimeout(() => { if (ov) sendMsg({ type: 'moodleLoginInfo' }); }, 1500);
      }
      else if (!m.form) status('במחשב לא פתוח טופס כניסה רגיל. אפשר להשתמש בדף הכניסה עצמו (למטה).', '');
      else status('');
      if (!m.form && sent) { clearTimeout(infoTimer); infoTimer = setTimeout(() => { if (ov) sendMsg({ type: 'moodleLoginInfo' }); }, 4000); }
    } else if (m.type === 'moodle' && m.state === 'ready') {
      close();
      if (window.toast) toast('מחובר ל-Moodle');
    } else if (m.type === 'moodle' && m.state === 'error') {
      close();
    }
  });

  window.openRemoteMoodleLogin = open;
})();
