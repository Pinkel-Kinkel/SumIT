using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// Recordings of the course from previous years. Only their transcripts are kept. Each one is first turned into a short
// digest in its own AI run (a full lecture is long), and the exam page is then built from the digests.
partial class HitStudent
{
    const string PastRecordings = "הקלטות משנים קודמות";

    string PastRecordingsDir(string course) { return Path.Combine(CourseDir(course), PastRecordings); }

    List<string> PastTranscripts(string course)
    {
        string dir = PastRecordingsDir(course);
        return Directory.Exists(dir) ? Directory.GetFiles(dir, "*.txt").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList() : new List<string>();
    }

    static string PastName(string transcript)
    {
        string name = Path.GetFileNameWithoutExtension(transcript);
        return name.EndsWith(" " + TranscriptSuffix) ? name.Substring(0, name.Length - TranscriptSuffix.Length - 1) : name;
    }

    string PastDigestPath(string course, string transcript)
    {
        return Path.Combine(CourseDir(course), SumitDir, "past-digests", PastName(transcript) + ".md");
    }

    bool PastDigestReady(string course, string transcript)
    {
        var digest = new FileInfo(PastDigestPath(course, transcript));
        return digest.Exists && digest.Length > 400 && digest.LastWriteTimeUtc >= File.GetLastWriteTimeUtc(transcript);
    }

    // Every Zoom recording link in the pasted text, once each and in the order they were pasted.
    internal static List<string> ZoomLinksIn(string text)
    {
        return Regex.Matches(text ?? "", @"https://[^\s""'<>`]+").Cast<Match>().Select(m => m.Value.TrimEnd(')', ']', ',', '.', ';')).Where(IsZoomUrl).GroupBy(u => u.Split('?')[0]).Select(g => g.First()).ToList();
    }

