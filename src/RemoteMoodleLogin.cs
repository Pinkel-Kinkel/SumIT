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

    async void RemoteMoodleLogin(string type, Dictionary<string, object> m, string clientId)
    {
        if (string.IsNullOrEmpty(clientId) || moodle == null || moodle.CoreWebView2 == null) return;
        var web = moodle.CoreWebView2;
        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        try
        {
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
