using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// "Formulas for this question": a closed box under every question, like a hint. Each formula has a name, what every
// symbol in it means, and whether the student gets it in the exam's formula sheet or has to remember it.
// The AI writes only a small JSON file; the app checks it and puts the boxes in the page, so the page itself is never at risk.
partial class HitStudent
{
    const string FormulaRules =
        "לכל שאלה: הנוסחאות שהפתרון שלה באמת משתמש בהן, 1 עד 6, לפי סדר השימוש. קרא את הפתרון המלא בדף לפני שאתה בוחר. כשאותו דבר כתוב בדף הנוסחאות, כתוב את הצורה שבדף.\n"
        + "- name: שם קצר בעברית ('החוק השני של ניוטון לסיבוב').\n"
        + "- f: הנוסחה הכללית ב-LaTeX, בלי סימני $, בלי עברית ובלי מילים באנגלית (תנאי במילים נכנס ל-says). לא הצבה של מספרי השאלה, לא שלב מהפתרון ולא התשובה.\n"
        + "- says: משפט אחד קצר בעברית פשוטה, עד 20 מילים: מה הנוסחה אומרת ומתי משתמשים בה. בלי פירוט הסימנים.\n"
        + "- symbols: כל סימן שמופיע בנוסחה, לפי הסדר: s הוא הסימן ב-LaTeX בלי $, is הוא מה שהוא מסמן, ב-2 עד 8 מילים, עם יחידות אם יש ('המרחק מציר הסיבוב, במטרים'). אף סימן לא חסר, גם כשהוא נראה מובן מאליו. סימון של פעולה (כמו \\sum, \\int, d/dt) מסבירים כשהוא לא פשוט. השתמש באותם סימנים שמופיעים בפתרון; אם בדף הנוסחאות הסימן אחר, הוסף 'בדף הנוסחאות: R'.\n"
        + "- sheet: true אם הנוסחה כתובה בדף הנוסחאות של המבחן (גם בסימנים אחרים או בצורה שקולה שרואים מיד), false אם היא לא שם וצריך לזכור או לפתח אותה. אם אפשר לקבל אותה בקלות מנוסחה שכן בדף, כתוב false וציין ב-says איך.\n"
        + "- מותר גם משפט, הגדרה או כלל שהפתרון נשען עליו (למשל מבחן ההשוואה), כשאפשר לכתוב אותו כנוסחה. אל תגלה את דרך הפתרון: בלי 'קודם מציבים' ובלי 'בשאלה הזו'.\n"
        + "- שאלה שלא צריך בה שום נוסחה מקבלת רשימה ריקה [].\n";

