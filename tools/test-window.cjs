// The real app (a copy in build\test-window, with its own settings and study folder): the open summary must still be there
// after the window was minimized while something on the page moved. Opens a SumIT window for a few seconds.
const {chromium}=require('../build/test-tools/node_modules/playwright-core');
const {spawn,execFileSync}=require('child_process');
const fs=require('fs'),path=require('path'),assert=require('assert/strict');
const dir=path.resolve(__dirname,'../build/test-window'),app=path.join(dir,'app'),study=path.join(dir,'study'),port=9447;
const page=path.join(study,'בדיקה','הרצאות','הרצאה 1','סיכום.html');
const wait=ms=>new Promise(r=>setTimeout(r,ms));
// Shows / minimizes the app's window, or returns the size of the front panel (the summary) and of the whole window's page.
const PS=`param($id,$cmd)
Add-Type @'
using System; using System.Text; using System.Runtime.InteropServices;
public class W { public struct R { public int L,T,Ri,B; }
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int c);
[DllImport("user32.dll")] public static extern IntPtr GetTopWindow(IntPtr h);
[DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h,uint c);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out R r);
public static string Sizes(IntPtr h){ string s=""; IntPtr k=GetTopWindow(h); while(k!=IntPtr.Zero&&s.Split(' ').Length<3){ if(IsWindowVisible(k)){R r;GetWindowRect(k,out r);s+=(r.Ri-r.L)+" ";} k=GetWindow(k,2);} return s; } }
'@
$h=(Get-Process -Id $id).MainWindowHandle
if($cmd -eq 'min'){[void][W]::ShowWindow($h,6)}elseif($cmd -eq 'restore'){[void][W]::ShowWindow($h,9)}else{[W]::Sizes($h)}`;
(async()=>{
 fs.rmSync(dir,{recursive:true,force:true});fs.mkdirSync(path.dirname(page),{recursive:true});
 fs.cpSync(path.resolve(__dirname,'../dist/SumIT'),app,{recursive:true});
 fs.writeFileSync(path.join(dir,'w.ps1'),PS);
 fs.writeFileSync(page,'<!doctype html><html dir="rtl"><head><meta charset="utf-8"><title>x</title></head><body><h1>סיכום</h1></body></html>');
 fs.writeFileSync(path.join(app,'settings.json'),JSON.stringify({studyRoot:study,recordingsDir:path.join(dir,'rec'),aiProvider:'claude',autoSync:false,autoRecordings:false,autoUpdate:false,onboarded:true,remoteAccess:false,theme:'dark'}));
 fs.writeFileSync(path.join(app,'moodle-cache.json'),JSON.stringify({home:{name:'',events:[{id:7,name:'תרגיל שמור',course:'בדיקה',when:Math.floor(Date.now()/1000)+172800,url:''}]}}));
 const p=spawn(path.join(app,'SumIT.exe'),[],{env:{...process.env,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:'--remote-debugging-port='+port}});
 const win=c=>execFileSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(dir,'w.ps1'),String(p.pid),c]).toString().trim();
 let failed;
 try{
  let b,ui;
  for(let i=0;i<40&&!ui;i++){await wait(500);try{b=b||await chromium.connectOverCDP('http://127.0.0.1:'+port);ui=b.contexts().flatMap(c=>c.pages()).find(x=>x.url().includes('app.local'));}catch{}}
  assert.ok(ui,'the app opened');
  await ui.waitForFunction(()=>typeof openViewer==='function'&&S.ready.settings);
  const js=(f,a)=>ui.evaluate(f,a);
  // The saved week is on the screen without waiting for Moodle.
  await ui.waitForFunction(()=>S.events&&S.events.some(e=>e.id===7)&&$('deadlines').textContent.includes('תרגיל שמור'),null,{timeout:4000});
  const open=()=>js(x=>{S.course={name:'בדיקה',id:1};openViewer(x,'הרצאה 1',null,1,'בדיקה');},page);
  const shown=name=>{const [front,whole]=win('').split(' ').map(Number);assert.ok(front>300&&front<whole,name+': the summary is '+front+' wide in a window of '+whole);};
  await open();await wait(2000);await js(()=>$('viewerChat').click());await wait(500);shown('chat opened');
  win('min');await wait(500);await js(()=>{$('viewerChat').click();$('viewerChat').click();});await wait(400);win('restore');await wait(700);
  shown('the chat moved while the window was minimized');
  win('min');await wait(500);await js(()=>show('home'));await js(()=>show('sites'));await wait(600);win('restore');await wait(700);
  shown('the summary opened while the window was minimized');
  await js(()=>{const d=document.createElement('div');d.className='overlay';d.id='tst';document.body.append(d);});await wait(300);
  win('min');await wait(500);await js(()=>$('tst').remove());await wait(400);win('restore');await wait(700);
  shown('a message closed while the window was minimized');
  // Deleting, restoring and reordering lectures through the real app.
  const heard=(type)=>ui.waitForFunction(t=>window.heard&&window.heard.find(m=>m.type===t),type,{timeout:8000}).then(x=>x.jsonValue());
  await js(()=>{window.heard=[];const o=onMessage;onMessage=m=>{heard.push(m);o(m);};host.postMessage({type:'saveLecture',course:'בדיקה',num:1,title:'',date:'',due:''});host.postMessage({type:'saveLecture',course:'בדיקה',num:2,title:'שנייה',date:'',due:''});});
  await wait(500);await js(()=>host.postMessage({type:'deleteLecture',course:'בדיקה',num:1}));
  const gone=await heard('lectureDeleted');assert.equal(gone.error,false,gone.text);assert.ok(!fs.existsSync(page),'the lecture left the folder');
  await js(id=>host.postMessage({type:'restoreLecture',course:'בדיקה',id}),gone.id);
  const back=await heard('lectureRestored');assert.equal(back.error,false,back.text);assert.ok(fs.existsSync(page),'the lecture came back');
  await js(()=>host.postMessage({type:'organizeManual',course:'בדיקה',moves:[{from:1,to:2},{from:2,to:1}]}));
  const moved=await heard('organizeResult');assert.equal(moved.error,false,moved.text);assert.ok(!fs.existsSync(page)&&fs.existsSync(page.replace('הרצאה 1','הרצאה 2')),'the lectures changed places');
  console.log('window test passed');
 }catch(e){failed=e;}
 try{execFileSync('taskkill',['/PID',String(p.pid),'/T','/F'],{stdio:'ignore'});}catch{}
 if(failed){console.error(failed);process.exit(1);}
 process.exit(0);
})();
