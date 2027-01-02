// "סידור ההרצאות": the course's own list of lectures. The student drags a lecture to its place or deletes it; the AI can also be
// asked to check the order, and its proposal (JSON validated on the host) is shown first. Nothing moves before he confirms.
const organizeStates = new Map(); // course name -> state
let orgDialog = null;
let orgCourse = null;
let orgSeq = 0;

const ORG_CHIPS = [
  'בדוק שכל ההרצאות במקום הנכון',
  'בדוק אם יש קבצים בהרצאה הלא נכונה'
];

function orgState(course) {
  if (!organizeStates.has(course)) {
    organizeStates.set(course, {
      draft: '',
      lastAsked: '',
      phase: 'idle', // 'idle' | 'asking' | 'plan' | 'applying' | 'undoing' | 'result'
      requestId: null,
      status: '',
      plan: null,
      error: '',
      result: null,
      order: null   // the lecture numbers in the order the student dragged them to, or null
    });
  }
  return organizeStates.get(course);
}

function orgCanUndo(course) {
  if (S.course && S.course.name === course && S.local) return !!S.local.canUndoOrder;
  const c = S.courses && S.courses.find(x => x.name === course);
  return !!(c && c.local && c.local.canUndoOrder);
}

function orgBusy(st) {
  return st.phase === 'asking' || st.phase === 'applying' || st.phase === 'undoing';
}

function openOrganizer(courseName) {
  const course = courseName || (S.course && S.course.name);
  if (!course) return;
  orgCourse = course;
  if (orgDialog && orgDialog.open) {
    renderOrganizer();
    return;
  }
  if (orgDialog) orgDialog.remove();

  const dialog = h(`<dialog class="summary-options org-dialog" dir="rtl" aria-labelledby="orgTitle">
    <div class="org-head">
      <div><h2 id="orgTitle">סידור ההרצאות</h2><p class="org-sub">גרור הרצאה למקום שלה. שום דבר לא זז לפני שתשמור.</p></div>
      <button type="button" class="org-x" data-close aria-label="סגירה"><span data-ic="x"></span></button>
    </div>
    <div class="org-scroll">
      <div class="org-error" role="alert" hidden></div>
      <div class="org-result" hidden></div>
      <div class="org-plan" hidden></div>
      <ol class="org-list"></ol>
      <div class="org-gone" hidden></div>
    </div>
    <div class="org-save" hidden><span class="grow"></span><button type="button" class="ghost" data-reset>איפוס</button><button type="button" class="primary" data-save>שמירת הסדר</button></div>
    <div class="org-compose">
      <label class="org-label" for="orgText">לא בטוח מה לא במקום? כתוב, וה-AI יבדוק ויציע</label>
      <div class="org-ask"><textarea id="orgText" class="org-text" rows="1" maxlength="2000" placeholder="למשל: סדר לפי המספר של דף שיעורי הבית"></textarea><button type="button" class="soft" data-ask>בדיקה</button></div>
      <div class="org-status" role="status" aria-live="polite" hidden></div>
      <div class="org-chips"></div>
    </div>
    <button type="button" class="org-undo-last" data-undo-last hidden>ביטול הסידור האחרון</button>
  </dialog>`);

  const ta = dialog.querySelector('#orgText');
  const chipsBox = dialog.querySelector('.org-chips');
  ORG_CHIPS.forEach(text => {
    const chip = h(`<button type="button" class="org-chip"></button>`);
    chip.textContent = text;
    chip.onclick = () => {
      if (!orgCourse) return;
      const st = orgState(orgCourse);
      if (orgBusy(st)) return;
      ta.value = text;
      st.draft = text;
      askOrganizer();
    };
    chipsBox.append(chip);
  });

  ta.oninput = () => {
    if (orgCourse) orgState(orgCourse).draft = ta.value;
    orgGrow(ta);
  };
  ta.onkeydown = (e) => {
    if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) {
      e.preventDefault();
      askOrganizer();
    }
  };

  dialog.querySelector('[data-ask]').onclick = () => askOrganizer();
  dialog.querySelector('[data-close]').onclick = () => dialog.close();
  dialog.querySelector('[data-undo-last]').onclick = () => undoOrganizer();
  dialog.querySelector('[data-save]').onclick = () => saveOrgOrder();
  dialog.querySelector('[data-reset]').onclick = () => { orgState(orgCourse).order = null; renderOrganizer(); };
  orgDragging(dialog.querySelector('.org-list'));
  dialog.addEventListener('close', () => {
    if (orgDialog === dialog) {
      if (orgCourse) orgState(orgCourse).draft = ta.value;
      orgDialog = null;
      orgCourse = null;
    }
    dialog.remove();
  });

  orgDialog = dialog;
  document.body.append(dialog);
  renderOrganizer();
  dialog.showModal();
  orgGrow(ta);
  dialog.querySelector('.org-x').blur();
}

