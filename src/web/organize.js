// "Organize my lectures" assistant: asks the AI for a proposed plan (JSON validated on the host),
// shows the changes in plain RTL Hebrew, and applies or undoes only when the student confirms.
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
      result: null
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
      <h2 id="orgTitle">סידור ההרצאות</h2>
      <p class="org-sub muted">כתוב מה לא במקום. שום דבר לא זז לפני שתאשר.</p>
    </div>
    <div class="org-status" role="status" aria-live="polite" hidden></div>
    <div class="org-error" role="alert" hidden></div>
    <div class="org-result" hidden></div>
    <div class="org-plan" hidden></div>
    <div class="org-compose">
      <label class="org-label" for="orgText" hidden>לתקן משהו בהצעה?</label>
      <textarea id="orgText" class="org-text" rows="3" maxlength="2000" aria-label="מה לא במקום בהרצאות?" placeholder="למשל: שמתי בטעות את החומר של הרצאה 10 בהרצאה 11"></textarea>
      <div class="org-chips"></div>
    </div>
    <div class="org-foot">
      <button type="button" class="primary" data-ask>בדיקה</button>
      <button type="button" class="ghost" data-close>סגירה</button>
      <button type="button" class="ghost org-undo-last" data-undo-last hidden>ביטול הסידור האחרון</button>
    </div>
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
  };
  ta.onkeydown = (e) => {
    if ((e.ctrlKey || e.metaKey) && e.key === 'Enter') {
      e.preventDefault();
      askOrganizer();
    }
  };

  dialog.querySelector('[data-ask]').onclick = () => askOrganizer();
  dialog.querySelector('[data-close]').onclick = () => dialog.close();
  dialog.querySelector('[data-undo-last]').onclick = () => undoOrganizer();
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
  ta.focus();
}

function askOrganizer() {
  if (!orgCourse || !orgDialog) return;
  const st = orgState(orgCourse);
  if (orgBusy(st)) return;
  const ta = orgDialog.querySelector('#orgText');
  const text = ta.value.trim();
  if (!text) return;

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
      const actions = h(`<div class="org-actions"><button type="button" class="primary" data-apply>לסדר כך</button><button type="button" class="ghost" data-dismiss>לא עכשיו</button></div>`);
      const applyBtn = actions.querySelector('[data-apply]');
      const dismissBtn = actions.querySelector('[data-dismiss]');
      applyBtn.disabled = busy;
      dismissBtn.disabled = busy;
      applyBtn.onclick = () => applyOrganizer();
      dismissBtn.onclick = () => {
        st.plan = null;
        st.phase = 'idle';
        renderOrganizer();
        orgDialog.querySelector('#orgText').focus();
      };
      planEl.append(actions);
    }
  } else {
    planEl.hidden = true;
  }

  const labelEl = orgDialog.querySelector('.org-label');
  labelEl.hidden = !(st.plan && st.plan.planId);
  const ta = orgDialog.querySelector('#orgText');
  if (ta.value !== st.draft) ta.value = st.draft;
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
    target.error = '';
    target.result = { text: m.text || 'ההרצאות סודרו.', undo: !!m.undo };
    if (typeof summaryThreads !== 'undefined' && summaryThreads.clear) summaryThreads.clear();
    if (S.course && S.course.name === m.course && S.local) S.local.canUndoOrder = !!m.undo;
    if (openHere) renderOrganizer();
    else if (wasBusy) toast(target.result.text);
  }
}
