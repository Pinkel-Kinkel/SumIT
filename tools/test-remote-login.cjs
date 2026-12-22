// Phone sign-in to Moodle: waits for the page to open on the PC, shows the live page when HIT asks for an SMS code, and
// tells the PC when the student closes it. Also: Hebrew paragraphs that open with an English term stay right-to-left.
const {chromium}=require('../build/test-tools/node_modules/playwright-core');const fs=require('fs');const path=require('path');const assert=require('assert/strict');
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});const page=await browser.newPage({viewport:{width:400,height:800}});
 const src=f=>fs.readFileSync(path.resolve('src/web',f),'utf8');
 await page.setContent('<!doctype html><html class="remote" dir="rtl"><body></body></html>');await page.clock.install();
 await page.evaluate(()=>{window.sent=[];window.chrome=window.chrome||{};const l=[];window.chrome.webview={postMessage:m=>sent.push(m),addEventListener:(t,f)=>l.push(f)};window.reply=m=>l.forEach(f=>f({data:m}));window.toast=t=>window.lastToast=t;});
 await page.addScriptTag({content:"const S={moodle:'login'};\n"+src('remote-login.js')});
 const count=t=>page.evaluate(t=>sent.filter(m=>m.type===t).length,t);
 await page.evaluate(()=>openRemoteMoodleLogin());assert.equal(await count('moodleLoginInfo'),1);
 await page.evaluate(()=>reply({type:'moodleLoginInfo',form:false}));await page.clock.runFor(1600);assert.equal(await count('moodleLoginInfo'),2);
 await page.evaluate(()=>reply({type:'moodleLoginInfo',form:true,user:'student'}));assert.equal(await page.locator('#rlUser').inputValue(),'student');
 await page.locator('#rlPass').fill('test-only');await page.locator('#rlGo').click();assert.equal(await count('moodleLoginSubmit'),1);
 await page.evaluate(()=>{reply({type:'moodleLoginInfo',form:true,submitted:true});reply({type:'moodleLoginInfo',form:false});reply({type:'moodleLoginInfo',form:false});});
 assert.equal(await page.locator('.rl-page').evaluate(e=>e.hidden),false);assert.equal(await count('moodleLoginSubmit'),1);assert.ok((await page.evaluate(()=>lastToast)).includes('SMS'));
 await page.locator('.rl-x').click();assert.equal(await count('moodleLoginCancel'),1);assert.equal(await page.locator('#remoteLogin').count(),0);
 const p2=await browser.newPage();await p2.setContent('<!doctype html><html dir="rtl"><head><style>p{unicode-bidi:plaintext}</style></head><body><p id="a">BFS הוא אלגוריתם סריקה של גרף</p><p id="b">This paragraph is in English</p><p id="c">פסקה רגילה</p></body></html>');
 await p2.addScriptTag({path:'src/web/vendor/katex/katex.min.js'});await p2.addScriptTag({content:src('study-math.js')});await p2.waitForFunction(()=>document.documentElement.dataset.sumitMath==='ready');
 assert.deepEqual(await p2.evaluate(()=>['a','b','c'].map(i=>getComputedStyle(document.getElementById(i)).unicodeBidi)),['isolate','plaintext','plaintext']);
 await browser.close();console.log('PASS: phone sign-in waits, SMS page, one submit, cancel; Hebrew paragraph direction');
})().catch(e=>{console.error(e);process.exit(1)});
