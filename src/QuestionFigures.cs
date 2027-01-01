using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// The figure a question talks about belongs in the question itself, before the hint and the solution.
partial class HitStudent
{
    const string QuestionFigurePolicy =
        "ציור השאלה: סטודנט צריך לראות את המצב לפני שהוא מנסה לפתור, ולא לגלות את הציור רק בתשובה.\n"
        + "- אם השאלה במקור כוללת ציור או מפנה אליו ('ציור 8-1', 'כמתואר באיור'): הציור המקורי עצמו נכנס לנוסח השאלה. חתוך אותו מהעמוד עם scripts/crop.py (dpi 230) ושים ב-<figure class=\"screen source-figure\"><img src=\"img/...png\" alt=\"...\"><figcaption>ציור 8-1 מדף התרגיל</figcaption></figure>. לא מציירים אותו מחדש: ציור מחדש יוצא שונה מהדף שהסטודנט מכיר. הרקע הלבן לא מפריע: במצב כהה האפליקציה מציגה את אותו ציור בקווים בהירים בלי הדף הלבן, אז אל תשנה צבעים בתמונה. חתוך צמוד, בלי שאריות של קווים או אותיות משכנות. פתח את התמונה ובדוק שכל האותיות והקצוות נכנסו ושאין בה שאלה אחרת או פתרון. רק אם המקור לא קריא מציירים אותו ב-SVG, אותו דבר בדיוק: אותה צורה, אותם צדדים, אותן אותיות.\n"
        + "- אם אין ציור במקור אבל המצב הוא משהו שרואים (גופים, תנועה, כוחות, מעגל חשמלי, צורה, מבנה נתונים), הוסף בתוך נוסח השאלה ציור פשוט של המצב הנתון וכתוב בכיתוב 'המחשה, לא מהמקור'. לאלגברה טהורה לא מוסיפים.\n"
        + "- ציור השאלה מראה רק נתונים ומה מחפשים. אסור שיגלה את הפתרון: בלי כוחות, כיוונים, נקודות או ערכים שהסטודנט אמור למצוא בעצמו. אם השאלה מבקשת לשרטט, השרטוט המבוקש נמצא רק בפתרון.\n"
        + "- בפתרון מוסיפים ציור נוסף רק כשהוא מראה משהו חדש (כוחות, כיוון התוצאה, הערכים שחושבו). ציור עם תוספות כאלה, או עם הכיתוב 'תוספת לפתרון', מקומו רק בתוך הפתרון המקופל. אל תעתיק לשם שוב את ציור השאלה.\n"
        + "- לכל svg עם טקסט בלועזית הוסף style=\"direction:ltr\"; אחרת בדף בעברית '50 m' מתהפך ל-'m 50' והתוויות זזות. אחרי הציור בדוק שאף תווית לא נוגעת בקו או בתווית אחרת.\n"
        + "- כשכמה סעיפים נשענים על אותו ציור ממוספר, מספיק לשים אותו בסעיף הראשון ולכתוב את מספר הציור גם בנוסח של האחרים: האפליקציה מעתיקה אותו אליהם. אל תכתוב 'ראו בסעיף א'.\n"
        + "- רק אם הציור באמת חסר בקובץ המקור או לא קריא: כתוב זאת בנוסח במשפט אחד והוסף ל-question-statement את data-figure=\"missing\".\n";

    const string FigureWord = "(?:ציור|איור|תרשים|שרטוט|סקיצה)";
    static readonly Regex FigureNumber = new Regex(FigureWord + @"\s*(?:מס(?:פר|['\u05F3])?\s*)?(\d+(?:\s*[-\u2013.]\s*\d+)*(?:\s*\([א-ת]\))?)|\bfig(?:ure|\.)\s*(\d+(?:[-\u2013.]\d+)*(?:\s*\([a-z]\))?)", RegexOptions.IgnoreCase);
    static readonly Regex FigureMention = new Regex(@"(?:נתון|מתואר|מוצג|מופיע|כמו|כפי|ראו|ראה)[^.:;]{0,25}\b[שוהבל]{0,3}" + FigureWord + @"|\bשב" + FigureWord + @"|\b(?:shown|see|in)\s+(?:in\s+)?the\s+(?:figure|diagram|sketch)", RegexOptions.IgnoreCase);

