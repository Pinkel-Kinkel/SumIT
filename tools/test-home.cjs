// The home screen: the saved week appears at once, and repeated updates do not touch what did not change. Also sharing and the formula sheet question.
const assert = require('node:assert/strict'), path = require('node:path'), { pathToFileURL } = require('node:url');
const { chromium } = require('../build/test-tools/node_modules/playwright-core');
(async () => {
  const browser = await chromium.launch({ channel: 'msedge', headless: true });
  const page = await browser.newPage({ viewport: { width: 1300, height: 860 } }), errors = [];
  page.on('pageerror', e => errors.push(e.message));
  await page.goto(pathToFileURL(path.join(__dirname, '../src/web/ui.html')).href + '?demo=1');
  await page.waitForFunction(() => typeof S !== 'undefined' && S.courses && S.ready.settings && S.ai);
  await page.evaluate(() => {
    window.sent = []; host.postMessage = m => sent.push(m); $('splash')?.remove(); $('wizard').hidden = true;
    S.tasks = []; S.events = null; S.timetable = null; show('home');
    window.week = [{ id: 1, name: 'תרגיל 5', course: 'פיסיקה', when: Date.now() / 1000 + 3 * 86400, url: 'x' }, { id: 2, name: 'ישן', course: 'פיסיקה', when: Date.now() / 1000 - 86400, url: 'x' }];
    onMessage({ type: 'home', events: week, cached: true });
  });
  assert.equal(await page.locator('#greeting').innerText(), 'משימה אחת השבוע');
  assert.equal(await page.locator('#deadlines .deadline').count(), 1);   // a saved deadline that passed is not shown
  const same = await page.evaluate(async () => {
    const em = document.querySelector('#greeting em'), row = document.querySelector('#deadlines .deadline'), card = document.querySelector('#homeCourses > *'), dot = document.querySelector('#heroNext .hn-dot');
    let changes = 0; const o = new MutationObserver(l => changes += l.length); ['greeting', 'deadlines', 'homeCourses'].forEach(i => o.observe($(i), { childList: true, subtree: true, characterData: true }));
    for (let i = 0; i < 5; i++) { onMessage({ type: 'moodle', state: 'ready', message: '' }); onMessage({ type: 'home', events: [week[0]] }); await new Promise(r => setTimeout(r, 30)); }
    return { kept: em.isConnected && row.isConnected && card.isConnected && dot.isConnected, changes };
  });
  assert.deepEqual(same, { kept: true, changes: 0 });
  await page.evaluate(() => onMessage({ type: 'home', events: [] , cached: true }));
  assert.equal(await page.locator('#deadlines .deadline').count(), 1);   // the saved copy never replaces the real one
  await page.evaluate(() => onMessage({ type: 'home', events: [] }));
  assert.match(await page.locator('#greeting').innerText(), /פנוי/);

  // Sharing: ticked summaries go into one file; a friend's file is added from the same place.
  await page.evaluate(() => {
    const c = { id: 801, name: 'פיסיקה 1', local: { setupDone: true } }; S.courses = [c]; openCourse(c);
    const lec = n => ({ num: n, title: 'הרצאה ' + n, items: [], local: { exists: true, files: 1, topic: n === 1 ? '<img src=x onerror="window.__xss=1">' : 'נושא ' + n, studyPage: n < 3 ? 'p' + n : null, materialFiles: [] } });
    window.local = sheet => onMessage({ type: 'courseLocal', course: c.name, local: { dir: 't', setupDone: true, formulaSheet: sheet, lectures: [1, 2, 3].map(lec) }, notability: {} });
    local({ name: '', none: false });
  });
  await page.locator('#shareCourse').click();
  assert.equal(await page.locator('.share-row[data-num]').count(), 2);
  await page.locator('.share-row[data-num="1"] input').click();
  assert.equal(await page.locator('.share-dlg [data-zip]').innerText(), 'שמור סיכום אחד לקובץ');
  await page.locator('.share-dlg [data-zip]').click();
  assert.deepEqual(await page.evaluate(() => sent.findLast(m => m.type === 'exportCourseZip')), { type: 'exportCourseZip', course: 'פיסיקה 1', nums: [2] });
  await page.locator('#shareCourse').click(); await page.locator('.share-dlg [data-got]').click();
  assert.equal(await page.evaluate(() => sent.findLast(m => m.type === 'importCourseZip').course), 'פיסיקה 1');

  // No formula sheet yet: it is asked for before a summary, and the build goes on once it is attached.
  await page.evaluate(() => requestLectureSummary(S.course, S.sections[2]));
  assert.match(await page.locator('dialog[open]').innerText(), /חסר דף הנוסחאות/);
  await page.locator('dialog [data-pick]').click();
  assert.equal(await page.locator('dialog[open]').count(), 0);
  await page.evaluate(() => local({ name: 'דף.pdf', path: 'x' }));
  await page.waitForSelector('dialog[open] textarea');
  await page.locator('dialog [data-cancel]').click(); await page.waitForSelector('.summary-options', { state: 'detached' });
  await page.evaluate(() => requestLectureSummary(S.course, S.sections[2]));
  assert.equal(await page.locator('dialog[open] textarea').count(), 1);   // attached: no more questions
  assert.equal(await page.evaluate(() => window.__xss), undefined);
  assert.deepEqual(errors, []);
  await browser.close(); console.log('PASS: home paints once, saved week first, sharing, formula sheet question');
})().catch(e => { console.error(e); process.exit(1); });
