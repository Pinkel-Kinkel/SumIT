# Regressions found in the December 2026 QA. Runs the static helpers of the built app; no network, no AI.
$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot '..\dist\SumIT\SumIT.exe' | Resolve-Path
Add-Type -ReferencedAssemblies System.Web.Extensions, System.Core -TypeDefinition @'
using System; using System.Collections; using System.Collections.Generic; using System.Linq; using System.Reflection;
public static class QaRegressions {
  static Type T; static int n;
  static object Call(string name, params object[] a) { return T.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).Invoke(null, a); }
  static void Is(string what, object got, object want) { n++; if (!Equals(got, want)) throw new Exception(what + ": got " + got + ", expected " + want); }
  static int Missing(string html) { return ((ICollection)Call("MissingQuestionStatements", html)).Count; }
  public static string Run(string exe) {
    T = Assembly.LoadFile(exe).GetType("HitStudent");
    var js = new System.Web.Script.Serialization.JavaScriptSerializer();
    Func<string, string> back = tex => { var c = (IList)Call("CardsFromAnswer", "[{\"front\":\"q\",\"back\":\"" + tex + "\",\"tag\":\"t\"}]", js); return c.Count == 0 ? "(none)" : (string)((IDictionary)c[0])["back"]; };
    Is("stray escape", back(@"$\sin x$"), @"$\sin x$");
    Is("frac is not a form feed", back(@"$\frac{1}{2}$"), @"$\frac{1}{2}$");
    Is("theta is not a tab", back(@"$\theta$"), @"$\theta$");
    Is("already escaped", back(@"$\\frac{1}{2}$"), @"$\frac{1}{2}$");
    Is("real newline", back(@"a\nb"), "a\nb");
    Is("escaped quote", back("a\\\"b"), "a\"b");
    string card = "<details class=\"q\" id=\"q1\"><div class=\"question-statement\" data-source=\"p1\">{0}</div><details class=\"reveal\">x</details></details>";
    Is("nested div", Missing(card.Replace("{0}", "<div class=\"d\"><svg></svg></div><p>text</p>")), 0);
    Is("picture statement", Missing(card.Replace("{0}", "<img src=\"q.png\">")), 0);
    Is("empty statement", Missing(card.Replace("{0}", "<div> </div>")), 1);
    Is("no source", Missing(card.Replace(" data-source=\"p1\"", "").Replace("{0}", "text")), 1);
    Is("core in h2", Call("CoreWords", "<h2 id=\"core\">one two</h2><p>three $a b$ \\(c d\\) four</p><h2 id=\"use\">no no</h2>"), 4);
    Is("core in section", Call("CoreWords", "<section id=\"core\"><h2>one</h2><p>two</p></section><section id=\"use\"><h2>no</h2><p>no no</p></section>"), 2);
    string page = (string)Call("InsertInHead", "<!doctype html>\n<html dir=\"rtl\"><body>x</body></html>", "<meta>");
    Is("doctype stays first", page.StartsWith("<!doctype html>\n<html dir=\"rtl\"><meta>"), true);
    Is("before </head>", Call("InsertInHead", "<head><title>a</title></head>", "<meta>"), "<head><title>a</title><meta></head>");
    var index = new Dictionary<string, object> { { "publisherId", "A" } }; var other = new Dictionary<string, object> { { "publisherId", "B" } };
    var marks = new Dictionary<string, object> { { "A|1", "s1" } };
    Is("taken from this friend", Call("SyncSeen", marks, index, "1", "s1"), true);
    Is("not from another friend", Call("SyncSeen", marks, other, "1", "s2"), false);
    Is("sign-in link", Call("IsSignInUrl", "https://is.hit.ac.il/nidp/idff/sso"), true);
    Is("ordinary link", Call("IsSignInUrl", "https://www.youtube.com/watch?v=1"), false);
    Is("expired Claude sign-in", Call("IsSignInFailure", "Failed to authenticate: OAuth session expired and could not be refreshed"), true);
    Is("expired is an authentication failure", Call("FailureKind", "Failed to authenticate: OAuth session expired and could not be refreshed"), "authentication");
    Is("a usage limit is not a sign-in failure", Call("IsSignInFailure", "You've hit your session limit - resets 7pm"), false);
    Is("other errors are not sign-in failures", Call("IsSignInFailure", "File not found: exam.pdf"), false);
    var links = (IList)Call("ZoomLinksIn", "```\nhttps://hit-ac-il.zoom.us/rec/share/AAA.b1?from=hub\n```\nhttps://hit-ac-il.zoom.us/rec/share/AAA.b1 https://hit-ac-il.zoom.us/rec/share/CCC.d2?pwd=x1, https://evil.example/rec/share/z https://hit-ac-il.zoom.us/j/123");
    Is("pasted Zoom links", links.Count, 2);
    Is("passcode is kept", links[1], "https://hit-ac-il.zoom.us/rec/share/CCC.d2?pwd=x1");
    Is("a redirect through HIT does not open the window", Call("SignInStep", false, 3.0, false, false, false, true, -1.0), "wait");
    Is("a filled HIT sign-in is pressed", Call("SignInStep", true, 2.0, true, true, false, true, -1.0), "press");
    Is("not pressed twice", Call("SignInStep", true, 2.0, true, true, false, true, 4.0), "wait");
    Is("not pressed after a code was asked", Call("SignInStep", true, 6.0, true, true, false, false, -1.0), "show");
    Is("an empty form is shown to the student", Call("SignInStep", true, 6.0, true, false, false, true, -1.0), "show");
    Is("a code step after the press", Call("SignInStep", true, 9.0, false, false, false, true, 11.0), "code");
    return "PASS: " + n + " QA regression checks";
  }
}
'@
try { [QaRegressions]::Run($exe.Path) } catch { Write-Output $_.Exception.InnerException.Message; exit 1 }
