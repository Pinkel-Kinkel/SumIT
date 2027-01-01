using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// Part (b) of a question must not work out again what part (a) already found. The app looks for it in every finished page,
// and only the parts where it happens go back to the AI, which writes them again into a small JSON file. The app checks each
// one (same final answer, whole HTML, shorter) before it goes into the page.
partial class HitStudent
{
    internal class PartCard { public string Id, Question = "", Title = "", Solution = ""; public int Start, End; }

    static int DetailsEnd(string html, int start)
    {
        int depth = 0;
        foreach (Match m in new Regex(@"<(/?)details\b[^>]*>", RegexOptions.IgnoreCase).Matches(html, start))
        {
            depth += m.Groups[1].Length > 0 ? -1 : 1;
            if (depth == 0) return m.Index + m.Length;
        }
        return -1;
    }

    // The parts (א), (ב)... of questions, each with the place of its full solution in the page.
    internal static List<PartCard> PartCards(string html)
    {
        var list = new List<PartCard>();
        foreach (Match m in Regex.Matches(html, @"<details\b[^>]*>\s*<summary[^>]*>(.*?)</summary>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            string tag = m.Value.Substring(0, m.Value.IndexOf('>') + 1), id = QuestionAttribute(tag, "id");
            if (id.Length == 0 || !Regex.IsMatch(QuestionAttribute(tag, "class"), @"(^|\s)q(\s|$)")) continue;
            string title = WebUtility.HtmlDecode(Regex.Replace(m.Groups[1].Value, "<[^>]+>", "")).Trim();
            var part = Regex.Match(title, @"^(.{1,80}?)\(([א-ת])\)");
            int end = DetailsEnd(html, m.Index);
            if (!part.Success || end < 0) continue;
            foreach (Match s in new Regex(@"<details\b[^>]*>\s*<summary[^>]*>\s*פתרון מלא\s*</summary>", RegexOptions.IgnoreCase).Matches(html, m.Index))
            {
                if (s.Index >= end) break;
                int close = DetailsEnd(html, s.Index);
                if (close < 0 || close > end) break;
                int start = s.Index + s.Length; close = html.LastIndexOf('<', close - 1);
                list.Add(new PartCard { Id = id, Question = part.Groups[1].Value.Trim(), Title = Trunc(title, 70), Start = start, End = close, Solution = html.Substring(start, close - start) });
                break;
            }
        }
        return list;
    }

    static string PlainMath(string t)
    {
        t = WebUtility.HtmlDecode(t).Replace("\\dfrac", "\\frac").Replace("\\tfrac", "\\frac").Replace("\\Rightarrow", "⇒").Replace("\\approx", "=").Replace("\\cdot", "");
        return Regex.Replace(t, @"\\(?:left|right|displaystyle|mathrm|text|vec|boxed)(?![a-zA-Z])|\\[,;:! ]|[\s{}]", "");
    }

    class FoundValue { public string Name; public int Before, Inside; public bool Cited; }

    // Every "symbol = value" of a solution: how many equations of its step come before it, and how long its own chain is.
    static Dictionary<string, FoundValue> FoundValues(string solution)
    {
        var found = new Dictionary<string, FoundValue>();
        string y = Regex.Replace(solution, @"<div class=""(?:givens|approach)"">.*?</div>", x => new string(' ', x.Length), RegexOptions.Singleline);
        var maths = Regex.Matches(y, @"\$\$(.+?)\$\$|\$([^$]+)\$", RegexOptions.Singleline).Cast<Match>().Select(m => Tuple.Create(m.Index, PlainMath(m.Groups[1].Value + m.Groups[2].Value))).ToList();
        foreach (var eq in maths)
            foreach (string piece in Regex.Split(eq.Item2, @"⇒|\\qquad|\\quad|,(?!\d)|;"))
            {
                string[] side = piece.Split(new[] { '=' }, StringSplitOptions.RemoveEmptyEntries);
                if (side.Length < 2 || !Regex.IsMatch(side[0], @"^(?:\\[a-zA-Z]+|[A-Za-z])(?:_(?:\\[A-Za-z]+|[A-Za-z0-9]+))?$")) continue;
                for (int i = 1; i < side.Length; i++)
                {
                    string value = Regex.Replace(side[i], @"(\d)(?:rad|m|kg|N|J|s|W)[a-zA-Z/^0-9\\]*$", "$1").TrimEnd('.', ',');
                    string key = side[0] + "=" + value;
                    if (value.Length < 3 || side[0] == "g" || value.EndsWith("^\\circ") || !Regex.IsMatch(value, @"\d|\\frac") || found.ContainsKey(key)) continue;
                    int step = Math.Max(0, y.LastIndexOf("class=\"step", eq.Item1, StringComparison.Ordinal));
                    string text = Regex.Replace(y.Substring(step, eq.Item1 - step), "<[^>]+>", "");
                    found[key] = new FoundValue { Name = side[0], Before = maths.Count(q => q.Item1 > step && q.Item1 < eq.Item1 && q.Item2.Contains("=")), Inside = i - 1,
                        Cited = Regex.IsMatch(text.Substring(Math.Max(0, text.Length - 80)), "מסעי") };
                }
            }
        return found;
    }

    // Part id -> what it works out again although an earlier part of the same question found it.
    internal static Dictionary<string, string> RepeatedParts(string html)
    {
        var repeated = new Dictionary<string, string>();
        foreach (var question in PartCards(html).GroupBy(p => p.Question))
        {
            var earlier = new HashSet<string>();
            foreach (var part in question)
            {
                var values = FoundValues(part.Solution);
                var again = values.Where(v => earlier.Contains(v.Key) && !v.Value.Cited && (v.Value.Before >= 2 || v.Value.Inside >= 2)).Select(v => v.Key).ToList();
                if (again.Count > 0 && !repeated.ContainsKey(part.Id)) repeated[part.Id] = string.Join(" ; ", again.Take(3));
                foreach (string key in values.Keys) earlier.Add(key);
            }
        }
        return repeated;
    }

    static List<string> FinalAnswers(string solution)
    {
        return Regex.Matches(solution, @"<div class=""(?:result|ans)\b[^""]*"">(.*?)</div>", RegexOptions.Singleline).Cast<Match>().Select(m => Regex.Replace(WebUtility.HtmlDecode(m.Groups[1].Value), @"\s", "")).ToList();
    }

    // What is wrong with a rewritten solution; empty when it can go in. The drawings stay as [[figure N]] marks.
    internal static string RewrittenPartProblem(string old, string now)
    {
        if (string.IsNullOrWhiteSpace(now)) return "ריק";
        if (Regex.IsMatch(now, @"<\s*(script|style|iframe|object|link|form|input|details)\b|\son\w+\s*=|javascript:", RegexOptions.IgnoreCase)) return "קוד אסור";
        foreach (string tag in new[] { "div", "p", "b", "ol", "ul", "li", "span", "a" })
            if (Regex.Matches(now, "<" + tag + @"\b", RegexOptions.IgnoreCase).Count != Regex.Matches(now, "</" + tag + ">", RegexOptions.IgnoreCase).Count) return "תגית לא סגורה: " + tag;
        if (Regex.Matches(now, @"\$\$").Count % 2 != 0 || now.Replace("$$", "").Count(c => c == '$') % 2 != 0) return "נוסחה לא סגורה";
        var answers = FinalAnswers(old); var kept = FinalAnswers(now);
        if (answers.Count == 0 || answers.Any(a => !kept.Contains(a))) return "התשובה הסופית השתנתה";
        int figures = Regex.Matches(old, @"<figure\b", RegexOptions.IgnoreCase).Count;
        for (int i = 1; i <= figures; i++) if (Regex.Matches(now, @"\[\[figure " + i + @"\]\]").Count != 1) return "חסר ציור";
        Func<string, int> words = h => Regex.Matches(Regex.Replace(Regex.Replace(h, @"<figure\b.*?</figure>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase), "<[^>]+>", " "), @"\S+").Count;
        return words(now) >= words(old) ? "לא התקצר" : "";
    }

    // Puts the good ones in; returns how many.
    internal static int ApplyRewrittenParts(ref string html, Dictionary<string, object> parts, ICollection<string> allowed)
    {
        int done = 0;
        foreach (var card in PartCards(html).Where(c => allowed.Contains(c.Id) && parts.ContainsKey(c.Id)).OrderByDescending(c => c.Start).ToList())
        {
            string now = (parts[card.Id] as string ?? "").Trim();
            if (RewrittenPartProblem(card.Solution, now).Length > 0) continue;
            int n = 0;
            foreach (Match f in Regex.Matches(card.Solution, @"<figure\b.*?</figure>", RegexOptions.Singleline | RegexOptions.IgnoreCase)) { n++; now = now.Replace("[[figure " + n + "]]", f.Value); }
            html = html.Substring(0, card.Start) + "\n" + now + "\n" + html.Substring(card.End);
            done++;
        }
        return done;
    }

    async Task<AiResult> EnsureNoRepeatedParts(string key, string course, string page, AiResult result, Action<string> status)
    {
        if (result == null || result.Error || !File.Exists(page) || Stopped(key)) return result;
        string rel = SumitDir + "/repeated-parts.json", file = Path.Combine(CourseDir(course), rel.Replace('/', '\\')), copy = page + ".before-parts";
        try
        {
            string html = File.ReadAllText(page, Encoding.UTF8);
            var repeated = RepeatedParts(html);
            if (repeated.Count == 0) return result;
            status("מוריד חישובים שחוזרים בין סעיפים…");
            string before = PageHash(page);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            if (File.Exists(file)) File.Delete(file);
            File.Copy(page, copy, true);
            var titles = PartCards(html).ToDictionary(c => c.Id + "|" + c.Start, c => c);
            await CourseTask(key, course, status, "המשימה היחידה: לקצר סעיפים בדף \"" + page + "\" שמחשבים שוב תוצאה שכבר נמצאה בסעיף קודם של אותה שאלה. אל תשנה את הדף; כתוב רק את הקובץ \"" + rel + "\" (JSON תקין ב-UTF-8): {\"<id של הסעיף>\":\"<ה-HTML החדש של תוכן 'פתרון מלא', בלי summary>\"}.\n"
                + "הסעיפים, ומה כל אחד מחשב שוב:\n" + string.Join("\n", repeated.Select(r => "- " + r.Key + " (" + titles.Values.First(c => c.Id == r.Key).Title + "): " + r.Value)) + "\n"
                + "לכל סעיף קרא את הפתרון שלו ואת הסעיפים שלפניו, וכתוב:\n"
                + "1. שורה ראשונה <p><b>מסעיף א:</b> $a=...$.</p> עם מה שכבר נמצא, והסעיף הנכון. בלי המשוואות שהובילו לשם.\n"
                + "2. רק הצעדים החדשים, כל אחד ב-<div class=\"step\"><p><b class=\"sn\">צעד N - כותרת.</b></p>...</div>, נוסחה כללית, הצבה ב-$$...$$ בשורה משלה, ותוצאה.\n"
                + "3. אם הסעיף שואל בדיוק על מה שכבר נמצא, צעד אחד: איפה זה נמצא, ולמה זו אותה תוצאה.\n"
                + "4. כל <div class=\"result\"> או <div class=\"ans\"> מועתק אות באות. בדיקה, טעות נפוצה ו-takeaway נשארים אם הם לא חוזרים על החישוב. ציור נשאר כסימון [[figure 1]], [[figure 2]] לפי הסדר.\n"
                + "סעיף שבאמת משנה נתון שהתוצאה תלויה בו, או שבדיקה מראה שהוא לא חוזר על חישוב: אל תכניס אותו לקובץ." + WorkAlone);
            if (PageHash(page) != before) File.Copy(copy, page, true);
            if (File.Exists(file))
            {
                var parts = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(file, Encoding.UTF8));
                int done = parts == null ? 0 : ApplyRewrittenParts(ref html, parts, repeated.Keys);
                if (done > 0) File.WriteAllText(page, html, new UTF8Encoding(false));
                Diagnostic("repeated-parts", done + "/" + repeated.Count, "done");
            }
        }
        catch (Exception ex) { Diagnostic("repeated-parts", "", FailureKind(ex.Message)); }   // the page as it was is still a good page
        finally { try { File.Delete(file); File.Delete(copy); } catch { } }
        return result;
    }
}
