using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

// The exam's formula sheet belongs to the course: the student attaches it once (or the app finds it among the course files),
// it is read once into text, and every summary, exam page and chat gets that text. Without a sheet the app asks for one.
partial class HitStudent
{
    const string SheetFolder = "דף נוסחאות";
    const string SheetTextRel = SumitDir + "/formula-sheet.md";
    readonly HashSet<string> sheetReadFailed = new HashSet<string>(StringComparer.OrdinalIgnoreCase), sheetReading = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    // Of the files whose name says "formulas": never the extended sheet, a lecture about formulas, a midterm or an exam that has the sheet inside.
    internal static string BestFormulaSheet(IEnumerable<string> files)
    {
        return files.Where(f => !Regex.IsMatch(Path.GetFileNameWithoutExtension(f), @"special|מורחב|lect|הרצאה|with.?formul|בוחן|midterm|solution|פתרון", RegexOptions.IgnoreCase))
            .OrderBy(f => f.IndexOf("CS24", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0).FirstOrDefault() ?? "";
    }

    // The sheet of the course, relative to its folder; empty when there is none.
    string FormulaSheetOf(string course)
    {
        var meta = LoadMeta(course);
        if (Bool(meta, "noFormulaSheet")) return "";
        string chosen = Str(meta, "formulaSheet");
        if (chosen.Length > 0 && !Path.IsPathRooted(chosen) && chosen.IndexOf("..", StringComparison.Ordinal) < 0 && File.Exists(Path.Combine(CourseDir(course), chosen.Replace('/', '\\')))) return chosen;
        return BestFormulaSheet(FormulaSheets(course));
    }

    internal static string SheetMark(string file) { return "<!-- sheet: " + Path.GetFileName(file) + " | " + new FileInfo(file).Length + " -->"; }

    // What is written on the sheet, as text; empty until it was read, and when another file became the sheet.
    string FormulaSheetText(string course)
    {
        try
        {
            string sheet = FormulaSheetOf(course), file = Path.Combine(CourseDir(course), SheetTextRel.Replace('/', '\\'));
            if (sheet.Length == 0 || !File.Exists(file)) return "";
            string text = File.ReadAllText(file, Encoding.UTF8).TrimStart('\uFEFF');
            string mark = SheetMark(Path.Combine(CourseDir(course), sheet.Replace('/', '\\')));
            return text.StartsWith(mark, StringComparison.Ordinal) ? text.Substring(mark.Length).Trim() : "";
        }
        catch (IOException) { return ""; }
        catch (UnauthorizedAccessException) { return ""; }
    }

    // For an AI that works in the course folder.
    string FormulaSheetContext(string course)
    {
        string sheet = FormulaSheetOf(course);
        if (sheet.Length == 0) return Bool(LoadMeta(course), "noFormulaSheet")
            ? "\nדף נוסחאות: בקורס הזה אין דף נוסחאות במבחן. הסטודנט צריך לזכור כל נוסחה."
            : "\nדף נוסחאות: הסטודנט עוד לא צירף את דף הנוסחאות של המבחן. אל תנחש מה כתוב בו ואל תסמן נוסחה כנמצאת או לא נמצאת בו.";
        return "\nדף הנוסחאות של המבחן: \"" + sheet + "\"." + " התוכן שלו כטקסט נמצא ב-\"" + SheetTextRel + "\"; קרא אותו לפני שאתה כותב נוסחה. אם הקובץ הזה לא קיים, פתח את הדף עצמו כתמונות וקרא נוסחה אחר נוסחה."
            + " פותרים עם הנוסחאות שבדף, באותם סימנים. נוסחה שלא כתובה בו: אומרים במשפט אחד שהיא לא בדף וצריך לזכור אותה, וכותבים אותה מוכנה. לא מפתחים אותה בתוך הפתרון.";
    }

    // For a chat that sees only what is in its prompt.
    string FormulaSheetForChat(string course)
    {
        string text = FormulaSheetText(course);
        if (text.Length == 0) return FormulaSheetOf(course).Length > 0 ? "\nדף הנוסחאות של המבחן מצורף לקורס אבל עוד לא נקרא. אם שואלים מה כתוב בו, אמור שהאפליקציה עוד קוראת אותו." : FormulaSheetContext(course);
        return "\n\n=== דף הנוסחאות שהסטודנט מקבל במבחן ===\n" + Trunc(text, 16000)
            + "\n=== סוף דף הנוסחאות ===\nפתור עם הנוסחאות שבדף, באותם סימנים. כשנוסחה כתובה בו, השתמש בה ישר ואל תפתח אותה. כשהיא לא כתובה בו, אמור 'לא בדף הנוסחאות, צריך לזכור' והשתמש בה מוכנה. אל תפתח אותה אלא אם הסטודנט ביקש לדעת מאיפה היא באה. אל תאמר שאינך יודע מה כתוב בדף.";
    }

    object FormulaSheetState(string course)
    {
        string sheet = FormulaSheetOf(course);
        return new
        {
            name = sheet.Length > 0 ? Path.GetFileName(sheet) : "", path = sheet.Length > 0 ? Path.Combine(CourseDir(course), sheet.Replace('/', '\\')) : "",
            none = Bool(LoadMeta(course), "noFormulaSheet"), read = FormulaSheetText(course).Length > 0, reading = sheetReading.Contains(course)
        };
    }

    void SetFormulaSheet(string course, string action)
    {
        var meta = LoadMeta(course);
        if (action == "none" || action == "ask")
        {
            if (action == "none") meta["noFormulaSheet"] = true; else meta.Remove("noFormulaSheet");
            SaveMeta(course, meta); SendCourseLocal(course);
            return;
        }
        string picked;
        using (var dlg = new OpenFileDialog { Title = "בחר את דף הנוסחאות של המבחן", Filter = "דף נוסחאות|*.pdf;*.png;*.jpg;*.jpeg", InitialDirectory = Directory.Exists(CourseDir(course)) ? CourseDir(course) : "" })
        {
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            picked = dlg.FileName;
        }
        try
        {
            string root = Path.GetFullPath(CourseDir(course)).TrimEnd('\\') + "\\", full = Path.GetFullPath(picked);
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                // A copy inside the course, so the other computer has it too. A different file with this name is never replaced.
                string dir = Path.Combine(root, SheetFolder), name = Path.GetFileNameWithoutExtension(full), ext = Path.GetExtension(full);
                Directory.CreateDirectory(dir);
                string target = Path.Combine(dir, name + ext);
                for (int i = 2; File.Exists(target) && !SameFile(target, full); i++) target = Path.Combine(dir, name + " (" + i + ")" + ext);
                if (!File.Exists(target)) File.Copy(full, target);
                full = target;
            }
            meta = LoadMeta(course);
            meta["formulaSheet"] = full.Substring(root.Length).Replace('\\', '/'); meta.Remove("noFormulaSheet");
            SaveMeta(course, meta);
            sheetReadFailed.Remove(course);
            // The text of the sheet that was replaced; the new one is read right away.
            if (FormulaSheetText(course).Length == 0) { string old = Path.Combine(CourseDir(course), SheetTextRel.Replace('/', '\\')); if (File.Exists(old)) File.Delete(old); }
            SendCourseLocal(course);
            Toast("דף הנוסחאות צורף לקורס.", false);
            var reading = ReadFormulaSheet(course, s => { });
        }
        catch (Exception ex) { Toast("לא הצלחתי לצרף את דף הנוסחאות: " + Trunc(ex.Message, 140), true); }
    }

