// The exam page: every topic is a page of its own; links, back, phone layout, print, and brackets around Hebrew ranges.
const {chromium}=require('../build/test-tools/node_modules/playwright-core');
const fs=require('fs'),path=require('path'),assert=require('assert/strict'),{pathToFileURL}=require('url');
(async()=>{
 const root=path.resolve(__dirname,'..'),out=path.join(root,'build/topic-book'),math=path.join(out,'.sumit-math');
 fs.mkdirSync(math,{recursive:true});fs.cpSync(path.join(root,'src/web/vendor/katex'),math,{recursive:true});
 for(const f of ['study-book.js','study-book.css','study-math.js','study-diagrams.js'])fs.copyFileSync(path.join(root,'src/web',f),path.join(math,f));
 const topic=fs.readFileSync(path.join(root,'engine/templates/exam_topic.html'),'utf8').replace(/<!--[\s\S]*?-->/g,'');
 const second=`<section class="topic" id="t-b" data-part="חלק ב" data-tab="נושא ב"><h2>נושא ב</h2><p id="long">$$\\vec F=(x+yz,\\ 2y-xz),\\qquad y=x+1,\\qquad y=x-1,\\qquad x^2y=1,\\qquad x^2y=4$$</p><p id="range">מועדים (2019 עד 2025) ונקודה P (3, 4)</p><div style="height:1500px"></div><a id="to-q" href="#t-exact-q1">לשאלה</a></section>`;
 const first=`<section class="topic" id="start" data-kind="tool" data-part="חלק א" data-tab="התחלה"><h2>התחלה</h2><a id="to-b" href="#t-b">לנושא ב</a></section>`;
 const file=path.join(out,'page.html');
 fs.writeFileSync(file,`<!doctype html><html dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><link rel="stylesheet" href=".sumit-math/katex.min.css"><link rel="stylesheet" href=".sumit-math/study-book.css"><script defer src=".sumit-math/katex.min.js"></script><script defer src=".sumit-math/study-math.js"></script><script defer src=".sumit-math/study-diagrams.js"></script><script defer src=".sumit-math/study-book.js"></script></head><body><div class="wrap"><header class="top"><h1>הכנה למבחן</h1></header>${first}${topic}${second}</div></body></html>`);
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try{
  const page=await browser.newPage({viewport:{width:1100,height:800}}),errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.goto(pathToFileURL(file).href);await page.waitForFunction(()=>document.documentElement.dataset.sumitMath==='ready');
  const visible=()=>page.evaluate(()=>[...document.querySelectorAll('.bookpage')].filter(e=>e.offsetParent).map(e=>e.id).join());
  assert.equal(await page.evaluate(()=>document.documentElement.dataset.sumitMathErrors),'0');
  assert.equal(await visible(),'start','one topic at a time, the first one first');
  assert.deepEqual(await page.locator('.booktabs .bt').allTextContents(),['התחלה','משוואה מדויקת','נושא ב']);
  assert.equal(await page.locator('.booktabs .booklabel').count(),3);
  await page.locator('#to-b').click();assert.equal(await visible(),'t-b');
  const range=await page.evaluate(()=>{const p=document.getElementById('range'),runs=[...p.querySelectorAll('.sumit-ltr')].map(e=>e.textContent);return {text:p.textContent,runs};});
  assert.equal(range.text,'מועדים (2019 עד 2025) ונקודה P (3, 4)');
  assert.ok(range.runs.every(r=>(r.match(/\(/g)||[]).length===(r.match(/\)/g)||[]).length),'a bracket of the Hebrew sentence stays outside the left-to-right run: '+range.runs);
  assert.ok(range.runs.includes('P (3, 4)'));
  await page.locator('#to-q').scrollIntoViewIfNeeded();const y=await page.evaluate(()=>scrollY);assert.ok(y>300);
  await page.locator('#to-q').click();assert.equal(await visible(),'t-exact');assert.equal(await page.locator('#t-exact-q1').evaluate(e=>e.open),true);
  await page.goBack();await page.waitForTimeout(150);assert.equal(await visible(),'t-b');assert.ok(Math.abs(await page.evaluate(()=>scrollY)-y)<60,'back returns to the same place');
  await page.locator('.booktabs [data-p="t-exact"]').click();await page.locator('#t-exact-q1>summary .done input').check();
  assert.equal(await page.locator('.booktabs [data-p="t-exact"] .bdone').textContent(),'1/1');
  await page.reload();await page.waitForSelector('.booktabs');assert.equal(await visible(),'t-exact','opens where the student stopped');
  await page.setViewportSize({width:390,height:800});await page.reload();await page.waitForFunction(()=>document.documentElement.dataset.sumitMath==='ready');
  assert.equal(await page.locator('.booktabs').isVisible(),false,'on a phone the list of topics is folded');
  await page.locator('.book-controls button').click();await page.locator('.booktabs [data-p="t-b"]').click();
  assert.equal(await visible(),'t-b');assert.equal(await page.locator('.booktabs').isVisible(),false);
  const long=await page.evaluate(()=>{const d=document.querySelector('#long .katex-display'),r=d.getBoundingClientRect(),parts=[...d.querySelectorAll('.mathpart')].map(e=>e.getBoundingClientRect());return {inside:r.left>=0&&r.right<=innerWidth,whole:parts.length>=4&&parts.every(p=>p.left>=r.left&&p.right<=r.right+2),arrow:d.querySelector('svg').getBoundingClientRect().width};});
  assert.ok(long.inside&&long.whole,'a long formula continues on the next line on a phone: '+JSON.stringify(long));assert.ok(long.arrow>3,'the arrow over a vector is drawn on a phone');
  await page.locator('.book-controls button').click();await page.locator('.booktabs [data-p="t-exact"]').click();
  await page.evaluate(()=>document.querySelectorAll('#t-exact details').forEach(d=>d.open=true));
  assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),true,'no sideways scrolling on a phone');
  await page.emulateMedia({media:'print'});assert.equal(await visible(),'start,t-exact,t-b','print shows every topic');
  // A lecture page: the card shows the question, its figure, hints and solution; the rest is folded.
  const lecture=path.join(out,'lecture.html'),background='<p>'+'מילה '.repeat(30)+'</p>';
  const card=(id,statement,after)=>`<details class="q" id="${id}"><summary><span class="qtitle">שאלה 1</span><span class="src">תרגיל בית 5.pdf · עמ' 1</span></summary><div class="qbody"><section class="question-statement" data-source="x"><p>${statement}</p></section>${background}<h4>איך ניגשים</h4><details class="reveal"><summary>רמז</summary><p>רמז</p></details><details class="reveal"><summary>פתרון מלא</summary><p>פתרון</p></details>${after}</div></details>`;
  const head=fs.readFileSync(file,'utf8').split('<body>')[0];
  fs.writeFileSync(lecture,head+`<body><div class="wrap"><header class="top"><h1>הרצאה</h1></header><h2 id="core">הסבר</h2><p id="short">מסה $m$ וכוח ב-$F$. שאלה 3 (25 נקודות)</p><h2 id="use">שימוש בתרגילים</h2>${card('use-1a','גוף על מדרון</p><figure id="f"><svg viewBox="0 0 9 9"><defs><marker id="tip"></marker></defs><path d="M0 0h9" marker-end="url(#tip)"/></svg></figure><p>','<p class="tip">טעות נפוצה</p>')}${card('use-1b','הגוף מהציור בסעיף א','')}</div></body></html>`);
  await page.emulateMedia({media:'screen'});await page.goto(pathToFileURL(lecture).href);await page.waitForFunction(()=>document.documentElement.dataset.sumitMath==='ready');
  const got=await page.evaluate(()=>{const q=document.getElementById('use-1a'),b=document.getElementById('use-1b'),m=document.querySelector('#short .sumit-math'),t=document.querySelector('#short');
   return {order:[...q.querySelector('.qbody').children].map(e=>e.className||e.tagName).join(),tipInside:!!q.querySelector('.is-solution .tip'),src:q.querySelector('.src').textContent,copy:b.querySelectorAll('.question-statement figure').length,ref:b.querySelector('path').getAttribute('marker-end'),own:!!b.querySelector('marker').id&&b.querySelector('marker').id!=='tip',
    overflow:getComputedStyle(m).overflowX,glue:[...t.querySelectorAll('.sumit-glue')].map(e=>e.textContent.replace(/F+.*F/,'F').slice(0,2)+e.textContent.slice(-1)).join(),runs:[...t.querySelectorAll('.sumit-ltr')].map(e=>e.textContent).join()};});
  // A card that only links to a recipe carries a copy of it; where files came from waits, closed, at the end of the page.
  fs.writeFileSync(lecture,head+`<body><div class="wrap"><h2 id="core">הסבר</h2><div class="recipe" id="recipe-x"><b class="recipe-title">מתכון</b><ol class="recipe-steps"><li id="inner">${'מילה '.repeat(15)}</li></ol></div><h2 id="use">שיעורי בית</h2><p>הקובץ תרגיל 5 נבדק מול הפתרון הרשמי.</p><div class="recommended">מה כדאי לפתור</div>${card('use-1a','גוף','<p class="unverified">לא אומת</p>').replace(background,'<p class="where">לפי <a href="#recipe-x">המתכון</a></p>')}</div></body></html>`);
  await page.goto(pathToFileURL(lecture).href);await page.waitForFunction(()=>document.documentElement.dataset.sumitMath==='ready');
  const plain=await page.evaluate(()=>({copy:document.querySelectorAll('#use-1a .prep .recipe').length,ids:document.querySelectorAll('#recipe-x,#inner').length,label:document.querySelector('.prep>summary').textContent,notes:document.querySelector('.page-notes').textContent,open:document.querySelector('.page-notes').open,left:document.querySelectorAll('.unverified').length,first:[...document.querySelector('#bp-hw').children].map(e=>e.className||e.tagName).join()}));
  assert.equal(plain.copy,1);assert.equal(plain.ids,2,'a copy has no ids of its own');assert.ok(plain.label.includes('המתכון'));assert.ok(plain.notes.includes('נבדק מול'));assert.equal(plain.open,false);assert.equal(plain.left,0);assert.ok(plain.first.startsWith('bookpage-title print-only,H2,recommended,'),plain.first);
  assert.equal(got.order,'question-statement,prep,reveal is-hint,reveal is-solution');assert.ok(got.tipInside,'what gives the answer away is inside the solution');
  assert.ok(!got.src.includes('.pdf'));assert.equal(got.copy,1,'part b shows the figure of part a');assert.ok(got.own&&got.ref.includes('-copy'),got.ref);
  assert.equal(got.overflow,'visible','short math stays on its line on a phone');assert.equal(got.glue,'ב-.');assert.equal(got.runs,'','"3 (25" is not one left-to-right run');
  assert.deepEqual(errors,[]);
  console.log('PASS: topics as pages, links and back, solved count, last topic remembered, phone, print, brackets in Hebrew');
 }finally{await browser.close();}
})().catch(e=>{console.error(e);process.exit(1);});
