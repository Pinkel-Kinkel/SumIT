using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// The explanation part of a summary (h2 id="core") stays short: the student learns from the homework solutions, and
// a rule in the prompt alone did not keep it short (physics lecture 7 came back at about 1,700 words of text). After the page
// is written, SumIT counts the words of that part; when it is clearly too long, the AI gets one pass to shorten only
// that part. A failed or interrupted pass never costs the student the finished page: the page before it comes back.
partial class HitStudent
{
    const int CoreWordTarget = 1000, CoreWordLimit = 1300;

    // Words a reader sees in the part, without math markup, scripts, styles and pictures.
    internal static int CoreWords(string html)
    {
        var m = Regex.Match(html ?? "", "<h2\\b[^>]*\\bid=[\"']core[\"'][^>]*>|<section\\b[^>]*\\bid=[\"']core[\"'][^>]*>\\s*(?:<h2\\b[^>]*>)?", RegexOptions.IgnoreCase);
        if (!m.Success) return 0;
        string rest = html.Substring(m.Index);
        var next = Regex.Match(rest.Substring(m.Length), "<h2\\b[^>]*\\bid=|<section\\b[^>]*\\bid=[^>]*>\\s*<h2\\b", RegexOptions.IgnoreCase);
        string part = next.Success ? rest.Substring(0, m.Length + next.Index) : rest;
        part = Regex.Replace(part, "(?is)<(script|style|svg|annotation|math)[^>]*>.*?</\\1>", " ");
        part = Regex.Replace(part, "\\$\\$.*?\\$\\$|\\\\\\[.*?\\\\\\]|\\\\\\(.*?\\\\\\)|\\$[^$\\n]*\\$", " ", RegexOptions.Singleline);
        part = Regex.Replace(part, "<[^>]+>", " ");
        part = System.Net.WebUtility.HtmlDecode(part);
        return part.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries).Count(w => w.Any(char.IsLetter));
    }

    async Task<AiResult> EnsureLeanCore(string key, string course, int num, AiResult result, Action<string> status)
    {
        string page = StudyPagePath(course, num);
        if (result == null || result.Error || !File.Exists(page) || Stopped(key)) return result;
        int words = CoreWords(File.ReadAllText(page));
        Diagnostic("coreLength", "", words > CoreWordLimit ? "long" : "ok", words);
        if (words <= CoreWordLimit) return result;
        string before = page + ".before-trim";
        try { File.Copy(page, before, true); } catch { return result; }
        try
        {
            status("מקצר את חלק ההסבר…");
            var trim = await CourseTask(key, course, status, SkillInstruction() + "\n" + CourseContext(course) + "\n" + SummaryScopeInstructions(course, num) + TeachingStandardPolicy + "אם הסטודנט ביקש במפורש פירוט מסוים, השאר אותו. "
                + "קצר את דף הסיכום הקיים: \"" + page + "\". חלק ההסבר (מ-<h2 id=\"core\"> ועד ה-h2 הבא) ארוך מדי: בערך " + words + " מילים של טקסט (בלי לספור נוסחאות), והיעד הוא בערך " + CoreWordTarget + ". "
                + "הסטודנט לומד מהפתרונות של שיעורי הבית, ולכן בחלק הזה נשארים רק: המפה, האינטואיציה, הכללים והנוסחאות עם הסבר הסימנים, ודוגמה מייצגת אחת לכל נושא. "
                + "הורד: דוגמאות נוספות (שאלות שיעורי הבית הן הדוגמאות), הסבר שחוזר על עצמו, פסקאות רקע, ומה שכבר מוסבר בתוך המתכונים או הפתרונות - במקומו קישור. "
                + "אל תשנה דבר מחוץ לחלק הזה: לא את הסקירה, לא את שיעורי הבית, המתכונים והפתרונות, ולא את העוגנים (id) שקישורים מפנים אליהם. אל תמחק id שיש אליו קישור; אם סעיף מתקצר, השאר את הכותרת שלו עם ה-id."
                + WorkAlone);
            if (trim == null || trim.Error || !File.Exists(page))
            {
                File.Copy(before, page, true);
                Diagnostic("coreTrim", trim == null ? "" : trim.Provider, "failed");
                return result;
            }
            string html = File.ReadAllText(page);
            int after = CoreWords(html);
            // The shortening must not break what the other checks already passed.
            if (MissingStatementsIn(html, course, num).Count > 0 || after == 0 || after >= words)
            {
                File.Copy(before, page, true);
                Diagnostic("coreTrim", trim.Provider, "rejected", after);
                return result;
            }
            Diagnostic("coreTrim", trim.Provider, "ok", after);
            return result;
        }
        catch { try { File.Copy(before, page, true); } catch { } return result; }
        finally { try { File.Delete(before); } catch { } }
    }
}