function orgGrow(ta) { ta.style.height = 'auto'; ta.style.height = Math.min(ta.scrollHeight + 2, 140) + 'px'; }

// ---------- The list ----------

function orgLectures(course) { return S.course && S.course.name === course ? S.sections.filter(s => s.num > 0) : []; }
function orgTopic(s) {
  const own = s.title && !/^\s*הרצאה\s*(מספר\s*)?\d+\s*$/.test(s.title) ? s.title : '';
  return own || (s.local && s.local.topic) || '';
}
function orgHolds(s) {
  const L = s.local || {}, files = L.materialFiles || [], has = re => files.some(f => re.test(f.name));
  const homework = files.filter(f => /^תרגילים\\/.test(f.name));
  return [files.some(f => !/^(תרגילים|מחברת תלמיד)\\/.test(f.name)) && 'מצגות', homework.length ? 'שיעורי בית' : (L.exercises || 0) > 0 && 'שיעורי בית', has(/^מחברת תלמיד\\/) && 'מחברת',
    (L.recordings || []).length && 'הקלטה', (L.studyPage || L.lecturePdf) && 'סיכום'].filter(Boolean).join(' · ');
}
// The numbers stay the same ones; only who gets which number changes.
function orgSlots(course) { return orgLectures(course).map(s => s.num).sort((a, b) => a - b); }
function orgMoves(course) {
  const st = orgState(course), slots = orgSlots(course);
  return (st.order || slots).map((from, i) => ({ from, to: slots[i] })).filter(x => x.from !== x.to);
}

const ORG_GRIP = '<svg viewBox="0 0 12 18" width="12" height="18" fill="currentColor" aria-hidden="true"><circle cx="3" cy="3" r="1.5"/><circle cx="9" cy="3" r="1.5"/><circle cx="3" cy="9" r="1.5"/><circle cx="9" cy="9" r="1.5"/><circle cx="3" cy="15" r="1.5"/><circle cx="9" cy="15" r="1.5"/></svg>';