    static bool SameFile(string a, string b)
    {
        return new FileInfo(a).Length == new FileInfo(b).Length && File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b));
    }

    internal static string SheetTextProblem(string text)
    {
        int formulas = Regex.Matches(text ?? "", @"\$[^$]+\$").Count;
        return formulas < 3 ? "פחות משלוש נוסחאות" : Regex.Matches(text, @"\$").Count % 2 != 0 ? "סימן $ לא סגור" : "";
    }

    // Reads the sheet once. Nothing waits for a failure: the next summary opens the file itself.
    async Task ReadFormulaSheet(string course, Action<string> status)
    {
        string key = "sheet|" + course, sheet = FormulaSheetOf(course);
        if (sheet.Length == 0 || FormulaSheetText(course).Length > 0 || sheetReadFailed.Contains(course) || !AiReadyOrSay(t => { }) || !sheetReading.Add(course)) return;
        string draft = Path.Combine(CourseDir(course), SumitDir, "formula-sheet.draft.md"), final = Path.Combine(CourseDir(course), SheetTextRel.Replace('/', '\\'));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(draft));
            if (File.Exists(draft)) File.Delete(draft);
            var run = CourseTask(key, course, status, "המשימה היחידה: להעתיק את דף הנוסחאות \"" + sheet + "\" לטקסט, לקובץ \"" + SumitDir + "/formula-sheet.draft.md\" (UTF-8). אל תשנה ואל תיצור שום קובץ אחר בתיקיית הקורס.\n"
                + "פתח כל עמוד כתמונה ברזולוציה גבוהה, כי הטקסט שבתוך ה-PDF משבש נוסחאות. העתק כל נוסחה בדיוק כפי שהיא כתובה, באותם סימנים, ב-LaTeX בתוך $...$, שורה לכל נוסחה, עם הכותרות והמילים שבדף ולפי הסדר. אל תוסיף נוסחה שלא כתובה, אל תתקן ואל תסביר. מה שלא קריא: כתוב [לא קריא]. בסוף השווה שוב כל עמוד לתמונה." + WorkAlone);
            SendCourseLocal(course);
            await run;
            string text = File.Exists(draft) ? File.ReadAllText(draft, Encoding.UTF8).Trim() : "", problem = SheetTextProblem(text);
            if (problem.Length == 0 && FormulaSheetOf(course) == sheet)
                File.WriteAllText(final, SheetMark(Path.Combine(CourseDir(course), sheet.Replace('/', '\\'))) + "\n" + text, new UTF8Encoding(false));
            else sheetReadFailed.Add(course);
        }
        catch (Exception ex) { sheetReadFailed.Add(course); Diagnostic("formula-sheet", "read", FailureKind(ex.Message)); }
        finally { sheetReading.Remove(course); try { File.Delete(draft); } catch { } SendCourseLocal(course); }
    }
}
