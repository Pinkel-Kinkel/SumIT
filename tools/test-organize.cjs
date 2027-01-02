const { chromium } = require('../build/test-tools/node_modules/playwright-core');
const { pathToFileURL } = require('url');
const path = require('path');
const assert = require('assert/strict');

(async () => {
  const browser = await chromium.launch({ channel: 'msedge', headless: true });
  const page = await browser.newPage({ viewport: { width: 1280, height: 900 } });
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));

  await page.goto(pathToFileURL(path.resolve(__dirname, '../src/web/ui.html')).href + '?demo=1');
  await page.waitForFunction(() => typeof S !== 'undefined' && S.courses && S.ready.settings && S.ai && typeof openOrganizer === 'function');

  // Setup course with 1 lecture -> button should NOT appear
  await page.evaluate(() => {
    window.sent = [];
    host.postMessage = m => window.sent.push(m);
    $('splash')?.remove();
    $('wizard').hidden = true;
    window.courseA = { id: 801, name: 'אלגברה לינארית', local: { setupDone: true } };
    window.courseB = { id: 802, name: 'פיזיקה 1', local: { setupDone: true } };
    S.courses = [courseA, courseB];
    window.enterCourse = (c, lectures, canUndoOrder = false) => {
      openCourse(c);
      onMessage({
        type: 'courseLocal',
        course: c.name,
        local: { dir: 'test', setupDone: true, canUndoOrder, lectures },
        notability: {}
      });
    };
    enterCourse(courseA, [{ num: 1, title: 'מטריצות', items: [], local: { exists: true, files: 1 } }]);
  });
  assert.equal(await page.locator('button[data-organize]').count(), 0);

  // With 2+ lectures -> quiet ghost button "סידור ההרצאות" appears after the main button
  await page.evaluate(() => {
    enterCourse(courseA, [
      { num: 1, title: 'מטריצות', items: [], local: { exists: true, files: 1 } },
      { num: 2, title: 'דטרמיננטות', items: [], local: { exists: true, files: 1 } }
    ]);
  });
  const orgBtn = page.locator('button[data-organize]');
  assert.equal(await orgBtn.count(), 1);
  assert.equal(await orgBtn.textContent(), 'סידור ההרצאות');
  assert.equal(await orgBtn.evaluate(b => b.classList.contains('ghost')), true);

  // Open dialog, check empty text does not send
  await orgBtn.click();
  assert.equal(await page.locator('.org-dialog').isVisible(), true);
  assert.equal(await page.locator('#orgTitle').textContent(), 'סידור ההרצאות');
  assert.equal(await page.locator('#orgText').getAttribute('maxlength'), '2000');
  assert.equal(await page.locator('#orgText').inputValue(), '');

  await page.locator('.org-dialog [data-ask]').click();
  assert.equal(await page.evaluate(() => sent.some(m => m.type === 'organizeAsk')), false);

  await page.locator('#orgText').fill('   ');
  await page.locator('#orgText').press('Control+Enter');
  assert.equal(await page.evaluate(() => sent.some(m => m.type === 'organizeAsk')), false);

  // Send via Ctrl+Enter
  await page.locator('#orgText').fill('שמתי את הרצאה 10 בהרצאה 11');
  await page.locator('#orgText').press('Control+Enter');
  const firstAsk = await page.evaluate(() => sent.findLast(m => m.type === 'organizeAsk'));
  assert.equal(firstAsk.course, 'אלגברה לינארית');
  assert.equal(firstAsk.text, 'שמתי את הרצאה 10 בהרצאה 11');
  assert.ok(firstAsk.requestId);
  assert.equal(await page.locator('.org-dialog [data-ask]').isDisabled(), true);

  // Status update for current requestId vs stale requestId / wrong course
  await page.evaluate((reqId) => {
    onMessage({ type: 'organizeStatus', course: 'אלגברה לינארית', requestId: 'stale-req', text: 'סטטוס ישן' });
    onMessage({ type: 'organizeStatus', course: 'פיזיקה 1', requestId: reqId, text: 'קורס אחר' });
  }, firstAsk.requestId);
  assert.equal((await page.locator('.org-dialog [role="status"]').textContent()).includes('סטטוס ישן'), false);
  assert.equal((await page.locator('.org-dialog [role="status"]').textContent()).includes('קורס אחר'), false);

  await page.evaluate((reqId) => {
    onMessage({ type: 'organizeStatus', course: 'אלגברה לינארית', requestId: reqId, text: 'קורא את 11 ההרצאות...' });
  }, firstAsk.requestId);
  assert.equal(await page.locator('.org-dialog [role="status"]').textContent(), 'קורא את 11 ההרצאות...');

  // Stale organizePlan is ignored
  await page.evaluate(() => {
    onMessage({
      type: 'organizePlan',
      course: 'אלגברה לינארית',
      requestId: 'old-req-id',
      text: 'תוכנית ישנה',
      error: false,
      planId: 'old-plan',
      lectures: [{ from: 2, to: 1, title: 'ישן', why: 'לא אמור להופיע' }],
      files: [],
      titles: []
    });
  });
  assert.equal(await page.locator('.org-dialog .org-plan').isVisible(), false);
  assert.equal(await page.locator('.org-dialog [data-ask]').isDisabled(), true);

  // Valid organizePlan with lectures, files (XSS payload!), and titles
  await page.evaluate((reqId) => {
    window.__xss = 0;
    onMessage({
      type: 'organizePlan',
      course: 'אלגברה לינארית',
      requestId: reqId,
      text: 'מצאתי **2 שינויים** מומלצים.',
      error: false,
      planId: 'plan-42',
      lectures: [{ from: 11, to: 10, title: 'מכפלה פנימית', why: 'מתאים לסילבוס שבוע 10' }],
      files: [{ name: '<img src=x onerror="window.__xss=1">hw10.pdf', from: 8, to: 9, why: 'עוסק בתרגול 9' }],
      titles: [{ num: 10, title: 'מרחבי מכפלה פנימית' }]
    });
  }, firstAsk.requestId);

  assert.equal(await page.locator('.org-dialog .org-plan').isVisible(), true);
  assert.equal(await page.evaluate(() => window.__xss), 0);
  assert.equal(await page.locator('.org-dialog .org-rows img').count(), 0);
  const rowsText = await page.locator('.org-dialog .org-rows').innerText();
  assert.match(rowsText, /הרצאה 11 תהפוך להרצאה 10/);
  assert.match(rowsText, /מכפלה פנימית/);
  assert.match(rowsText, /מתאים לסילבוס שבוע 10/);
  assert.match(rowsText, /<img src=x onerror="window\.__xss=1">hw10\.pdf/);
  assert.match(rowsText, /יעבור מהרצאה 8 להרצאה 9/);
  assert.match(rowsText, /הרצאה 10 תיקרא:.*מרחבי מכפלה פנימית/);
  assert.equal(await page.locator('.org-dialog .org-rows bdi').count() >= 2, true);
  assert.equal(await page.locator('.org-dialog .org-label').isVisible(), true);
  assert.equal(await page.locator('.org-dialog .org-label').textContent(), 'לתקן משהו בהצעה?');

  // Dismiss plan ("לא עכשיו") hides plan and keeps dialog open
  await page.locator('.org-dialog [data-dismiss]').click();
  assert.equal(await page.locator('.org-dialog').isVisible(), true);
  assert.equal(await page.locator('.org-dialog .org-plan').isVisible(), false);

  // The list: dragging with the keyboard or the mouse only previews; saving sends who gets which number.
  const names = () => page.locator('.org-lec b').allTextContents();
  assert.deepEqual(await names(), ['מטריצות', 'דטרמיננטות']);
  assert.equal(await page.locator('.org-save').isVisible(), false);
  await page.locator('.org-grip').first().press('ArrowDown');
  assert.deepEqual(await names(), ['דטרמיננטות', 'מטריצות']);
  assert.match(await page.locator('.org-lec').first().innerText(), /הייתה הרצאה 2/);
  await page.locator('.org-save [data-reset]').click();
  assert.deepEqual(await names(), ['מטריצות', 'דטרמיננטות']);
  const row = await page.locator('.org-lec').nth(1).boundingBox();
  await page.mouse.move(row.x + row.width / 2, row.y + 20); await page.mouse.down(); await page.mouse.move(row.x + row.width / 2, row.y - 45, { steps: 5 }); await page.mouse.up();
  assert.deepEqual(await names(), ['דטרמיננטות', 'מטריצות']);
  assert.equal(await page.evaluate(() => sent.some(m => m.type === 'organizeManual')), false);
  await page.locator('.org-save [data-save]').click();
  assert.deepEqual(await page.evaluate(() => sent.findLast(m => m.type === 'organizeManual').moves), [{ from: 2, to: 1 }, { from: 1, to: 2 }]);
  await page.evaluate(() => onMessage({ type: 'organizeResult', course: 'אלגברה לינארית', text: 'קובץ פתוח', error: true, undo: false }));
  assert.equal(await page.locator('.org-save').isVisible(), true);   // a failure keeps the student's order
  await page.locator('.org-save [data-reset]').click();
  // Deleting asks first, and a deleted lecture can be restored from here.
  await page.locator('.org-del').nth(1).click();
  assert.match(await page.locator('.org-confirm').innerText(), /למחוק את הרצאה 2\?/);
  await page.locator('.org-confirm [data-no]').click();
  assert.equal(await page.evaluate(() => sent.some(m => m.type === 'deleteLecture')), false);
  await page.locator('.org-del').nth(1).click();
  await page.locator('.org-confirm [data-yes]').click();
  assert.equal(await page.evaluate(() => sent.findLast(m => m.type === 'deleteLecture').num), 2);
  await page.evaluate(() => {
    const local = { dir: 'test', setupDone: true, lectures: [{ num: 1, title: 'מטריצות', items: [], local: { exists: true, files: 1 } }], deletedLectures: [{ id: 'deleted-x-2', num: 2, title: '<img src=x onerror="window.__xss=1">' }] };
    onMessage({ type: 'courseLocal', course: 'אלגברה לינארית', local, notability: {} });
    onMessage({ type: 'lectureDeleted', course: 'אלגברה לינארית', num: 2, id: 'deleted-x-2', text: 'הרצאה 2 נמחקה', error: false });
  });
  assert.deepEqual(await names(), ['מטריצות']);
  assert.equal(await page.evaluate(() => window.__xss), 0);
  await page.locator('.org-gone button').click();
  assert.equal(await page.evaluate(() => sent.findLast(m => m.type === 'restoreLecture').id), 'deleted-x-2');
  await page.locator('.org-x').click();
  // From the lecture's card the message offers to take it back.
  await page.evaluate(() => { onMessage({ type: 'lectureDeleted', course: 'אלגברה לינארית', num: 2, id: 'deleted-y-2', text: 'הרצאה 2 נמחקה', error: false }); });
  await page.locator('#toasts .toast').getByRole('button', { name: 'ביטול', exact: true }).click();
  assert.equal(await page.evaluate(() => sent.findLast(m => m.type === 'restoreLecture').id), 'deleted-y-2');
  await page.evaluate(() => enterCourse(courseA, [1, 2].map(num => ({ num, title: num === 1 ? 'מטריצות' : 'דטרמיננטות', items: [], local: { exists: true, files: 1 } }))));
  await page.evaluate(() => document.querySelector('.lecture[data-num="2"] .lec-more').click());
  await page.getByRole('menuitem', { name: 'מחק את ההרצאה' }).click();
  assert.match(await page.locator('.org-confirm').innerText(), /הרצאה 2/);
  await page.locator('.org-confirm [data-no]').click();
  // The formula sheet lives in "מידע על הקורס".
  assert.deepEqual(await page.evaluate(() => { S.local.formulaSheet = { name: '', none: false }; renderLectures(); const before = document.querySelectorAll('#lectures .sheet-bar').length, dot = document.querySelector('[data-tab="info"]').classList.contains('needs'); setTab('info'); const there = document.querySelectorAll('#pane-info .sheet-bar').length; setTab('lessons'); return [before, dot, there]; }), [0, true, 1]);
  await page.locator('button[data-organize]').click();

  // Chip fills and sends
  await page.locator('.org-dialog .org-chip').first().click();
  const chipAsk = await page.evaluate(() => sent.findLast(m => m.type === 'organizeAsk'));
  assert.equal(chipAsk.text, 'בדוק שכל ההרצאות במקום הנכון');

  // Error from organizePlan keeps the student's text and shows error style
  await page.evaluate((reqId) => {
    onMessage({
      type: 'organizePlan',
      course: 'אלגברה לינארית',
      requestId: reqId,
      text: 'המנוע לא זמין כרגע',
      error: true,
      planId: null
    });
  }, chipAsk.requestId);
  assert.equal(await page.locator('.org-dialog .org-error').isVisible(), true);
  assert.equal(await page.locator('.org-dialog .org-error').textContent(), 'המנוע לא זמין כרגע');
  assert.equal(await page.locator('#orgText').inputValue(), 'בדוק שכל ההרצאות במקום הנכון');

  // planId null: only the text, no approve button
  await page.locator('.org-dialog [data-ask]').click();
  const nullPlanAsk = await page.evaluate(() => sent.findLast(m => m.type === 'organizeAsk'));
  await page.evaluate((reqId) => {
    onMessage({
      type: 'organizePlan',
      course: 'אלגברה לינארית',
      requestId: reqId,
      text: 'כל ההרצאות כבר במקום הנכון.',
      error: false,
      planId: null,
      lectures: [],
      files: [],
      titles: []
    });
  }, nullPlanAsk.requestId);
  assert.equal(await page.locator('.org-dialog .org-answer').textContent().then(t => t.trim()), 'כל ההרצאות כבר במקום הנכון.');
  assert.equal(await page.locator('.org-dialog [data-apply]').count(), 0);

  // Close while AI is reading -> toast appears when plan arrives -> clicking "הצג" reopens and shows plan
  await page.locator('.org-dialog .org-chip').nth(1).click();
  const bgAsk = await page.evaluate(() => sent.findLast(m => m.type === 'organizeAsk'));
  assert.equal(bgAsk.text, 'בדוק אם יש קבצים בהרצאה הלא נכונה');
  await page.locator('.org-dialog [data-close]').click();
  await page.locator('.org-dialog').waitFor({ state: 'detached' });
  assert.equal(await page.locator('.org-dialog').count(), 0);

  await page.evaluate((reqId) => {
    onMessage({
      type: 'organizePlan',
      course: 'אלגברה לינארית',
      requestId: reqId,
      text: 'כדאי להזיז קובץ אחד.',
      error: false,
      planId: 'plan-99',
      lectures: [],
      files: [{ name: 'ex3.pdf', from: 2, to: 1, why: 'שייך להרצאה 1' }],
      titles: []
    });
  }, bgAsk.requestId);

  const toastEl = page.locator('#toasts .toast').first();
  assert.equal(await toastEl.isVisible(), true);
  assert.match(await toastEl.innerText(), /ההצעה לסידור ההרצאות מוכנה/);
  await toastEl.getByRole('button', { name: 'הצג', exact: true }).click();
  assert.equal(await page.locator('.org-dialog').isVisible(), true);
  assert.equal(await page.locator('.org-dialog [data-apply]').isVisible(), true);

  // Apply plan -> sends organizeApply -> organizeResult clears summaryThreads and shows undo button
  await page.evaluate(() => {
    summaryThreads.set('C:\\dummy\\lec1.html', { messages: [{ role: 'user', text: 'hi' }], attachments: [], draft: '' });
  });
  await page.locator('.org-dialog [data-apply]').click();
  const applyMsg = await page.evaluate(() => sent.findLast(m => m.type === 'organizeApply'));
  assert.deepEqual(applyMsg, { type: 'organizeApply', course: 'אלגברה לינארית', planId: 'plan-99' });
  assert.equal(await page.locator('.org-dialog [data-apply]').isDisabled(), true);

  await page.evaluate(() => {
    onMessage({ type: 'organizeResult', course: 'אלגברה לינארית', text: 'הקובץ הועבר בהצלחה.', error: false, undo: true });
  });
  assert.equal(await page.evaluate(() => summaryThreads.size), 0);
  assert.equal(await page.locator('.org-dialog .org-result-text').textContent(), 'הקובץ הועבר בהצלחה.');
  assert.equal(await page.locator('.org-dialog [data-undo]').isVisible(), true);

  // Undo -> sends organizeUndo, disables while waiting, handles result
  await page.locator('.org-dialog [data-undo]').click();
  const undoMsg = await page.evaluate(() => sent.findLast(m => m.type === 'organizeUndo'));
  assert.deepEqual(undoMsg, { type: 'organizeUndo', course: 'אלגברה לינארית' });
  assert.equal(await page.locator('.org-dialog [data-undo]').isDisabled(), true);

  await page.evaluate(() => {
    onMessage({ type: 'organizeResult', course: 'אלגברה לינארית', text: 'הסידור בוטל.', error: false, undo: false });
  });
  assert.equal(await page.locator('.org-dialog .org-result-text').textContent(), 'הסידור בוטל.');
  assert.equal(await page.locator('.org-dialog [data-undo]').count(), 0);
  await page.locator('.org-dialog [data-close]').click();

  // S.local.canUndoOrder true on opening -> shows quiet "ביטול הסידור האחרון" button (and per-course state is separate)
  await page.evaluate(() => {
    enterCourse(courseB, [
      { num: 1, title: 'קינמטיקה', items: [], local: { exists: true, files: 1 } },
      { num: 2, title: 'דינמיקה', items: [], local: { exists: true, files: 1 } }
    ], true);
  });
  await page.locator('button[data-organize]').click();
  assert.equal(await page.locator('.org-dialog .org-result').isVisible(), false);
  assert.equal(await page.locator('.org-dialog [data-undo-last]').isVisible(), true);
  assert.equal(await page.locator('.org-dialog [data-undo-last]').textContent(), 'ביטול הסידור האחרון');
  await page.locator('.org-dialog [data-undo-last]').click();
  assert.deepEqual(await page.evaluate(() => sent.findLast(m => m.type === 'organizeUndo')), { type: 'organizeUndo', course: 'פיזיקה 1' });
  await page.evaluate(() => {
    onMessage({ type: 'organizeResult', course: 'פיזיקה 1', text: 'שגיאה בביטול', error: true, undo: false });
  });
  assert.equal(await page.locator('.org-dialog .org-error').textContent(), 'שגיאה בביטול');

  // 360px viewport: check no horizontal overflow in both light and dark themes with long filename & plan rows
  await page.setViewportSize({ width: 360, height: 740 });
  await page.locator('#orgText').fill('בדיקה ברוחב צר');
  await page.locator('.org-dialog [data-ask]').click();
  const narrowAsk = await page.evaluate(() => sent.findLast(m => m.type === 'organizeAsk'));
  await page.evaluate((reqId) => {
    onMessage({
      type: 'organizePlan',
      course: 'פיזיקה 1',
      requestId: reqId,
      text: 'הצעה לבדיקת רוחב צר.',
      error: false,
      planId: 'plan-narrow',
      lectures: [{ from: 11, to: 10, title: 'תנע זוויתי ומומנט התמד', why: 'מתאים לסילבוס' }],
      files: [{ name: 'very_long_unbroken_lecture_material_filename_2027_semester_a_final_v2.pdf', from: 8, to: 9, why: 'שייך להרצאה 9' }],
      titles: [{ num: 10, title: 'תנע זוויתי' }]
    });
  }, narrowAsk.requestId);

  for (const theme of ['light', 'dark']) {
    await page.evaluate(t => applyTheme(t), theme);
    const overflow = await page.evaluate(() => {
      const d = document.querySelector('.org-dialog');
      const r = d.getBoundingClientRect();
      return {
        dialogOverflow: d.scrollWidth - d.clientWidth,
        docOverflow: document.documentElement.scrollWidth - window.innerWidth,
        rightClip: r.right - window.innerWidth,
        leftClip: -r.left
      };
    });
    assert.ok(overflow.dialogOverflow <= 1, `${theme} dialog horizontal overflow: ${JSON.stringify(overflow)}`);
    assert.ok(overflow.docOverflow <= 1, `${theme} document horizontal overflow: ${JSON.stringify(overflow)}`);
    assert.ok(overflow.rightClip <= 1 && overflow.leftClip <= 1, `${theme} dialog clips viewport: ${JSON.stringify(overflow)}`);
  }

  assert.deepEqual(errors, []);
  await browser.close();
  console.log('PASS: organize lectures UI (ask, stale requestId ignored, plan rows, XSS escaping, planId null, error, apply, undo, canUndoOrder, close-then-toast, per-course state, summaryThreads clear, 360px light/dark no overflow, no page errors)');
})().catch(e => { console.error(e); process.exit(1); });
