// The "recordings from previous years" card on the exam tab, and the banner for an expired Claude sign-in.
const {chromium}=require('../build/test-tools/node_modules/playwright-core');
const {pathToFileURL}=require('url');const path=require('path');const assert=require('assert/strict');
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});const page=await browser.newPage({viewport:{width:1300,height:950}});const errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.goto(pathToFileURL(path.resolve('src/web/ui.html')).href+'?demo=1');await page.waitForFunction(()=>S.courses&&S.ready.settings&&S.ai);
 await page.evaluate(()=>{
 window.sent=[];host.postMessage=m=>sent.push(typeof m==='string'?JSON.parse(m):m);$('splash')?.remove();$('wizard').hidden=true;courseRuntime.clear();S.course=null;S.jobs.clear();
 window.ca={id:701,name:'Course A',local:{setupDone:true}};S.courses=[ca];
 openCourse(ca);onMessage({type:'course',id:701,name:'Course A',sections:[],local:{dir:'test',setupDone:true,exams:3,pastRecordings:[{name:'one',ready:false}],lectures:[{num:1,title:'Lecture',local:{exists:true,files:1}}]},notability:{}});setTab('exams');
 });
 const box=page.locator('#pastRecs textarea'),go=page.locator('#pastRecs [data-go]');
 assert.equal(await go.isDisabled(),true);
 await box.fill('```\nhttps://hit-ac-il.zoom.us/rec/share/AAA.b1?from=hub\n```\n\nhttps://hit-ac-il.zoom.us/rec/share/BBB.c2\nhttps://hit-ac-il.zoom.us/rec/share/AAA.b1\nhttps://example.com/x');
 assert.match(await go.innerText(),/2/);assert.match(await page.locator('#pastRecs').innerText(),/תמלול אחד שמור/);
 // A status message redraws the tab: the pasted links stay.
 await page.evaluate(()=>onMessage({type:'courseStatus',course:'Course A',text:'x',busy:false}));
 assert.match(await box.inputValue(),/BBB/);
 await go.click();
 const m=await page.evaluate(()=>sent.filter(x=>x.type==='addPastRecordings'));
 assert.equal(m.length,1);assert.equal(m[0].course,'Course A');assert.deepEqual(m[0].text.split('\n').length,2);assert.equal(await box.inputValue(),'');
 await page.evaluate(()=>{onMessage({type:'job',id:91,name:'הקלטה 01',url:'u',state:'running',status:'מוריד תמלול...',progress:-1,course:'Course A',num:0,past:true});onMessage({type:'job',id:92,name:'הקלטה 02',url:'u2',state:'failed',status:'אין תמלול',progress:0,course:'Course A',num:0,past:true});});
 assert.equal(await page.locator('#pastRecs [data-jobs] li').count(),2);assert.equal(await page.evaluate(()=>lessonJob(0)),null);
 await page.evaluate(()=>{S.ai=Object.assign({},S.ai,{ready:true,setup:'',claude:{installed:true,loggedIn:false,expired:true}});renderBanners();});
 const banner=page.locator('#courseBanners .banner',{hasText:'ההתחברות ל-Claude פגה'});assert.equal(await banner.count(),1);
 if(process.argv[2])await page.screenshot({path:process.argv[2],fullPage:true});
 await banner.locator('button').click();assert.equal(await page.evaluate(()=>sent.some(x=>x.type==='setupClaude')),true);
 await page.evaluate(()=>onMessage({type:'job',id:91,name:'הקלטה 01',url:'u',state:'done',status:'ok',progress:100,course:'Course A',num:0,past:true}));
 assert.equal(await page.locator('#pastRecs [data-jobs] li').count(),1);
 await page.evaluate(()=>onMessage({type:'job',id:92,name:'הקלטה 02',url:'u2',state:'failed',status:'אין תמלול',progress:0,course:'Course A',num:0,past:true}));await page.locator('#pastRecs [data-jobs] [aria-label]').click();assert.equal(await page.locator('#pastRecs [data-jobs] li').count(),0);
 const ai=(setup,expired)=>page.evaluate(([setup,expired])=>onMessage({type:'aiStatus',status:Object.assign({},S.ai,{setup,provider:'openai',claude:{installed:true,loggedIn:!expired,expired}})}),[setup,expired]);
 await ai('login-claude',true);await page.locator('#courseBanners button',{hasText:'ביטול'}).click();assert.equal(await page.evaluate(()=>sent.some(x=>x.type==='cancelClaudeLogin')),true);
 await ai('',true);assert.equal(await banner.count(),1);await ai('',false);assert.equal(await page.locator('#courseBanners .banner').count(),0);
 // What the exam tab says about the page's last build.
 const built=(b,prep='x')=>page.evaluate(([b,prep])=>{S.examBusy=false;S.local=Object.assign({},S.local,{examPrep:prep,examBuild:b});renderExams();return $('pane-exams').querySelector('.card').innerText;},[b,prep]);
 const base={at:'24.12.2026 17:00',recordings:0,total:10,reason:'',changed:false,older:false};
 let t=await built({...base,state:'done',recordings:10});assert.match(t,/הושלם ✓ 24\.12\.2026/);assert.match(t,/10 מתוך 10/);assert.equal(await page.locator('#examBuildNote').count(),0);
 t=await built({...base,state:'failed',reason:'נגמרה <b>המכסה</b>.',changed:true});assert.match(t,/לא הושלמה/);assert.match(t,/<b>המכסה<\/b>\. הדף שמוצג עלול להיות חלקי/);assert.doesNotMatch(t,/✓/);
 if(process.argv[3])await page.screenshot({path:process.argv[3],fullPage:true});
 t=await built({...base,state:'stopped'});assert.match(t,/נסגר באמצע/);assert.match(t,/הוא הקודם/);
 t=await built({...base,state:'unknown',at:'14.11.2026',older:true});assert.match(t,/14\.11\.2026/);assert.match(t,/בלי ההקלטות/);
 t=await built({...base,state:'elsewhere'});assert.match(t,/במחשב אחר/);
 assert.deepEqual(errors,[]);await browser.close();console.log('PASS: previous-year recordings card, pasted links, job list and expired Claude banner');
})().catch(e=>{console.error(e);process.exit(1)});