function renderOrgList(busy) {
  const st = orgState(orgCourse), list = orgDialog.querySelector('.org-list'), lectures = orgLectures(orgCourse), slots = orgSlots(orgCourse);
  // Something changed in the course meanwhile (a lecture was added or deleted): an order that no longer fits it is dropped.
  if (st.order && (st.order.length !== slots.length || [...st.order].sort((a, b) => a - b).some((n, i) => n !== slots[i]))) st.order = null;
  const proposing = !!(st.plan && st.plan.planId);
  list.hidden = proposing || !lectures.length;
  list.classList.toggle('busy', busy);
  list.innerHTML = '';
  (st.order || slots).forEach((from, i) => {
    const s = lectures.find(x => x.num === from), moved = from !== slots[i], topic = orgTopic(s);
    const li = h(`<li class="org-lec${moved ? ' moved' : ''}" data-from="${from}"><button type="button" class="org-grip" aria-label="הזזת הרצאה ${from}. חץ למעלה או למטה מזיז אותה">${ORG_GRIP}</button>
      <span class="org-num">${slots[i]}</span><div class="org-what"><b dir="auto"></b><small></small></div><button type="button" class="org-del" aria-label="מחיקת הרצאה ${from}" title="מחיקה"><span data-ic="trash"></span></button></li>`);
    li.querySelector('b').textContent = topic || 'הרצאה ' + from;
    li.querySelector('small').textContent = [moved && 'הייתה הרצאה ' + from, orgHolds(s) || 'ריקה'].filter(Boolean).join(' · ');
    li.querySelectorAll('button').forEach(b => { b.disabled = busy; });
    li.querySelector('.org-del').onclick = () => confirmDeleteLecture(s);
    li.querySelector('.org-grip').onkeydown = e => {
      const to = e.key === 'ArrowUp' ? i - 1 : e.key === 'ArrowDown' ? i + 1 : -1;
      if (to < 0 || to >= slots.length) return;
      e.preventDefault(); orgMoveTo(i, to);
      orgDialog.querySelectorAll('.org-grip')[to].focus();
    };
    list.append(li);
  });
  const moves = orgMoves(orgCourse), save = orgDialog.querySelector('.org-save');
  save.hidden = !moves.length || proposing;
  save.querySelector('span').textContent = moves.length + ' הרצאות יקבלו מספר חדש';
  save.querySelectorAll('button').forEach(b => { b.disabled = busy; });

  const gone = orgDialog.querySelector('.org-gone'), deleted = S.course && S.course.name === orgCourse && S.local ? S.local.deletedLectures || [] : [];
  gone.hidden = !deleted.length || proposing;
  gone.innerHTML = deleted.length ? '<h3>נמחקו</h3><p>נשמרות כאן 30 יום, ואז עוברות לסל המיחזור.</p>' : '';
  deleted.forEach(d => {
    const row = h('<div class="org-gone-row"><span class="grow" dir="auto"></span><button type="button" class="small ghost">שחזור</button></div>');
    row.querySelector('span').textContent = 'הרצאה ' + d.num + (d.title ? ': ' + d.title : '');
    const b = row.querySelector('button'); b.disabled = busy; b.onclick = () => { b.disabled = true; restoreLecture(orgCourse, d.id); };
    gone.append(row);
  });
}

function orgMoveTo(from, to) {
  const st = orgState(orgCourse), order = (st.order || orgSlots(orgCourse)).slice();
  order.splice(to, 0, order.splice(from, 1)[0]);
  st.order = order.every((n, i) => n === orgSlots(orgCourse)[i]) ? null : order;
  st.error = ''; st.result = null;
  renderOrganizer();
}

function orgDragging(list) {
  list.addEventListener('pointerdown', e => {
    const row = e.target.closest('.org-lec'), grip = e.target.closest('.org-grip');
    // With a mouse the whole row is a handle; with a finger only the dots, so the list can still be scrolled.
    if (!row || e.button || e.target.closest('.org-del') || (!grip && e.pointerType !== 'mouse') || list.classList.contains('busy')) return;
    const rows = [...list.children], at = rows.indexOf(row), box = list.parentElement, y0 = e.clientY, scroll0 = box.scrollTop;
    const mid = rows.map(r => r.offsetTop + r.offsetHeight / 2), tall = row.offsetHeight;
    let to = at, dragging = false, y = y0, timer = 0;
    const place = () => {
      const dy = y - y0 + box.scrollTop - scroll0, center = mid[at] + dy;
      to = mid.filter((m, i) => i !== at && (i < at ? m < center : m <= center)).length;
      row.style.transform = `translateY(${dy}px)`;
      rows.forEach((r, i) => { if (i !== at) r.style.transform = i < at && i >= to ? `translateY(${tall}px)` : i > at && i <= to ? `translateY(${-tall}px)` : ''; });
    };
    const move = ev => {
      y = ev.clientY;
      if (!dragging) { if (Math.abs(y - y0) < 5) return; dragging = true; list.classList.add('dragging'); row.classList.add('held'); timer = setInterval(() => {
        const b = box.getBoundingClientRect(), step = y < b.top + 36 ? -9 : y > b.bottom - 36 ? 9 : 0;
        if (step) { box.scrollTop += step; place(); }
      }, 16); }
      ev.preventDefault(); place();
    };
    const end = ev => {
      removeEventListener('pointermove', move); removeEventListener('pointerup', end); removeEventListener('pointercancel', end); clearInterval(timer);
      list.classList.remove('dragging'); row.classList.remove('held'); rows.forEach(r => { r.style.transform = ''; });
      if (dragging && ev.type === 'pointerup' && to !== at) orgMoveTo(at, to);
    };
    addEventListener('pointermove', move, { passive: false }); addEventListener('pointerup', end); addEventListener('pointercancel', end);
  });
}

