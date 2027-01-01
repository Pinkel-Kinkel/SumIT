// The formulas box sits first under the question, closed; the button for older summaries follows the app's answers.
const {chromium}=require('../build/test-tools/node_modules/playwright-core'),fs=require('fs'),path=require('path'),assert=require('assert'),{pathToFileURL}=require('url');
const root=path.join(__dirname,'..'),out=path.join(root,'build','formulas-test');
(async()=>{
 const math=path.join(out,'.sumit-math');fs.mkdirSync(math,{recursive:true});fs.cpSync(path.join(root,'src/web/vendor/katex'),math,{recursive:true});
 for(const f of ['study-book.js','study-book.css','study-math.js'])fs.copyFileSync(path.join(root,'src/web',f),path.join(math,f));
 const file=path.join(out,'page.html');
 fs.writeFileSync(file,`<!doctype html><html dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><link rel="stylesheet" href=".sumit-math/katex.min.css"><link rel="stylesheet" href=".sumit-math/study-book.css"><script defer src=".sumit-math/katex.min.js"></script><script defer src=".sumit-math/study-math.js"></script><script defer src=".sumit-math/study-book.js"></script></head><body><div class="wrap"><h2 id="core">סיכום</h2><p>טקסט</p><h2 id="use">שיעורי בית</h2>
 <details class="q" id="use-1" open><summary>שאלה</summary><div class="qbody"><section class="question-statement" data-source="x"><p>נוסח</p></section>
 <details class="reveal formulas" data-sumit-formulas><summary>נוסחאות לשאלה</summary><ul class="flist"><li><p class="fname"><b>חוק</b> <span class="notsheet">לא בדף הנוסחאות</span></p><p class="fline">$$\\sum\\tau=I\\alpha$$</p><p class="fsays">קושר בין מומנט לתאוצה.</p><ul class="fsigns"><li><span class="fsign">$I$</span><span>מומנט ההתמד</span></li></ul></li></ul></details>
 <p>רקע ארוך לשאלה שצריך להתקפל לתוך כפתור אחד ולא להפריע לפני הרמז הראשון של השאלה הזו בכלל</p><details class="reveal"><summary>רמז 1</summary><p>רמז</p></details><details class="reveal"><summary>פתרון מלא</summary><p id="eq">מציבים $T_2-T_1=\\frac{I_g a}{r^2}$. מחלקים ב-$r$ ומקבלים $a=\\alpha R$, כאשר $m=10\\,\\mathrm{kg}$ והביטוי ב-$x^2+y^2+2xy=4z+7$ נשאר.</p></details></div></details></div></body></html>`);
 const b=await chromium.launch({channel:'msedge',headless:true});
 try{
  const errors=[],p=await b.newPage({viewport:{width:360,height:800}});p.on('pageerror',e=>errors.push(e.message));
  await p.goto(pathToFileURL(file).href);await p.waitForTimeout(600);
  const r=await p.evaluate(()=>{const f=document.querySelector('.formulas'),closed=!f.open;f.open=true;return {closed,order:[...f.parentNode.children].map(e=>e.classList[0]==='reveal'?e.classList[1]:e.classList[0]),katex:f.querySelectorAll('.katex').length,w:document.documentElement.scrollWidth}});
  assert.deepStrictEqual(r,{closed:true,order:['question-statement','formulas','prep','is-hint','is-solution'],katex:2,w:360});assert.deepStrictEqual(errors,[]);
  const e=await p.evaluate(()=>{document.querySelectorAll('details').forEach(d=>d.open=true);const q=document.getElementById('eq'),o=[...q.querySelectorAll('.own-line')];return {n:o.length,all:q.querySelectorAll('.sumit-math').length,after:o[0].nextSibling.nodeValue,block:getComputedStyle(o[0]).display,statement:document.querySelectorAll('.question-statement .own-line').length}});
  assert.deepStrictEqual(e,{n:1,all:5,after:'מחלקים ',block:'block',statement:0});
  const a=await b.newPage({viewport:{width:1200,height:800}});a.on('pageerror',e=>errors.push(e.message));
  await a.goto(pathToFileURL(path.join(root,'src/web/ui.html')).href+'?demo');
  const state=await a.evaluate(()=>{const B=$('viewerFormulas'),get=()=>[B.hidden,B.disabled,B.textContent];let sent;S.viewer={path:'D:\\x\\a.html',course:'קורס'};const say=(s,p='D:\\x\\a.html')=>{onMessage({type:'formulaState',path:p,state:s});return get()};
   const o=[get()[0],say('missing','D:\\x\\b.html')[0],say('missing'),say('busy'),say('')[0]];B.hidden=false;B.disabled=false;const old=host&&host.postMessage;if(host)host.postMessage=m=>sent=m;B.click();if(host)host.postMessage=old;return {o,sent}});
  assert.deepStrictEqual(state.o,[true,true,[false,false,'להוסיף נוסחאות לשאלות'],[false,true,'מוסיף נוסחאות…'],true]);
  if(state.sent)assert.strictEqual(state.sent.type+state.sent.course+state.sent.path,'addFormulasקורסD:\\x\\a.html');
  assert.deepStrictEqual(errors,[]);console.log('PASS: formulas box (closed, first under the question, math, 360px) and the button for older summaries'+(state.sent?'':' [message not checked]'));
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exit(1)});