    class StatementFigure { public string Card, Source; public int Start, End; public bool HasDrawing, Declared, Mentions, Solved; public List<string> Numbers; }

    // The statement of every question card, with its place in the original text.
    static List<StatementFigure> StatementFigures(string html)
    {
        // Same length, so the positions stay true.
        string clean = Regex.Replace(html, @"<!--[\s\S]*?-->|<(script|style)\b[^>]*>[\s\S]*?</\1\s*>", m => new string(' ', m.Length), RegexOptions.IgnoreCase);
        var list = new List<StatementFigure>();
        var cards = Regex.Matches(clean, @"<details\b[^>]*>", RegexOptions.IgnoreCase).Cast<Match>().ToList();
        for (int i = 0; i < cards.Count; i++)
        {
            Match card = cards[i];
            if (!QuestionHasClass(card.Value, "q") || QuestionHasClass(card.Value, "notyet") || QuestionAttribute(card.Value, "data-deferred") == "true") continue;
            int from = card.Index + card.Length, limit = i + 1 < cards.Count ? cards[i + 1].Index : clean.Length;
            var opening = Regex.Matches(clean.Substring(from, limit - from), @"<(section|div|blockquote)\b[^>]*>", RegexOptions.IgnoreCase).Cast<Match>().FirstOrDefault(m => QuestionHasClass(m.Value, "question-statement"));
            if (opening == null) continue;   // MissingQuestionStatements reports it
            int start = from + opening.Index + opening.Length, end = -1, open = 1;
            foreach (Match t in new Regex("<(/?)" + opening.Groups[1].Value + @"\b[^>]*>", RegexOptions.IgnoreCase).Matches(clean, start))
            {
                open += t.Groups[1].Length > 0 ? -1 : 1;
                if (open == 0) { end = t.Index; break; }
            }
            if (end < 0) continue;
            string body = clean.Substring(start, end - start);
            string text = System.Net.WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(body, @"<(svg|figure)\b[\s\S]*?</\1\s*>", " ", RegexOptions.IgnoreCase), "<[^>]+>", " "));
            var numbers = FigureNumber.Matches(text).Cast<Match>().Select(m => Regex.Replace(m.Groups[1].Value + m.Groups[2].Value, @"\s", "").Replace('\u2013', '-').ToLowerInvariant()).Distinct().ToList();
            list.Add(new StatementFigure {
                Card = QuestionAttribute(card.Value, "id"), Source = QuestionAttribute(opening.Value, "data-source").Split(',')[0].Trim(), Start = start, End = end, Numbers = numbers,
                HasDrawing = Regex.IsMatch(body, @"<svg\b[\s\S]*?<(?:path|circle|ellipse|line|polyline|polygon|rect|use)\b|<img\b[^>]*\bsrc\s*=", RegexOptions.IgnoreCase),
                Solved = Regex.IsMatch(body, @"<figcaption\b[^>]*>(?:(?!</figcaption)[\s\S])*?(?:תוספת לפתרון|שרטוט לפתרון)", RegexOptions.IgnoreCase),
                Declared = QuestionAttribute(opening.Value, "data-figure") == "missing", Mentions = numbers.Count > 0 || FigureMention.IsMatch(text) });
        }
        return list;
    }

    // Cards whose question sends the student to a figure that is not in the question.
    internal static List<string> MissingStatementFigures(string html)
    {
        return StatementFigures(html).Where(s => s.Solved || s.Mentions && !s.HasDrawing && !s.Declared)
            .Select(s => (s.Card.Length > 0 ? s.Card : "תרגיל ללא מזהה") + (s.Numbers.Count > 0 ? " (ציור " + string.Join(", ", s.Numbers) + ")" : "") + (s.Solved ? " [הציור בשאלה כולל תוספות מהפתרון: העבר אותו לפתרון ושים בשאלה את הציור המקורי]" : "")).Distinct().ToList();
    }

    // Subparts (b), (c)... usually rely on the figure drawn in subpart (a): copy it, without spending an AI run.
    internal static string ShareStatementFigures(string html)
    {
        var all = StatementFigures(html);
        var inserts = new List<Tuple<int, string>>();
        foreach (var s in all.Where(x => x.Numbers.Count == 1 && !x.HasDrawing && !x.Declared))
        {
            var donor = all.FirstOrDefault(d => d.HasDrawing && d.Numbers.Count == 1 && d.Numbers[0] == s.Numbers[0] && d.Source == s.Source);
            if (donor == null) continue;
            string body = html.Substring(donor.Start, donor.End - donor.Start);
            string figures = string.Join("\n", Regex.Matches(body, @"<figure\b[\s\S]*?</figure\s*>", RegexOptions.IgnoreCase).Cast<Match>().Select(m => m.Value));
            if (figures.Length == 0) continue;
            // Every copy gets its own ids: markers and gradients of a figure inside a closed card do not paint.
            string suffix = "-c" + (inserts.Count + 1) + "-" + Regex.Replace(s.Card, @"[^\w-]", "");
            foreach (string id in Regex.Matches(figures, @"\sid\s*=\s*[""']([^""']+)[""']").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList())
            {
                string name = Regex.Escape(id);
                figures = Regex.Replace(figures, @"(\sid\s*=\s*[""'])" + name + @"(?=[""'])", m => m.Groups[1].Value + id + suffix);
                figures = Regex.Replace(figures, @"(url\(\s*[""']?#|href\s*=\s*[""']#)" + name + @"(?=[""')\s])", m => m.Groups[1].Value + id + suffix);
            }
            var source = new Regex(@"<p\b[^>]*\bquestion-source\b[^>]*>", RegexOptions.IgnoreCase).Match(html, s.Start, s.End - s.Start);
            inserts.Add(Tuple.Create(source.Success ? source.Index : s.End, figures + "\n"));
        }
        foreach (var insert in inserts.OrderByDescending(x => x.Item1)) html = html.Insert(insert.Item1, insert.Item2);
        return html;
    }

    static void ShareFiguresInPage(string page)
    {
        try
        {
            string html = File.ReadAllText(page, Encoding.UTF8), shared = ShareStatementFigures(html);
            if (shared != html) File.WriteAllText(page, shared, new UTF8Encoding(false));
        }
        catch (IOException) { }
    }

    // Pictures cropped from the sources (img/x.png beside the page) go inside the page, so they also arrive on the phone,
    // in the PDF and at a friend who gets only the page. The files stay where they are.
    internal static string EmbedPagePictures(string html, string dir)
    {
        return Regex.Replace(html, @"(<img\b[^>]*?\ssrc\s*=\s*)([""'])((?:\./)?img/[^""'?#]+\.(png|jpe?g|webp|gif))\2", m =>
        {
            try
            {
                string root = Path.GetFullPath(Path.Combine(dir, "img")) + "\\";
                string file = Path.GetFullPath(Path.Combine(dir, Uri.UnescapeDataString(System.Net.WebUtility.HtmlDecode(m.Groups[3].Value))));
                if (!file.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(file) || new FileInfo(file).Length > 3 * 1024 * 1024) return m.Value;
                string kind = m.Groups[4].Value.ToLowerInvariant();
                return m.Groups[1].Value + m.Groups[2].Value + "data:image/" + (kind == "jpg" ? "jpeg" : kind) + ";base64," + Convert.ToBase64String(File.ReadAllBytes(file)) + m.Groups[2].Value;
            }
            catch { return m.Value; }
        }, RegexOptions.IgnoreCase);
    }

    static string StatementFiguresRepair(List<string> missing)
    {
        return missing.Count == 0 ? "" : " בשאלות האלה הנוסח מפנה לציור שלא מופיע בתוך question-statement: " + string.Join("; ", missing)
            + ". פתח את עמוד המקור של כל אחת והוסף את הציור לנוסח השאלה לפי כללי 'ציור השאלה'. ציור שמגלה את הפתרון נשאר בפתרון.";
    }
}