function saveOrgOrder() {
  if (!orgCourse) return;
  const st = orgState(orgCourse), moves = orgMoves(orgCourse);
  if (orgBusy(st) || !moves.length) return;
  st.phase = 'applying'; st.status = 'שומר את הסדר החדש...'; st.error = ''; st.result = null;
  send({ type: 'organizeManual', course: orgCourse, moves });
  renderOrganizer();
}

// The course was sent again: the open list shows it, unless the student is holding a row right now.
function refreshOrganizer(course) { if (orgDialog && orgDialog.open && orgCourse === course && !orgDialog.querySelector('.held')) renderOrganizer(); }

// ---------- Deleting a lecture ----------

function confirmDeleteLecture(s) {
  const course = S.course.name, holds = orgHolds(s), go = () => send({ type: 'deleteLecture', course, num: s.num });
  if (!holds && !(s.local && s.local.files)) return go();   // nothing in it, and it can be taken back
  const d = h(`<dialog class="summary-options org-confirm" dir="rtl" aria-labelledby="delTitle"><h2 id="delTitle">למחוק את הרצאה ${s.num}?</h2><p class="what" dir="auto"></p><p class="muted">אפשר לשחזר אותה במשך 30 יום, בתוך "סידור ההרצאות".</p>
    <div class="row"><button type="button" class="org-danger" data-yes>מחיקה</button><button type="button" class="ghost" data-no>ביטול</button></div></dialog>`);
  d.querySelector('.what').textContent = [orgTopic(s), holds && 'יש בה: ' + holds.split(' · ').join(', ')].filter(Boolean).join('. ');
  d.querySelector('[data-yes]').onclick = () => { d.close(); go(); };
  d.querySelector('[data-no]').onclick = () => d.close();
  d.addEventListener('close', () => d.remove());
  document.body.append(d); d.showModal(); d.querySelector('[data-no]').focus();
}
function restoreLecture(course, id) { send({ type: 'restoreLecture', course, id }); }

function lectureTrashEvent(m) {
  const here = !!(orgDialog && orgDialog.open && orgCourse === m.course);
  if (here) { const st = orgState(m.course); st.error = m.error ? m.text : ''; st.result = null; renderOrganizer(); return; }
  if (m.error) { toast(m.text, { error: true, ms: 9000 }); return; }
  if (m.type === 'lectureDeleted') toast(m.text, { action: 'ביטול', ms: 12000, onAction: () => restoreLecture(m.course, m.id) });
  else toast(m.text);
}

function askOrganizer() {
  if (!orgCourse || !orgDialog) return;
  const st = orgState(orgCourse);
  if (orgBusy(st)) return;
  const ta = orgDialog.querySelector('#orgText');
  const text = ta.value.trim();
  if (!text) { ta.focus(); return; }

  const requestId = 'org-' + Date.now() + '-' + (++orgSeq);
  st.draft = ta.value;
  st.lastAsked = ta.value;
  st.phase = 'asking';
  st.requestId = requestId;
  st.status = 'קורא את ההרצאות...';
  st.error = '';
  st.plan = null;
  st.result = null;
  send({ type: 'organizeAsk', course: orgCourse, text, requestId });
  renderOrganizer();
}

