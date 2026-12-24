using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Signing in to Moodle again by itself. HIT's sign-in (is.hit.ac.il) ends the session every so often even though
// the heartbeat keeps Moodle busy. The Moodle WebView keeps the student's saved user name and password (the
// browser's own password manager, the same one that fills the page when the student signs in by hand), so when the
// sign-in page comes back already filled, SumIT presses its sign-in button with a real (trusted) click.
// SumIT never reads or stores the password. A wrong password or an extra step (a code) stops the automatic tries
// until the student signs in once by hand.
partial class HitStudent
{
    DateTime lastAutoLogin = DateTime.MinValue;
    bool autoLoginBlocked;

    const string AutoLoginProbeScript = @"(function(){
  function vis(e){ if(!e) return false; var r=e.getBoundingClientRect(); var st=getComputedStyle(e); return r.width>0&&r.height>0&&st.visibility!=='hidden'&&st.display!=='none'; }
  var pass=[].slice.call(document.querySelectorAll('input[type=password]')).filter(vis)[0];
  if(!pass) return {form:false};
  var root=pass.form||document;
  var texts=[].slice.call(root.querySelectorAll('input')).filter(function(e){ var t=(e.type||'text').toLowerCase(); return vis(e)&&(t==='text'||t==='email'||t==='tel'); });
  var user=null; for(var i=0;i<texts.length;i++){ if(texts[i].compareDocumentPosition(pass)&Node.DOCUMENT_POSITION_FOLLOWING) user=texts[i]; }
  if(!user) user=texts[0]||null;
  var filled=false; try{ filled=pass.matches(':-webkit-autofill')||pass.value.length>0; }catch(e){ filled=pass.value.length>0; }
  var errs=[].slice.call(document.querySelectorAll('[role=alert],.alert-danger,.alert-error,.loginerrors,.error,.errormessage,#loginerrormessage')).filter(vis);
  var error=errs.map(function(e){return (e.innerText||'').trim();}).filter(Boolean).join(' ').slice(0,200);
  var btns=[].slice.call(root.querySelectorAll('button,input[type=submit],input[type=image]')).filter(vis);
  var btn=btns.filter(function(b){ return (b.type||'').toLowerCase()==='submit'; })[0]
    ||btns.filter(function(b){ return /login|log in|sign in|כניסה|התחבר/i.test((b.innerText||b.value||'')); })[0];
  if(btn) btn.scrollIntoView({block:'center'});
  var r=btn?btn.getBoundingClientRect():null;
  return {form:true, user:!!(user&&user.value), filled:filled, error:error, button:!!btn, x:r?r.left+r.width/2:0, y:r?r.top+r.height/2:0};
})()";

    async Task CdpClick(Microsoft.Web.WebView2.Core.CoreWebView2 web, double x, double y)
    {
        string xy = "\"x\":" + x.ToString("0.##", CultureInfo.InvariantCulture) + ",\"y\":" + y.ToString("0.##", CultureInfo.InvariantCulture);
        await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", "{\"type\":\"mouseMoved\"," + xy + "}");
        await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", "{\"type\":\"mousePressed\"," + xy + ",\"button\":\"left\",\"buttons\":1,\"clickCount\":1}");
        await web.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", "{\"type\":\"mouseReleased\"," + xy + ",\"button\":\"left\",\"clickCount\":1}");
    }

    async Task<Dictionary<string, object>> ProbeLoginPage(Microsoft.Web.WebView2.WinForms.WebView2 view = null)
    {
        try
        {
            string raw = await (view ?? moodle).CoreWebView2.ExecuteScriptAsync(AutoLoginProbeScript);
            return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(raw) ?? new Dictionary<string, object>();
        }
        catch { return new Dictionary<string, object>(); }
    }

    bool AutoLoginAllowed()
    {
        DateTime pausedUntil;
        return !autoLoginBlocked && !(DateTime.TryParse(Str(settings, "autoLoginPausedUntil"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out pausedUntil) && DateTime.UtcNow < pausedUntil);
    }

    // What to do while a Zoom recording is not open yet. HIT can ask for its sign-in before every recording: when the
    // browser has filled the saved password SumIT presses the button (once for a recording), and the window is shown
    // only when the page really waits for the student. settled = seconds on this page; pressed = seconds since the press, or -1.
    internal static string SignInStep(bool hitPage, double settled, bool form, bool filled, bool error, bool allowed, double pressed)
    {
        if (!hitPage) return settled > 12 ? "show" : "wait";                 // passing through a redirect
        if (pressed >= 0) return pressed < 10 ? "wait" : error || form ? "failed" : "code";
        if (settled < 1.5) return "wait";
        if (form && filled && !error && allowed) return "press";
        return settled > 5 ? "show" : "wait";                                  // the password is filled a moment after loading
    }

    // Called by the heartbeat (which holds moodleLock) when Moodle shows its sign-in page. True when signed in again.
    async Task<bool> TryAutoMoodleLogin()
    {
        if (autoLoginBlocked || moodle == null || moodle.CoreWebView2 == null) return false;
        // After HIT asked for an SMS code, no automatic press for 12 hours (kept across restarts): each press sends a code.
        DateTime pausedUntil;
        if (DateTime.TryParse(Str(settings, "autoLoginPausedUntil"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out pausedUntil) && DateTime.UtcNow < pausedUntil) return false;
        if (DateTime.UtcNow - lastAutoLogin < TimeSpan.FromMinutes(3)) return false;
        // The browser fills the saved password a moment after the page loads.
        Dictionary<string, object> p = null;
        for (int i = 0; i < 6; i++)
        {
            p = await ProbeLoginPage();
            if (Bool(p, "form") && Bool(p, "filled") && Bool(p, "user") && Bool(p, "button")) break;
            await Task.Delay(500);
        }
        if (p == null || !Bool(p, "form") || !Bool(p, "filled") || !Bool(p, "user") || !Bool(p, "button")) { Diagnostic("moodleAutoLogin", "", "not-filled"); return false; }
        if (Str(p, "error").Length > 0) { autoLoginBlocked = true; Diagnostic("moodleAutoLogin", "", "page-error"); return false; }
        lastAutoLogin = DateTime.UtcNow;
        double x = 0, y = 0;
        try { x = Convert.ToDouble(p["x"], CultureInfo.InvariantCulture); y = Convert.ToDouble(p["y"], CultureInfo.InvariantCulture); } catch { }
        await Task.Delay(300);
        await CdpClick(moodle.CoreWebView2, x, y);
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < 25)
        {
            await Task.Delay(700);
            string src = moodle.Source == null ? "" : moodle.Source.ToString();
            if (src.StartsWith(MoodleBase, StringComparison.OrdinalIgnoreCase) && src.IndexOf("/login", StringComparison.OrdinalIgnoreCase) < 0)
            {
                try
                {
                    if (await MoodleReady()) { await EvalAsync(moodle, Ajax("core_session_touch", "{}"), 15000); Diagnostic("moodleAutoLogin", "", "ok"); return true; }
                }
                catch { }
            }
        }
        // Still on a sign-in page: a wrong saved password, or a step that needs the student (a code). Stop trying.
        var after = await ProbeLoginPage();
        // Either way stop: an extra step is usually an SMS code, and pressing again would send the student another one.
        autoLoginBlocked = true;
        if (!Bool(after, "form")) { settings["autoLoginPausedUntil"] = DateTime.UtcNow.AddHours(12).ToString("o", CultureInfo.InvariantCulture); SaveSettings(); }
        Diagnostic("moodleAutoLogin", "", Bool(after, "form") ? "still-login" : "extra-step");
        return false;
    }
}
