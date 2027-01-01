const path=require('path');
const {chromium}=require('../build/test-tools/node_modules/playwright-core');
const {pathToFileURL}=require('url');
const fs=require('fs');const assert=require('assert/strict');
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try{
  const page=await browser.newPage({viewport:{width:1440,height:950}});const errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.goto(pathToFileURL(path.join(__dirname,'../src/web/ui.html')).href+'?demo=1');
  await page.waitForFunction(()=>typeof S!=='undefined'&&S.courses&&S.ready.settings);
  await page.evaluate(()=>{window.sent=[];host.postMessage=m=>sent.push(m);$('splash').remove();$('wizard').hidden=true;S.course=S.courses[0];openViewer('C:\\course\\one.html','הרצאה 1','',1);});
  // A page that cannot open says why and returns to the course; a late message about another page changes nothing.
  await page.evaluate(()=>onMessage({type:'viewFailed',path:'C:\\other.html',text:'x'}));assert.equal(await page.evaluate(()=>S.view),'sites');
  await page.evaluate(()=>onMessage({type:'viewFailed',path:'C:\\course\\one.html',text:'הקובץ לא נמצא במחשב'}));
  assert.equal(await page.evaluate(()=>S.view+'|'+S.viewer),'course|null');assert.match(await page.locator('body').innerText(),/הקובץ לא נמצא במחשב/);
  await page.evaluate(()=>openViewer('C:\\course\\one.html','הרצאה 1','',1));
  const before=await page.locator('#siteHost').boundingBox();
  await page.locator('#viewerChat').click();
  assert.equal(await page.evaluate(()=>S.view),'sites');assert.equal(await page.locator('#summaryChat').isVisible(),true);
  const after=await page.locator('#siteHost').boundingBox();assert.ok(after.width<before.width);
  let chat=await page.locator('#summaryChat').boundingBox();assert.ok(chat.x+chat.width<=after.x+1);assert.ok(Math.abs(chat.y-after.y)<2);
  await page.locator('#summaryChatExpand').click();assert.ok((await page.locator('#summaryChat').boundingBox()).width>chat.width);
  await page.locator('#summaryChatExpand').click();
  await page.locator('#summaryChatResize').focus();await page.keyboard.press('ArrowRight');
  assert.equal(await page.locator('#summaryChatResize').getAttribute('aria-valuenow'),'440');
  
  await page.evaluate(()=>onMessage({type:'summarySelectionReady',path:S.viewer.path,text:'s = v t',image:(()=>{const c=document.createElement('canvas');c.width=40;c.height=40;c.getContext('2d').fillRect(0,0,40,40);return c.toDataURL('image/png');})()}));
  await page.waitForFunction(()=>summaryThread().attachments.length===1);
  await page.evaluate(async()=>{const blob=summaryImageBlob(summaryThread().attachments[0].image);const dt=new DataTransfer();dt.items.add(new File([blob],'extra.png',{type:'image/png'}));$('summaryChatText').dispatchEvent(new ClipboardEvent('paste',{clipboardData:dt,bubbles:true}));});
  await page.waitForFunction(()=>summaryThread().attachments.length===2);
  await page.locator('#summaryChatText').fill('למה משתמשים בזמן הכולל?');await page.locator('#summaryChatSend').click();
  const req=await page.evaluate(()=>sent.findLast(m=>m.type==='summaryChat'));assert.equal(req.images.length,2);assert.ok(req.imageNotes.includes("s = v t"));assert.ok(req.text.includes('הכולל'));
  assert.equal(await page.locator('#summaryChatSend').isDisabled(),true);
  assert.equal(await page.evaluate(()=>summaryThread().attachments.length),0);assert.equal(await page.locator('#summaryChatSelection').isVisible(),false);assert.equal(await page.locator('#summaryChatMessages img').count(),2);
  await page.evaluate(()=>openViewer('C:\\course\\two.html','הרצאה 2','',2));await page.evaluate(()=>openSummaryChat());
  await page.evaluate(m=>onMessage({type:'summaryChatResult',requestId:m.requestId,path:m.path,text:'תשובה לראשונה $t=5$',error:false}),req);
  assert.ok(!(await page.locator('#summaryChatMessages').innerText()).includes('תשובה לראשונה'));
  await page.evaluate(()=>openViewer('C:\\course\\one.html','הרצאה 1','',1));await page.evaluate(()=>openSummaryChat());
  assert.ok((await page.locator('#summaryChatMessages').innerText()).includes('תשובה לראשונה'));
  await page.locator('#summaryChatText').fill('שאלה נוספת');await page.locator('#summaryChatSend').click();
  const retry=await page.evaluate(()=>sent.findLast(m=>m.type==='summaryChat'));
  await page.evaluate(m=>onMessage({type:'summaryChatResult',requestId:m.requestId,path:m.path,text:'המכסה הסתיימה',error:true}),retry);
  assert.equal(await page.locator('#summaryChatText').inputValue(),'שאלה נוספת');assert.equal(await page.locator('#summaryChatSend').isEnabled(),true);
  await page.screenshot({path:process.argv[2]||path.join(__dirname,'../build/summary-chat-preview.png')});
  await page.locator('#summaryChatClose').click();assert.equal(await page.locator('#summaryChat').isVisible(),false);assert.equal(await page.evaluate(()=>S.view),'sites');
  // The same button opens and closes the chat.
  await page.locator('#viewerChat').click();assert.equal(await page.locator('#summaryChat').isVisible(),true);
  await page.locator('#viewerChat').click();assert.equal(await page.locator('#summaryChat').isVisible(),false);
  // A new question does not carry the previous picture; a failed one gets its pictures back.
  await page.evaluate(()=>{openSummaryChat();const t=summaryThread();t.attachments.push({id:'z1',image:'data:image/png;base64,iVBORw0KGgo=',text:''});renderSummaryChat();});
  await page.locator('#summaryChatText').fill('שאלה עם תמונה');await page.locator('#summaryChatSend').click();
  const withPic=await page.evaluate(()=>sent.findLast(m=>m.type==='summaryChat'));assert.equal(withPic.images.length,1);
  await page.evaluate(m=>onMessage({type:'summaryChatResult',requestId:m.requestId,path:m.path,text:'תשובה',error:false}),withPic);
  await page.locator('#summaryChatText').fill('שאלה בלי תמונה');await page.locator('#summaryChatSend').click();
  const noPic=await page.evaluate(()=>sent.findLast(m=>m.type==='summaryChat'));assert.equal(noPic.images.length,0);
  await page.evaluate(m=>onMessage({type:'summaryChatResult',requestId:m.requestId,path:m.path,text:'תשובה נוספת',error:false}),noPic);
  await page.locator('#summaryChatNew').click();assert.equal(await page.evaluate(()=>summaryThread().messages.length),0);assert.equal(await page.evaluate(()=>sent.findLast(m=>m.type==='summaryChatReset').type),'summaryChatReset');
  // While an answer is written the student never sees code, and stays where he is reading.
  await page.locator('#summaryChatText').fill('איך פותרים?');await page.locator('#summaryChatSend').click();
  const live=await page.evaluate(()=>{
   const full='**צעד 1.** $P=y^2$ ועוד \\(Q\\).\n\n'+'הסבר ארוך של הצעד.\n\n'.repeat(30)+'$$\\oint_C P\\,dx$$\n\n```svg\n<svg viewBox="0 0 320 220"><line x1="20" y1="200" x2="300" y2="200" stroke="black"/></svg>\n```\n\n| א | ב |\n|---|---|\n| 1 | 2 |\n\n```latex\nx^2\n```\n\nסוף.';
   const box=$('summaryChatMessages'),job=summaryChatJob,bad=new Set();let drawing=false,moved=0;
   for(let i=1;i<=full.length;i+=2){const top=i>600?40:box.scrollTop;box.scrollTop=top;
    onMessage({type:'summaryChatPartial',requestId:job.requestId,path:job.path,text:full.slice(0,i)});
    if(i>600&&Math.abs(box.scrollTop-40)>1)moved++;drawing=drawing||!!box.querySelector('.sc-drawing');
    const c=box.cloneNode(true);c.querySelectorAll('.katex,svg').forEach(e=>e.remove());const m=c.textContent.match(/\$|\\[a-z(]+|<svg|viewBox|```|\*\*|stroke|\|/);if(m)bad.add(m[0]);}
   onMessage({type:'summaryChatResult',requestId:job.requestId,path:job.path,text:full,error:false});
   return {bad:[...bad],moved,drawing,end:box.scrollTop,figure:box.querySelectorAll('.sc-figure svg').length,code:box.querySelectorAll('pre').length};});
  assert.deepEqual(live,{bad:[],moved:0,drawing:true,end:40,figure:1,code:0});
  await page.locator('#summaryChatClose').click();
  assert.deepEqual(errors,[]);
  const selection=await browser.newPage({viewport:{width:1000,height:600}});
  await selection.setContent('<body><p style="position:absolute;top:170px;left:250px;font-size:24px">SELECTED x = 34 × 1500</p><p style="position:absolute;top:400px">UNRELATED</p></body>');
  await selection.evaluate(()=>{window.chrome={webview:{postMessage:m=>window.result=m}};window.sumitSelectionToken='test';});
  await selection.addScriptTag({content:fs.readFileSync(path.join(__dirname,'../src/web/summary-select.js'),'utf8')});
  await selection.mouse.move(220,160);await selection.mouse.down();await selection.mouse.move(600,160,{steps:8});await selection.mouse.move(600,260,{steps:5});await selection.mouse.move(220,260,{steps:8});await selection.mouse.move(220,160,{steps:5});await selection.mouse.up();
  await selection.waitForFunction(()=>window.result);
  const selected=await selection.evaluate(()=>window.result);assert.ok(selected.text.includes('SELECTED'));assert.ok(!selected.text.includes('UNRELATED'));assert.ok(selected.w>300&&selected.h>90);assert.equal(selected.token,'test');
  await selection.addScriptTag({content:fs.readFileSync(path.join(__dirname,'../src/web/summary-select.js'),'utf8')});await selection.keyboard.press('Escape');assert.equal(await selection.evaluate(()=>window.sumitCancelSelection),null);
  console.log('PASS: lasso geometry/text, Escape, embedded chat bounds, selected question, per-summary isolation, errors/retry, no navigation, no JS errors');
 }finally{await browser.close();}
})().catch(e=>{console.error(e);process.exit(1);});