    void AddPastRecordings(string course, string text)
    {
        var links = ZoomLinksIn(text);
        if (links.Count == 0) { Toast("לא מצאתי קישורים להקלטות Zoom", true); return; }
        if (string.IsNullOrWhiteSpace(course) || !Directory.Exists(CourseDir(course))) { Toast("הקורס לא נמצא במחשב", true); return; }
        string dir = PastRecordingsDir(course);
        Directory.CreateDirectory(dir);
        var saved = Dict(LoadMeta(course), "pastRecordings") ?? new Dictionary<string, object>();
        // Zoom gives every lecture the same title, so each one gets a number.
        int number = PastTranscripts(course).Concat(jobs.Where(j => j.TranscriptOnly && j.Course == course).Select(j => j.Name))
            .Select(f => Regex.Match(Path.GetFileName(f), @"^הקלטה (\d{1,4})\b")).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).DefaultIfEmpty(0).Max();
        int added = 0;
        foreach (string link in links)
        {
            string url = link, id = link.Split('?')[0], old = Str(saved, id);   // the full link is opened: it can carry a passcode
            if (old.Length > 0 && File.Exists(Path.Combine(dir, old))) continue;
            if (jobs.Any(j => j.TranscriptOnly && j.Course == course && j.Url.Split('?')[0] == id && (j.State == "queued" || j.State == "running"))) continue;
            var failed = jobs.Find(j => j.TranscriptOnly && j.Course == course && j.State == "failed" && j.Url.Split('?')[0] == id);
            if (failed != null) { failed.Url = url; RetryJob(failed); added++; continue; }
            AddJob(new Job
            {
                Url = url, Name = "הקלטה " + (++number).ToString("00"), Transcript = true, TranscriptOnly = true, Dir = dir, Course = course,
                Finished = j =>
                {
                    if (j.State == "done" && j.TranscriptPath != null)
                    {
                        var meta = LoadMeta(course);
                        var list = Dict(meta, "pastRecordings") ?? new Dictionary<string, object>();
                        list[id] = Path.GetFileName(j.TranscriptPath);
                        meta["pastRecordings"] = list;
                        SaveMeta(course, meta);
                    }
                    SendCourseLocal(course);
                }
            });
            added++;
        }
        Toast(added == 0 ? "כל ההקלטות האלה כבר שמורות או יורדות" : added == 1 ? "התמלול יורד ברקע" : added + " תמלולים יורדים ברקע, אחד אחרי השני", false);
    }

    // Null when the exam page can be built; otherwise the reason to stop. Finished digests are kept, so trying again continues.
    async Task<string> DigestPastRecordings(string course, Action<string> status)
    {
        var todo = PastTranscripts(course).Where(f => !PastDigestReady(course, f)).ToList();
        bool gemini = GeminiAccountReady();
        int failures = 0;
        for (int i = 0; i < todo.Count; i++)
        {
            string transcript = todo[i], digest = PastDigestPath(course, transcript);
            Directory.CreateDirectory(Path.GetDirectoryName(digest));
            string at = "לומד מהקלטה " + (i + 1) + " מתוך " + todo.Count + " משנים קודמות";
            status(at);
            // Long reading, light thinking: Gemini has the most room for it when it is connected.
            string prefer = gemini ? "gemini" : null;
            var result = await CourseTask("past|" + course, course, s => status(at), PastDigestPrompt(course, transcript, digest), prefer);
            if (result.Error || result.Provider != "gemini") gemini = false;   // not again for the next recordings
            // Gemini failed on this one for its own reasons: the main AI writes it, rather than reading the whole transcript later.
            if (prefer != null && Provider != prefer && !result.Limit && !result.SignIn && !Stopped("past|" + course) && (result.Error || !PastDigestReady(course, transcript)))
                result = await CourseTask("past|" + course, course, s => status(at), PastDigestPrompt(course, transcript, digest));
            // A digest that was cut in the middle must not count as finished.
            if (result.Error) { try { File.Delete(digest); } catch { } }
            if (result.Error && (result.Limit || result.SignIn || Stopped("past|" + course))) return Trunc(result.Text, 160);
            bool ready = PastDigestReady(course, transcript);
            Diagnostic("past-digest", result.Provider, ready ? "success" : "missing");
            failures = ready ? 0 : failures + 1;
            if (failures == 2) return "ה-AI לא הצליח לקרוא את ההקלטות משנים קודמות. מה שכבר נקרא נשמר, ואפשר לנסות שוב";
        }
        return null;
    }

    string PastDigestPrompt(string course, string transcript, string digest)
    {
        string root = CourseDir(course).TrimEnd('\\') + "\\";
        return "קרא את כל התמלול \"" + transcript.Substring(root.Length) + "\" מתחילתו ועד סופו (בחלקים, אם הוא ארוך). זו הקלטה של הקורס \"" + course + "\" משנה קודמת, והתמלול אוטומטי ויש בו שגיאות.\n"
            + "כתוב תקציר לימוד בעברית, בפורמט Markdown, לקובץ \"" + digest.Substring(root.Length) + "\". אל תיצור ואל תשנה אף קובץ אחר. סטודנט שלא היה בשיעור ילמד מהתקציר, לכן כתוב בו:\n"
            + "1. כותרת עם נושאי השיעור, והמרצה והתאריך רק אם הם נאמרים בתמלול.\n"
            + "2. לכל נושא, לפי הסדר ועם חותמת הזמן שלו: ההסבר של המרצה במילים פשוטות, למה עושים כל צעד, והנוסחאות ב-LaTeX.\n"
            + "3. כל דוגמה שנפתרה: הנתונים, השלבים והתוצאה. חשב ובדוק אותה בעצמך. מספר או נוסחה שהתמלול שיבש ואי אפשר לשחזר בוודאות: כתוב 'לא ברור בתמלול', ואל תנחש.\n"
            + "4. מה המרצה אמר על המבחן, על טעויות נפוצות ועל איך לכתוב תשובה: ציטוט קצר עם חותמת זמן. אם לא אמר, כתוב שלא אמר.\n"
            + "השמט שיחות חולין, מנהלה וחזרות." + WorkAlone;
    }

    string PastRecordingsInstructions(string course)
    {
        var all = PastTranscripts(course);
        if (all.Count == 0) return "";
        var missing = all.Where(f => !PastDigestReady(course, f)).Select(PastName).ToList();
        return "יש גם הקלטות של הקורס משנים קודמות. הסטודנט כמעט לא למד השנה מהקלטות, ולכן הן מקור חשוב להסברים. קרא את כל התקצירים שלהן ב-\"" + SumitDir + "/past-digests\", ופתח את התמלול המלא ב-\"" + PastRecordings + "\" רק לבדיקת פרט מסוים (לפי חותמת הזמן).\n"
            + "- השתמש בהן כדי ללמד ב'סיכום הקורס' את הנושאים מאפס, במיוחד נושא שסיכום ההרצאה שלו חסר או קצר: ההסבר, הדרך לפתרון ודוגמה שנפתרה בשיעור.\n"
            + "- אילו נושאים נכנסים לדף נקבע לפי הסמסטר הנוכחי והסילבוס. נושא שמופיע רק בהקלטה ישנה נכנס בקצרה, עם הסימון 'מהקלטה משנה קודמת, ודא שזה בחומר השנה'.\n"
            + "- דברים שנאמרו שם על המבחן הם ראיה חלשה יותר: ציין תמיד 'נאמר בשנה קודמת' ואת שם ההקלטה, ואל תציג אותם כאילו נאמרו השנה. בסתירה, החומר של השנה קובע.\n"
            + "- ליד הסבר שנלקח מהקלטה כתוב את שמה ואת חותמת הזמן, כדי שאפשר יהיה לחזור אליה.\n"
            + (missing.Count > 0 ? "- אין תקציר להקלטות: " + string.Join(", ", missing) + ". קרא את התמלולים שלהן ישירות.\n" : "");
    }
}