    static string FormulaFileRel(string page)
    {
        // One file per page: the lecture's folder name, or the exam page.
        string lecture = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(page)) ?? "");
        return SumitDir + "/formulas/" + (Path.GetFileName(page) == ExamPrepPage ? "exam" : lecture) + ".json";
    }
    string FormulaFile(string course, string page) { return Path.Combine(CourseDir(course), FormulaFileRel(page).Replace('/', '\\')); }

    // Every file that may be the exam's formula sheet; the AI opens them and decides.
    List<string> FormulaSheets(string course)
    {
        string root = CourseDir(course);
        var found = new List<string>();
        foreach (string dir in new[] { Path.Combine(root, SheetFolder), Path.Combine(root, Exams), Path.Combine(root, SumitDir, "discovery"), Path.Combine(root, "הרצאות") })
        {
            if (!Directory.Exists(dir)) continue;
            try
            {
                found.AddRange(Directory.GetFiles(dir, "*.pdf", SearchOption.AllDirectories)
                    .Where(f => Regex.IsMatch(Path.GetFileName(f), @"נוסחאות|נוסחאון|formula", RegexOptions.IgnoreCase) && f.IndexOf("\\order\\", StringComparison.OrdinalIgnoreCase) < 0)
                    .OrderBy(f => f.IndexOf("CS24", StringComparison.OrdinalIgnoreCase) >= 0));
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        return found.GroupBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).Select(g => g.First().Substring(root.Length + 1).Replace('\\', '/')).Take(8).ToList();
    }

    string FormulaInstructions(string course, string page)
    {
        string chosen = FormulaSheetOf(course);
        bool none = Bool(LoadMeta(course), "noFormulaSheet");
        var sheets = none ? new List<string>() : FormulaSheets(course);
        return "כתוב את הקובץ \"" + FormulaFileRel(page) + "\" (JSON תקין ב-UTF-8, צור את התיקייה אם צריך). האפליקציה בונה ממנו בכל שאלה כפתור 'נוסחאות לשאלה'; אל תוסיף כפתור כזה בדף בעצמך.\n"
            + "מבנה: {\"sheet\":\"שם הקובץ של דף הנוסחאות, או ריק אם אין\",\"questions\":{\"<id של details.q>\":[{\"name\":\"...\",\"f\":\"\\\\sum \\\\tau = I\\\\alpha\",\"says\":\"...\",\"symbols\":[{\"s\":\"I\",\"is\":\"...\"}],\"sheet\":true}]}}\n"
            + FormulaRules
            + (none ? "במבחן בקורס הזה אין דף נוסחאות: השאר את \"sheet\" הראשי ריק.\n"
                : chosen.Length > 0 ? "דף הנוסחאות של המבחן הוא \"" + chosen + "\". " + "התוכן שלו כטקסט: \"" + SheetTextRel + "\". קרא אותו ולפיו קבע sheet. אם הקובץ לא קיים, פתח את הדף כתמונות (scripts/render.py) וקרא נוסחה אחר נוסחה, כי הטקסט של נוסחאות ב-PDF יוצא משובש.\n"
                : sheets.Count == 0
                ? "לא נמצא בקורס קובץ של דף נוסחאות. אם גם במידע על הקורס אין כזה, השאר את \"sheet\" הראשי ריק ואל תנחש מה יש בדף.\n"
                : "קבצים שאולי הם דף הנוסחאות של המבחן: " + string.Join(", ", sheets.Select(s => "\"" + s + "\"")) + ". בחר את הדף שכל סטודנט מקבל במבחן של המרצה הזה: קודם דף מה-Moodle של הקורס, ורק אם אין, דף מ-CS24. דף מורחב או Special הוא לזכאים בלבד ולא נחשב. פתח אותו כתמונות (scripts/render.py) וקרא נוסחה אחר נוסחה, כי הטקסט של נוסחאות ב-PDF יוצא משובש.\n");
    }

    class FormulaCard { public string Id; public int TagStart, TagEnd, After; public bool Done; }

    static List<FormulaCard> FormulaCards(string html)
    {
        var list = new List<FormulaCard>();
        foreach (var s in StatementFigures(html))
        {
            if (s.Card.Length == 0) continue;
            int tag = -1, tagEnd = -1;
            foreach (Match m in Regex.Matches(html.Substring(0, s.Start), @"<details\b[^>]*>", RegexOptions.IgnoreCase)) if (QuestionAttribute(m.Value, "id") == s.Card) { tag = m.Index; tagEnd = m.Index + m.Length; }
            int close = html.IndexOf('>', s.End);
            if (tag < 0 || close < 0) continue;
            string opening = html.Substring(tag, tagEnd - tag);
            list.Add(new FormulaCard { Id = s.Card, TagStart = tag, TagEnd = tagEnd, After = close + 1,
                Done = QuestionAttribute(opening, "data-formulas") == "none" || Regex.IsMatch(html.Substring(close + 1, Math.Min(300, html.Length - close - 1)), @"^\s*<details\b[^>]*\bdata-sumit-formulas\b", RegexOptions.IgnoreCase) });
        }
        return list;
    }
    internal static List<string> QuestionsWithoutFormulas(string html) { return FormulaCards(html).Where(c => !c.Done).Select(c => c.Id).ToList(); }

    static bool GoodFormula(string f)
    {
        if (f.Length == 0 || f.Length > 400 || f.Contains("$") || Regex.IsMatch(f, @"[\u0590-\u05FF]")) return false;
        int open = 0;
        for (int i = 0; i < f.Length; i++)
        {
            if (f[i] == '\\') { i++; continue; }
            if (f[i] == '{') open++; else if (f[i] == '}' && --open < 0) return false;
        }
        return open == 0 && Regex.Matches(f, @"\\left(?![a-zA-Z])").Count == Regex.Matches(f, @"\\right(?![a-zA-Z])").Count;
    }

    // 'I_CM' written as plain text becomes a real symbol; text that is already between $ stays.
    static string SymbolsInText(string text)
    {
        var parts = text.Split('$');
        for (int i = 0; i < parts.Length; i += 2)
            parts[i] = Regex.Replace(parts[i], @"[A-Za-z0-9\\{}_^']*(?:\\[A-Za-z]|[A-Za-z0-9}]_[A-Za-z0-9{])[A-Za-z0-9\\{}_^']*", m =>
            {
                string tex = Regex.Replace(m.Value, @"_(?:\{([^{}]+)\}|([A-Za-z]{2,}|[A-Za-z0-9]))", x =>
                {
                    string low = x.Groups[1].Value + x.Groups[2].Value;
                    return "_{" + (Regex.IsMatch(low, "^[A-Za-z]{2,}$") ? "\\mathrm{" + low + "}" : low) + "}";
                });
                return GoodFormula(tex) ? "$" + tex + "$" : m.Value;
            });
        return string.Join("$", parts);
    }

    // The page with a box in every question the JSON answers for. A question with one broken formula waits for a better answer.
    internal static string AddFormulaBoxes(string html, Dictionary<string, object> answer)
    {
        var questions = Dict(answer, "questions");
        if (questions == null) return html;
        string sheet = Path.GetFileNameWithoutExtension(Str(answer, "sheet").Trim().Replace('/', '\\').Split('\\').Last());
        var edits = new List<Tuple<int, string>>();
        foreach (var card in FormulaCards(html).Where(c => !c.Done))
        {
            object value; if (!questions.TryGetValue(card.Id, out value)) continue;
            var rows = value as ArrayList; if (rows == null) continue;
            if (rows.Count == 0) { edits.Add(Tuple.Create(card.TagEnd - 1, " data-formulas=\"none\"")); continue; }
            var box = new StringBuilder(); bool good = true;
            foreach (object o in rows.Cast<object>().Take(8))
            {
                var row = o as Dictionary<string, object>;
                string name = row == null ? "" : Str(row, "name").Trim(), says = row == null ? "" : Str(row, "says").Trim(), f = row == null ? "" : Regex.Replace(Str(row, "f").Trim(), @"^\$+|\$+$", "").Trim();
                if (!GoodFormula(f) || name.Length == 0 || name.Length > 120 || says.Length < 8 || says.Length > 400 || says.Count(c => c == '$') % 2 != 0) { good = false; break; }
                var symbols = new StringBuilder(); object list;
                foreach (object x in (row.TryGetValue("symbols", out list) ? list as ArrayList : null) ?? new ArrayList())
                {
                    var one = x as Dictionary<string, object>;
                    string sign = one == null ? "" : Str(one, "s").Trim().Trim('$').Trim(), means = one == null ? "" : Str(one, "is").Trim();
                    if (!GoodFormula(sign) || sign.Length > 80 || means.Length < 2 || means.Length > 200 || means.Count(c => c == '$') % 2 != 0) { good = false; break; }
                    symbols.Append("<li><span class=\"fsign\">$" + WebUtility.HtmlEncode(sign) + "$</span><span>" + WebUtility.HtmlEncode(SymbolsInText(means)) + "</span></li>");
                }
                if (!good || symbols.Length == 0) { good = false; break; }
                object flag; bool known = row.TryGetValue("sheet", out flag) && flag is bool;
                if (sheet.Length > 0 && !known) { good = false; break; }
                box.Append("<li><p class=\"fname\"><b>" + WebUtility.HtmlEncode(name) + "</b>"
                    + (sheet.Length == 0 ? "" : (bool)flag ? " <span class=\"insheet\">בדף הנוסחאות</span>" : " <span class=\"notsheet\">לא בדף הנוסחאות</span>")
                    + "</p>\n<p class=\"fline\">$$" + WebUtility.HtmlEncode(f) + "$$</p>\n<p class=\"fsays\">" + WebUtility.HtmlEncode(SymbolsInText(says)) + "</p>\n<ul class=\"fsigns\">" + symbols + "</ul></li>\n");
            }
            if (!good) continue;
            edits.Add(Tuple.Create(card.After, "\n<details class=\"reveal formulas\" data-sumit-formulas><summary>נוסחאות לשאלה</summary>\n<ul class=\"flist\">\n" + box + "</ul>\n<p class=\"fsource\">"
                + (sheet.Length == 0 ? "לא נמצא דף נוסחאות למבחן בקורס הזה." : "לפי הקובץ: " + WebUtility.HtmlEncode(sheet)) + "</p></details>"));
        }
        foreach (var e in edits.OrderByDescending(e => e.Item1)) html = html.Insert(e.Item1, e.Item2);
        return html;
    }

    // Takes the AI's file into the page. Returns how many questions are still without formulas.
    int ApplyFormulaFile(string course, string page)
    {
        string html = File.ReadAllText(page, Encoding.UTF8), file = FormulaFile(course, page);
        if (File.Exists(file))
        {
            Dictionary<string, object> answer = null;
            try { answer = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(File.ReadAllText(file, Encoding.UTF8)); } catch { }
            string added = answer == null ? html : AddFormulaBoxes(html, answer);
            if (added != html) { WriteTextSafely(page, added); html = added; }
            try { File.Delete(file); } catch { }   // used once: the next version of the page may give the same id to another question
        }
        return QuestionsWithoutFormulas(html).Count;
    }

    // After a page is written: its formula file goes in, and what is missing is completed in one more short step.
    // A page without this box is still a good page, so nothing here fails the summary.
    async Task<AiResult> EnsureFormulas(string key, string course, string page, AiResult result, Action<string> status)
    {
        if (result == null || result.Error || !File.Exists(page) || Stopped(key)) return result;
        try
        {
            if (ApplyFormulaFile(course, page) == 0) return result;
            status("מוסיף נוסחאות לשאלות…");
            await AskForFormulas(key, course, page, status);
        }
        catch (Exception ex) { Diagnostic("formulas", "", FailureKind(ex.Message)); }
        return result;
    }

    async Task<AiResult> AskForFormulas(string key, string course, string page, Action<string> status)
    {
        string before = PageHash(page), copy = page + ".before-formulas";
        File.Copy(page, copy, true);
        try
        {
            var answer = await CourseTask(key, course, status, FormulaPrompt(course, page));
            // This step only writes its own file. A page it touched anyway goes back to what it was.
            if (PageHash(page) != before) File.Copy(copy, page, true);
            ApplyFormulaFile(course, page);
            return answer;
        }
        finally { try { File.Delete(copy); } catch { } }
    }

    string FormulaPrompt(string course, string page)
    {
        return SkillInstruction() + "\n" + CourseContext(course) + "\n"
            + "המשימה היחידה: הנוסחאות לשאלות בדף הקיים \"" + page + "\". אל תשנה את הדף ואל תיצור קבצים אחרים.\n" + FormulaInstructions(course, page)
            + "השאלות שחסרות להן נוסחאות (id): " + string.Join(", ", QuestionsWithoutFormulas(File.ReadAllText(page, Encoding.UTF8))) + "." + WorkAlone;
    }

    // ---------- A page that was written before this box existed ----------

    void SendFormulaState(string path)
    {
        string state = "";
        try
        {
            string course = CourseOfPage(path);
            if (course != null) state = aiRuns.ContainsKey("formulas|" + course) ? "busy" : QuestionsWithoutFormulas(File.ReadAllText(path, Encoding.UTF8)).Count > 0 ? "missing" : "";
        }
        catch { }
        Send(new { type = "formulaState", path = path, state = state });
    }

    string CourseOfPage(string path)
    {
        string root = Path.GetFullPath(StudyRoot).TrimEnd('\\') + "\\", full = Path.GetFullPath(path);
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return null;
        string course = full.Substring(root.Length).Split('\\')[0];
        return IsInside(full, CourseDir(course)) ? course : null;
    }

    async void AddFormulas(Dictionary<string, object> m)
    {
        string page = Str(m, "path"), course = null, key = null;
        try
        {
            page = CheckedSummaryPath(m); course = Str(m, "course"); key = "formulas|" + course;
            if (aiRuns.ContainsKey(key)) { Toast("הנוסחאות כבר בהכנה. המתן שזה יסתיים.", false); return; }
            if (SummaryBeingWritten(page) || aiRuns.ContainsKey("exam|" + course)) { Toast("הדף הזה נכתב עכשיו. נסה שוב כשהוא יסתיים.", true); return; }
            if (!AiReadyOrSay(t => Toast(t, true))) return;
            Send(new { type = "formulaState", path = page, state = "busy" });
            await ReadFormulaSheet(course, s => { });
            int missing = QuestionsWithoutFormulas(File.ReadAllText(page, Encoding.UTF8)).Count;
            var answer = await AskForFormulas(key, course, page, s => { });
            int left = QuestionsWithoutFormulas(File.ReadAllText(page, Encoding.UTF8)).Count;
            if (left == missing) Toast(answer != null && answer.Error ? "לא הצלחתי להוסיף נוסחאות: " + Trunc(answer.Text, 140) : "לא הצלחתי להוסיף נוסחאות. אפשר לנסות שוב.", true);
            else
            {
                if (site != null && site.CoreWebView2 != null && site.Source != null && site.Source.IsFile && string.Equals(Path.GetFullPath(site.Source.LocalPath), page, StringComparison.OrdinalIgnoreCase)) site.CoreWebView2.Reload();
                Toast("נוספו נוסחאות ל-" + (missing - left) + " שאלות" + (left > 0 ? ". ל-" + left + " עדיין חסר, אפשר ללחוץ שוב." : "."), false);
            }
        }
        catch (Exception ex) { Toast("לא הצלחתי להוסיף נוסחאות: " + Trunc(ex.Message, 140), true); }
        if (key != null) SendFormulaState(page);
    }
}