function applyOrganizer() {
  if (!orgCourse) return;
  const st = orgState(orgCourse);
  if (orgBusy(st) || !st.plan || !st.plan.planId) return;
  st.phase = 'applying';
  st.status = 'מסדר את ההרצאות...';
  st.error = '';
  st.result = null;
  send({ type: 'organizeApply', course: orgCourse, planId: st.plan.planId });
  renderOrganizer();
}

function undoOrganizer() {
  if (!orgCourse) return;
  const st = orgState(orgCourse);
  if (orgBusy(st)) return;
  st.phase = 'undoing';
  st.status = 'מבטל את הסידור האחרון...';
  st.error = '';
  send({ type: 'organizeUndo', course: orgCourse });
  renderOrganizer();
}

function orgRowsHtml(plan) {
  const rows = [];
  (plan.lectures || []).forEach(l => {
    const sub = [l.title, l.why].filter(Boolean).map(x => `<bdi>${esc(x)}</bdi>`).join(' · ');
    rows.push(`<li class="org-row"><div class="org-row-main">הרצאה ${esc(l.from)} תהפוך להרצאה ${esc(l.to)}</div>${sub ? `<div class="org-row-sub">${sub}</div>` : ''}</li>`);
  });
  (plan.files || []).forEach(f => {
    const sub = f.why ? `<div class="org-row-sub">${esc(f.why)}</div>` : '';
    rows.push(`<li class="org-row"><div class="org-row-main"><bdi>${esc(f.name)}</bdi> יעבור מהרצאה ${esc(f.from)} להרצאה ${esc(f.to)}</div>${sub}</li>`);
  });
  (plan.titles || []).forEach(t => {
    const sub = t.why ? `<div class="org-row-sub">${esc(t.why)}</div>` : '';
    rows.push(`<li class="org-row"><div class="org-row-main">הרצאה ${esc(t.num)} תיקרא: <bdi>${esc(t.title)}</bdi></div>${sub}</li>`);
  });
  return rows.length ? `<ul class="org-rows">${rows.join('')}</ul>` : '';
}

function renderOrganizer() {
  if (!orgDialog || !orgCourse) return;
  const st = orgState(orgCourse);
  const busy = orgBusy(st);

  const statusEl = orgDialog.querySelector('.org-status');
  statusEl.hidden = !busy;
  statusEl.textContent = busy ? (st.status || 'בודק...') : '';

  const errEl = orgDialog.querySelector('.org-error');
  errEl.hidden = !st.error;
  errEl.textContent = st.error || '';

  const resEl = orgDialog.querySelector('.org-result');
  resEl.innerHTML = '';
  if (st.result) {
    resEl.hidden = false;
    const p = h(`<p class="org-result-text"></p>`);
    p.textContent = st.result.text;
    resEl.append(p);
    if (st.result.undo) {
      const undoBtn = h(`<button type="button" class="ghost" data-undo>ביטול הסידור</button>`);
      undoBtn.disabled = busy;
      undoBtn.onclick = () => undoOrganizer();
      resEl.append(undoBtn);
    }
  } else {
    resEl.hidden = true;
  }

  const planEl = orgDialog.querySelector('.org-plan');
  planEl.innerHTML = '';
  renderOrgList(busy);
  if (st.plan) {
    planEl.hidden = false;
    if (st.plan.text) {
      const ans = h(`<div class="org-answer" dir="rtl"></div>`);
      ans.innerHTML = md(st.plan.text);
      planEl.append(ans);
    }
    if (st.plan.planId) {
      const rowsHtml = orgRowsHtml(st.plan);
      if (rowsHtml) planEl.append(h(rowsHtml));
      const actions = h(`<div class="org-actions"><button type="button" class="primary" data-apply>לסדר כך</button><button type="button" class="ghost" data-dismiss>חזרה לרשימה</button></div>`);
      const applyBtn = actions.querySelector('[data-apply]');
      const dismissBtn = actions.querySelector('[data-dismiss]');
      applyBtn.disabled = busy;
      dismissBtn.disabled = busy;
      applyBtn.onclick = () => applyOrganizer();
      dismissBtn.onclick = () => {
        st.plan = null;
        st.phase = 'idle';
        renderOrganizer();
      };
      planEl.append(actions);
    }
  } else {
    planEl.hidden = true;
  }

  const labelEl = orgDialog.querySelector('.org-label');
  labelEl.textContent = st.plan && st.plan.planId ? 'לתקן משהו בהצעה?' : 'לא בטוח מה לא במקום? כתוב, וה-AI יבדוק ויציע';
  const ta = orgDialog.querySelector('#orgText');
  if (ta.value !== st.draft) { ta.value = st.draft; orgGrow(ta); }
  ta.disabled = st.phase === 'asking';
  orgDialog.querySelector('.org-chips').hidden = busy || !!(st.plan && st.plan.planId);
  orgDialog.querySelectorAll('.org-chip').forEach(b => { b.disabled = busy; });

  orgDialog.querySelector('[data-ask]').disabled = busy;
  const undoLastBtn = orgDialog.querySelector('[data-undo-last]');
  const showUndoLast = orgCanUndo(orgCourse) && !(st.result && st.result.undo);
  undoLastBtn.hidden = !showUndoLast;
  undoLastBtn.disabled = busy;
}

