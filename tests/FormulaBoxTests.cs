using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Web.Script.Serialization;

partial class HitStudent
{
    // FormulaBoxTests.exe prompt <page> : the instructions for one page; add <page> <json> <out page> : the page with the boxes.
    internal static int FormulaTests(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        if (args.Length == 4 && args[0] == "add")
        {
            string page = File.ReadAllText(args[1], Encoding.UTF8);
            string made = AddFormulaBoxes(page, js.Deserialize<Dictionary<string, object>>(File.ReadAllText(args[2], Encoding.UTF8)));
            File.WriteAllText(args[3], made, new UTF8Encoding(false));
            Console.WriteLine("left: " + string.Join(", ", QuestionsWithoutFormulas(made))); return 0;
        }
        if (args.Length == 2 && args[0] == "missing") { Console.WriteLine(string.Join(", ", QuestionsWithoutFormulas(File.ReadAllText(args[1], Encoding.UTF8)))); return 0; }
        if (args.Length == 1 && args[0] == "rules") { Console.WriteLine(FormulaRules); return 0; }
        if (args.Length == 2 && args[0] == "real")      // the whole step with the real AI, on a page of a course copy
        {
            using (var live = new HitStudent(new[] { "--demo" }))
            {
                var window = live.Handle; live.claudeLoggedIn = true; live.settings["studyRoot"] = args[1].Substring(0, args[1].IndexOf("\\הרצאות\\")).Substring(0, args[1].Substring(0, args[1].IndexOf("\\הרצאות\\")).LastIndexOf('\\'));
                string owner = live.CourseOfPage(args[1]); var clock = System.Diagnostics.Stopwatch.StartNew();
                Console.WriteLine("course=" + owner + " sheets=" + string.Join("|", live.FormulaSheets(owner)));
                var asking = live.AskForFormulas("formulas|" + owner, owner, args[1], t => { });
                while (!asking.IsCompleted) { System.Windows.Forms.Application.DoEvents(); System.Threading.Thread.Sleep(30); }
                Console.WriteLine((asking.Result.Error ? "ERROR " : "") + asking.Result.Provider + " " + clock.Elapsed + "\n" + asking.Result.Text + "\nleft=" + string.Join(",", QuestionsWithoutFormulas(File.ReadAllText(args[1])))); return 0;
            }
        }
        int failed = 0; Action<string, bool> check = (name, ok) => { Console.WriteLine((ok ? "PASS: " : "FAIL: ") + name); if (!ok) failed++; };
        Func<string, string> card = id => "<details class=\"q\" id=\"" + id + "\"><summary>x</summary><div class=\"qbody\"><section class=\"question-statement\" data-source=\"a\"><div>שאלה $x<1$</div></section>\n<p>רקע</p><details class=\"reveal\"><summary>פתרון</summary>f</details></div></details>\n";
        string html = "<html><body>" + card("a") + card("b") + card("c") + card("d") + "</body></html>";
        check("every question is missing at first", string.Join(",", QuestionsWithoutFormulas(html)) == "a,b,c,d");
        Func<string, string> row = f => "{\"name\":\"חוק <b>\",\"f\":" + js.Serialize(f) + ",\"says\":\"$a<b$ הוא סימן של משהו\",\"symbols\":[{\"s\":\"a\",\"is\":\"אורך\"}],\"sheet\":true}";
        Func<string, string, Dictionary<string, object>> answer = (sheet, q) => js.Deserialize<Dictionary<string, object>>("{\"sheet\":" + js.Serialize(sheet) + ",\"questions\":{" + q + "}}");
        string made1 = AddFormulaBoxes(html, answer("מבחנים/דף נוסחאות.pdf", "\"a\":[" + row("$$a<\\frac{b}{c}$$") + "," + row("x").Replace("true", "false") + "],\"b\":[],\"c\":[" + row("\\frac{1}{2") + "],\"zzz\":[" + row("x") + "]"));
        check("good ones go in, a broken formula waits", string.Join(",", QuestionsWithoutFormulas(made1)) == "c,d");
        check("right under the question, before the background", made1.Contains("</div></section>\n<details class=\"reveal formulas\" data-sumit-formulas>") && made1.IndexOf("data-sumit-formulas") < made1.IndexOf("<p>רקע</p>"));
        check("text is escaped and marked", made1.Contains("$$a&lt;\\frac{b}{c}$$") && made1.Contains("חוק &lt;b&gt;") && made1.Contains("class=\"insheet\"") && made1.Contains("class=\"notsheet\"") && made1.Contains("לפי הקובץ: דף נוסחאות<"));
        check("a question without formulas is marked and gets no box", made1.Contains("id=\"b\" data-formulas=\"none\">") && made1.Split(new[] { "data-sumit-formulas" }, StringSplitOptions.None).Length == 2);
        check("a second time changes nothing", AddFormulaBoxes(made1, answer("x", "\"a\":[" + row("y") + "],\"b\":[" + row("y") + "]")) == made1);
        string none = AddFormulaBoxes(html, answer("", "\"a\":[" + row("x") + "]"));
        check("no sheet in the course: said once, no claims", none.Contains("לא נמצא דף נוסחאות") && !none.Contains("insheet") && !none.Contains("notsheet"));
        check("removing the boxes gives the old page", System.Text.RegularExpressions.Regex.Replace(made1, "\n<details class=\"reveal formulas\"[\\s\\S]*?</details>| data-formulas=\"none\"", "") == html);
        check("a formula without its symbols explained waits", AddFormulaBoxes(html, answer("", "\"a\":[" + row("x").Replace("[{\"s\":\"a\",\"is\":\"אורך\"}]", "[]") + "]")) == html);
        check("a symbol written as text becomes a symbol", SymbolsInText("בדף: I_CM, $a_r$ ו-v_0") == "בדף: $I_{\\mathrm{CM}}$, $a_r$ ו-$v_{0}$" && SymbolsInText("בדף הנוסחאות: \\lambda, $\\mu$") == "בדף הנוסחאות: $\\lambda$, $\\mu$" && SymbolsInText("בדף: \\theta_0") == "בדף: $\\theta_{0}$" && SymbolsInText("בדף: \\vec{v}_{12}; \\vec{i}") == "בדף: $\\vec{v}_{12}$; $\\vec{i}$" && SymbolsInText("בדף: v_0\\sin\\theta_0") == "בדף: $v_{0}\\sin\\theta_{0}$");
        check("a strange answer is ignored", AddFormulaBoxes(html, answer("", "\"a\":5,\"b\":[7],\"c\":[{\"f\":\"x\"}]")) == html);
        check("complete questions still pass", MissingQuestionStatements(made1).Count == 0 && MissingStatementFigures(made1).Count == 0);

        // The file on disk, through the app.
        string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data-" + Guid.NewGuid().ToString("N"));
        var app = (HitStudent)FormatterServices.GetUninitializedObject(typeof(HitStudent));
        typeof(HitStudent).GetField("settings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(app, new Dictionary<string, object> { { "studyRoot", root } }); typeof(HitStudent).GetField("json", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(app, js);
        try
        {
            string page = app.StudyPagePath("קורס", 3); Directory.CreateDirectory(Path.GetDirectoryName(page)); File.WriteAllText(page, html);
            string file = app.FormulaFile("קורס", page); Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, "not json"); check("a broken file leaves the page", app.ApplyFormulaFile("קורס", page) == 4 && File.ReadAllText(page) == html && !File.Exists(file));
            File.WriteAllText(file, js.Serialize(answer("", "\"a\":[" + row("x") + "]")));
            check("the file goes into the page once", app.ApplyFormulaFile("קורס", page) == 3 && File.ReadAllText(page) == none && !File.Exists(file));
            string exams = Path.Combine(app.CourseDir("קורס"), Exams, "CS24"); Directory.CreateDirectory(exams);
            File.WriteAllText(Path.Combine(exams, "דף נוסחאות.pdf"), "x"); File.WriteAllText(Path.Combine(exams, "..", "Formulas_new.pdf"), "x"); File.WriteAllText(Path.Combine(exams, "..", "מבחן.pdf"), "x");
            check("formula sheets are found, the course's own first", string.Join("|", app.FormulaSheets("קורס").Select(Path.GetFileName)) == "Formulas_new.pdf|דף נוסחאות.pdf");
            // The sheet of the course: found, read once, replaced, or declared as missing.
            check("the right sheet is chosen", BestFormulaSheet(new[] { "מבחנים/CS24/דף נוסחאות למבחן סוף.pdf", "מבחנים/Special Formulas_new.pdf", "מבחנים/ODE2020_C_A_with_formulae.pdf", "הרצאות/Lecture10 Laplace formulas.pdf", "מבחנים/Formulas_new.pdf" }) == "מבחנים/Formulas_new.pdf" && BestFormulaSheet(new string[0]) == "");
            string sheet = app.FormulaSheetOf("קורס"), text = Path.Combine(app.CourseDir("קורס"), SheetTextRel); Directory.CreateDirectory(Path.GetDirectoryName(text));
            check("a sheet that was not read yet", sheet == "מבחנים/Formulas_new.pdf" && app.FormulaSheetText("קורס") == "" && app.FormulaSheetForChat("קורס").Contains("עוד לא נקרא"));
            File.WriteAllText(text, SheetMark(Path.Combine(app.CourseDir("קורס"), sheet)) + "\n$F=ma$");
            check("its text goes to the chat, its path to the writer", app.FormulaSheetForChat("קורס").Contains("$F=ma$") && app.FormulaSheetContext("קורס").Contains(sheet) && app.FormulaInstructions("קורס", page).Contains(sheet));
            var meta = app.LoadMeta("קורס"); meta["formulaSheet"] = "מבחנים/CS24/דף נוסחאות.pdf"; app.SaveMeta("קורס", meta);
            check("another sheet: the old text is not used", app.FormulaSheetOf("קורס").EndsWith("CS24/דף נוסחאות.pdf") && app.FormulaSheetText("קורס") == "");
            meta["formulaSheet"] = "../x.pdf"; app.SaveMeta("קורס", meta); check("only inside the course", app.FormulaSheetOf("קורס") == "מבחנים/Formulas_new.pdf");
            meta["noFormulaSheet"] = true; app.SaveMeta("קורס", meta);
            check("an exam without a sheet", app.FormulaSheetOf("קורס") == "" && app.FormulaSheetContext("קורס").Contains("אין דף נוסחאות במבחן"));
            check("a sheet text is checked", SheetTextProblem("$a$ $b$ $c$") == "" && SheetTextProblem("$a$ $b$") != "" && SheetTextProblem("$a$ $b$ $c$ $") != "");
            // A part that works out again what an earlier part found.
            Func<string, string, string, string> part = (id, title, body) => "<details class=\"q\" id=\"" + id + "\"><summary>" + title + "</summary><div class=\"qbody\"><details class=\"reveal\"><summary>רמז 1</summary><p>x</p></details><details class=\"reveal\"><summary>פתרון מלא</summary>" + body + "</details></div></details>";
            string first = part("a1", "שאלה 9.3(א): מתיחות", "<div class=\"step\"><p>$Mg-T=Ma$</p><p>$T=\\tfrac12Ma$</p><p>$Mg=\\tfrac32Ma$, ולכן $a=\\tfrac23g$</p><div class=\"result\">$T=\\dfrac{Mg}{3}$</div></div>");
            string again = "<div class=\"step\"><p>ניוטון: $Mg-T=Ma$. מומנט: $TR=\\tfrac12MR^2\\alpha$. מהמומנט: $T=\\tfrac12Ma$ ולכן $a=\\tfrac23g$.</p></div><div class=\"step\"><p>$\\alpha=\\dfrac aR$</p><div class=\"result\">$\\alpha=\\dfrac{2g}{3R}$</div></div><figure id=\"f\"><svg></svg></figure>";
            string shortPart = "<p><b>מסעיף א:</b> $a=\\tfrac23g$.</p><div class=\"step\"><p>$$\\alpha=\\dfrac aR$$</p><div class=\"result\">$\\alpha=\\dfrac{2g}{3R}$</div></div>[[figure 1]]";
            string doubled = first + part("a2", "שאלה 9.3(ב): תאוצה זוויתית", again) + part("b1", "שאלה 9.4(א): אחרת", again);
            check("a repeated computation is found, only inside its question", string.Join(",", RepeatedParts(doubled).Keys) == "a2");
            check("a part that says where the value came from is fine", RepeatedParts(first + part("a2", "שאלה 9.3(ב): x", shortPart.Replace("[[figure 1]]", ""))).Count == 0);
            check("a good rewrite passes", RewrittenPartProblem(again, shortPart) == "");
            check("bad rewrites do not", new[] { "", shortPart.Replace("3R", "5R"), shortPart + "<script>x</script>", shortPart.Replace("</p>", ""), shortPart.Replace("[[figure 1]]", ""), shortPart + "$", again.Replace("<figure id=\"f\"><svg></svg></figure>", "[[figure 1]] עוד ועוד") }.All(b => RewrittenPartProblem(again, b) != ""));
            string fixedPage = doubled; int applied = ApplyRewrittenParts(ref fixedPage, new Dictionary<string, object> { { "a2", shortPart }, { "b1", shortPart }, { "a1", 5 } }, new[] { "a2" });
            check("it goes in, with its drawing, and nothing else changes", applied == 1 && RepeatedParts(fixedPage).Count == 0 && fixedPage.StartsWith(first) && fixedPage.EndsWith(part("b1", "שאלה 9.4(א): אחרת", again)) && fixedPage.Contains("<svg></svg></figure>\n</details></div></details>"));
            if (args.Length > 0) foreach (string real in args) { var hits = RepeatedParts(File.ReadAllText(real)); Console.WriteLine(PartCards(File.ReadAllText(real)).Count + " parts, " + hits.Count + " repeated: " + string.Join(" | ", hits.Select(h => h.Key + " " + h.Value))); }
            check("the course of a page", app.CourseOfPage(page) == "קורס" && app.CourseOfPage("C:\\x\\y.html") == null);
        }
        finally { try { Directory.Delete(root, true); } catch { } }
        Console.WriteLine(failed == 0 ? "PASS: formula boxes" : failed + " failed"); return failed == 0 ? 0 : 1;
    }
}
static class FormulaBoxTests { [STAThread] static int Main(string[] args) { return HitStudent.FormulaTests(args); } }
