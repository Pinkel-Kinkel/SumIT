using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

partial class HitStudent
{
    // Signing in to Moodle from a phone or tablet: the sign-in page stays in the PC's Moodle WebView (so the
    // session lands where SumIT uses it); the phone sees it as pictures and drives it with taps, typing and keys.
    bool remoteLoginFrameBusy;

    static double MsgNum(Dictionary<string, object> m, string key)
    {
        object v;
        if (m == null || !m.TryGetValue(key, out v) || v == null) return 0;
        try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return 0; }
    }

    static string Inv(double d) { return d.ToString("0.##", CultureInfo.InvariantCulture); }

    // Runs inside the sign-in page. Never returns the password.
    const string RemoteLoginPageScript = @"function(a){
  function vis(e){ if(!e) return false; var r=e.getBoundingClientRect(); var st=getComputedStyle(e); return r.width>0&&r.height>0&&st.visibility!=='hidden'&&st.display!=='none'; }
  var pass=[].slice.call(document.querySelectorAll('input[type=password]')).filter(vis)[0];
  var res={form:!!pass,user:'',error:'',submitted:false};
  var errs=[].slice.call(document.querySelectorAll('[role=alert],.alert-danger,.alert-error,.loginerrors,.error,.errormessage,#loginerrormessage,.validation-summary-errors,.field-validation-error')).filter(vis);
  res.error=errs.map(function(e){return (e.innerText||'').trim();}).filter(Boolean).join(' ').slice(0,300);
  if(!pass) return res;
  var root=pass.form||document;
  var texts=[].slice.call(root.querySelectorAll('input')).filter(function(e){ var t=(e.type||'text').toLowerCase(); return vis(e)&&(t==='text'||t==='email'||t==='tel'); });
  var user=null; for(var i=0;i<texts.length;i++){ if(texts[i].compareDocumentPosition(pass)&Node.DOCUMENT_POSITION_FOLLOWING) user=texts[i]; }
  if(!user) user=texts[0]||null;
  if(user) res.user=user.value||'';
  if(!a.submit) return res;
  function set(e,v){ var d=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value'); e.focus(); d.set.call(e,v); e.dispatchEvent(new Event('input',{bubbles:true})); e.dispatchEvent(new Event('change',{bubbles:true})); }
  if(user&&a.user) set(user,a.user);
  set(pass,a.pass||'');
  var btns=[].slice.call(root.querySelectorAll('button,input[type=submit],input[type=image],a')).filter(vis);
  var btn=btns.filter(function(b){ return (b.type||'').toLowerCase()==='submit'; })[0]
    ||btns.filter(function(b){ return /login|log in|sign in|כניסה|התחבר/i.test((b.innerText||b.value||'')); })[0];
  setTimeout(function(){ if(btn) btn.click(); else if(pass.form){ if(pass.form.requestSubmit) pass.form.requestSubmit(); else pass.form.submit(); } },50);
  res.submitted=true; res.error=''; return res;
}";

    async void RemoteMoodleLogin(string type, Dictionary<string, object> m, string clientId)
    {
        if (string.IsNullOrEmpty(clientId) || moodle == null || moodle.CoreWebView2 == null) return;
        var web = moodle.CoreWebView2;
        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        try
        {
            if (type == "moodleLoginCancel") { moodleCancelled = true; return; }   // closed on the phone: stop waiting, free the PC
            if (type == "moodleLoginFrame")
            {
                if (remoteLoginFrameBusy) return;
                remoteLoginFrameBusy = true;
                try
                {
                    var lm = js.Deserialize<Dictionary<string, object>>(await web.CallDevToolsProtocolMethodAsync("Page.getLayoutMetrics", "{}"));
                    object vpo;
                    if (!lm.TryGetValue("cssLayoutViewport", out vpo)) vpo = lm["layoutViewport"];
                    var vp = (Dictionary<string, object>)vpo;
                    var shot = js.Deserialize<Dictionary<string, object>>(await web.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", "{\"format\":\"jpeg\",\"quality\":60}"));
                    string host = "";
                    try { host = moodle.Source.Host; } catch { }
                    SendToRemoteClient(clientId, new
                    {
                        type = "moodleLoginFrame",
                        image = "data:image/jpeg;base64," + (string)shot["data"],
                        w = MsgNum(vp, "clientWidth"),
                        h = MsgNum(vp, "clientHeight"),
                        host = host
                    });
                }
                finally { remoteLoginFrameBusy = false; }
            }
            else if (type == "moodleLoginInfo" || type == "moodleLoginSubmit")
            {
                // The simple form on the phone: find the user and password fields on the PC's sign-in page, report
                // what is there (and any error the page shows), or fill them and press the page's own sign-in button.
                string args = type == "moodleLoginSubmit"
                    ? "{submit:true,user:" + js.Serialize(Str(m, "user")) + ",pass:" + js.Serialize(Str(m, "pass")) + "}"
                    : "{submit:false}";
                string raw = await web.ExecuteScriptAsync("(" + RemoteLoginPageScript + ")(" + args + ")");
                Dictionary<string, object> r = null;
                try { r = js.Deserialize<Dictionary<string, object>>(raw); } catch { }
                if (r == null) r = new Dictionary<string, object>();
                string host = "";
                try { host = moodle.Source.Host; } catch { }
                SendToRemoteClient(clientId, new
                {
                    type = "moodleLoginInfo",
                    form = Bool(r, "form"),
                    user = Str(r, "user"),
                    error = Str(r, "error"),
                    submitted = Bool(r, "submitted"),
                    host = host
                });
            }
            else if (type == "moodleLoginTap")
            {
                string xy = "\"x\":" + Inv(MsgNum(m, "x")) + ",\"y\":" + Inv(MsgNum(m, "y"));
                await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", "{\"type\":\"mouseMoved\"," + xy + "}");
                await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", "{\"type\":\"mousePressed\"," + xy + ",\"button\":\"left\",\"buttons\":1,\"clickCount\":1}");
                await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", "{\"type\":\"mouseReleased\"," + xy + ",\"button\":\"left\",\"clickCount\":1}");
            }
            else if (type == "moodleLoginScroll")
            {
                await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", "{\"type\":\"mouseWheel\",\"x\":" + Inv(MsgNum(m, "x")) + ",\"y\":" + Inv(MsgNum(m, "y")) + ",\"deltaX\":0,\"deltaY\":" + Inv(MsgNum(m, "dy")) + "}");
            }
            else if (type == "moodleLoginType")
            {
                string text = Str(m, "text");
                if (!string.IsNullOrEmpty(text) && text.Length <= 500)
                    await web.CallDevToolsProtocolMethodAsync("Input.insertText", "{\"text\":" + js.Serialize(text) + "}");
            }
            else if (type == "moodleLoginKey")
            {
                string key = Str(m, "key");
                int code; string text = null;
                if (key == "Enter") { code = 13; text = "\\r"; }
                else if (key == "Backspace") code = 8;
                else if (key == "Tab") code = 9;
                else return;
                string common = "\"key\":\"" + key + "\",\"code\":\"" + key + "\",\"windowsVirtualKeyCode\":" + code + ",\"nativeVirtualKeyCode\":" + code;
                await web.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent", "{\"type\":\"" + (text != null ? "keyDown" : "rawKeyDown") + "\"," + common + (text != null ? ",\"text\":\"" + text + "\"" : "") + "}");
                await web.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent", "{\"type\":\"keyUp\"," + common + "}");
            }
        }
        catch { }
    }
}