function organizeEvent(m) {
  if (!m || !m.course) return;
  const st = organizeStates.get(m.course);
  const openHere = !!(orgDialog && orgDialog.open && orgCourse === m.course);

  if (m.type === 'organizeStatus') {
    if (!st || st.phase !== 'asking' || !st.requestId || m.requestId !== st.requestId) return;
    st.status = m.text || '';
    if (openHere) renderOrganizer();
    return;
  }

  if (m.type === 'organizePlan') {
    if (!st || !st.requestId || m.requestId !== st.requestId) return;
    st.requestId = null;
    st.status = '';
    if (m.error) {
      st.phase = 'idle';
      st.plan = null;
      st.error = m.text || (typeof m.error === 'string' ? m.error : 'לא ניתן לבדוק את סדר ההרצאות כרגע.');
      if (openHere) renderOrganizer();
      else toast(st.error, { error: true, ms: 9000 });
      return;
    }
    st.phase = 'plan';
    st.error = '';
    st.result = null;
    st.plan = {
      text: m.text || '',
      planId: m.planId || null,
      lectures: Array.isArray(m.lectures) ? m.lectures : [],
      files: Array.isArray(m.files) ? m.files : [],
      titles: Array.isArray(m.titles) ? m.titles : []
    };
    if (st.draft === st.lastAsked) st.draft = '';
    if (openHere) {
      renderOrganizer();
    } else {
      toast('ההצעה לסידור ההרצאות מוכנה', {
        action: 'הצג',
        onAction: () => openOrganizer(m.course),
        ms: 15000
      });
    }
    return;
  }

  if (m.type === 'organizeResult') {
    const target = orgState(m.course);
    const wasBusy = target.phase === 'applying' || target.phase === 'undoing';
    target.status = '';
    if (m.error) {
      target.phase = target.plan ? 'plan' : 'idle';
      target.error = m.text || (typeof m.error === 'string' ? m.error : 'הפעולה נכשלה.');
      if (openHere) renderOrganizer();
      else if (wasBusy) toast(target.error, { error: true, ms: 9000 });
      return;
    }
    target.phase = 'result';
    target.plan = null;
    target.order = null;
    target.error = '';
    target.result = { text: m.text || 'ההרצאות סודרו.', undo: !!m.undo };
    if (typeof summaryThreads !== 'undefined' && summaryThreads.clear) summaryThreads.clear();
    if (S.course && S.course.name === m.course && S.local) S.local.canUndoOrder = !!m.undo;
    if (openHere) renderOrganizer();
    else if (wasBusy) toast(target.result.text);
  }
}
