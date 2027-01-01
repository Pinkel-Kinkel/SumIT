// A drawing cut from an exercise sheet is shown as light ink on the dark page; the sheet itself in the light theme and in print.
const {chromium}=require('../build/test-tools/node_modules/playwright-core'),fs=require('fs'),path=require('path'),assert=require('assert'),{pathToFileURL}=require('url');
const root=path.join(__dirname,'..'),out=path.join(root,'build','figures-test');
(async()=>{
 fs.mkdirSync(path.join(out,'.sumit-math'),{recursive:true});
 for(const f of ['study-book.js','study-book.css'])fs.copyFileSync(path.join(root,'src/web',f),path.join(out,'.sumit-math',f));
 const b=await chromium.launch({channel:'msedge',headless:true});
 try{
  const p=await b.newPage({viewport:{width:375,height:800}}),errors=[];p.on('pageerror',e=>errors.push(e.message));
  const pics=await p.evaluate(()=>{const make=f=>{const c=document.createElement('canvas');c.width=300;c.height=200;const g=c.getContext('2d');g.fillStyle='#fff';g.fillRect(0,0,300,200);f(g);return c.toDataURL()};
   return {line:make(g=>{g.fillStyle='#000';g.fillRect(50,90,200,20);g.fillStyle='#d00000';g.fillRect(50,150,50,20)}),grey:make(g=>{g.fillStyle='#bfbfbf';g.fillRect(20,20,260,160);g.fillStyle='#000';g.fillRect(50,90,200,6)}),photo:make(g=>{for(let x=0;x<300;x++){g.fillStyle=`hsl(${x},60%,${20+x/6}%)`;g.fillRect(x,0,1,200)}})}});
  const fig=(id,c,s)=>`<figure id="${id}" class="${c}"><img src="${s}" alt="ציור"><figcaption>ציור</figcaption></figure>`;
  const file=path.join(out,'page.html');
  fs.writeFileSync(file,`<!doctype html><html dir="rtl"><head><meta charset="utf-8"><link rel="stylesheet" href=".sumit-math/study-book.css"><script defer src=".sumit-math/study-book.js"></script></head><body><div class="wrap">${fig('line','screen source-figure',pics.line)}${fig('grey','screen source-figure',pics.grey)}${fig('photo','screen source-figure',pics.photo)}${fig('program','screen',pics.line)}</div></body></html>`);
  await p.goto(pathToFileURL(file).href);await p.waitForSelector('#grey img[data-ink-copy]',{state:'attached'});
  const look=()=>p.evaluate(()=>Object.fromEntries([...document.querySelectorAll('figure')].map(f=>[f.id,[...f.querySelectorAll('img')].filter(i=>getComputedStyle(i).display!=='none').map(i=>i.hasAttribute('data-ink-copy')?'ink':'paper').join()])));
  assert.deepStrictEqual(await look(),{line:'ink',grey:'ink',photo:'paper',program:'paper'});
  const box=()=>p.evaluate(()=>getComputedStyle(document.querySelector('#line img[data-ink-copy]')).backgroundColor);
  assert.strictEqual(await box(),'rgba(0, 0, 0, 0)');
  const px=await p.evaluate(()=>{const i=document.querySelector('#line img[data-ink-copy]'),c=document.createElement('canvas');c.width=i.naturalWidth;c.height=i.naturalHeight;const g=c.getContext('2d'),k=i.naturalWidth/300;g.drawImage(i,0,0);const at=(x,y)=>[...g.getImageData(x*k,y*k,1,1).data];return {paper:at(10,10),ink:at(150,100),red:at(75,160),w:document.documentElement.scrollWidth}});
  assert(px.paper[3]===0&&px.ink[3]>240&&Math.min(...px.ink.slice(0,3))>200&&px.red[0]>px.red[1]+60&&px.w<=375,JSON.stringify(px));
  await p.emulateMedia({media:'print'});assert.strictEqual((await look()).line,'paper');
  await p.emulateMedia({media:'screen'});await p.evaluate(()=>document.documentElement.setAttribute('data-theme','light'));assert.strictEqual((await look()).line,'paper');
  assert.deepStrictEqual(errors,[]);console.log('PASS: sheet drawings (dark ink copy, flat grey, photo and program screenshot kept, light theme, print, phone width)');
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exit(1)});
