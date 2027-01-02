using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

// Deleting a lecture. Nothing is erased: the folder and everything kept under its number step aside into the course's .sumit folder,
// with the same journal as "סידור ההרצאות" (a failure or a crash in the middle puts it back), and can be restored for 30 days.
// After that the files go to the Windows recycle bin.
partial class HitStudent
{
    const string TrashPrefix = "deleted-";
    const int TrashDays = 30;
    static readonly string[] MetaByLecture = { "summaryNotes", "summaryWriters", "sharedSummaries" };

    // For every move of whole lectures: no other work in the course, and no page or PDF of it in use.
    async Task WithQuietCourse(string course, Func<Task> work)
    {
        string busy = OrderBusyReason(course);
        if (busy.Length > 0) throw new Exception(busy);
        string recovered = RecoverOrder(course);
        if (recovered.Length > 0) throw new Exception(recovered);
        orderMoving.Add(course);
        bool gate = false;
        try
        {
            gate = await printGate.WaitAsync(TimeSpan.FromSeconds(60));
            if (!gate) throw new Exception("קובץ PDF של הקורס עדיין נוצר. נסה שוב בעוד דקה.");
            for (int i = 0; syncBusy && i < 150; i++) await Task.Delay(200);
            LeaveCoursePage(course);
            await work();
        }
        finally { orderMoving.Remove(course); if (gate) printGate.Release(); }
    }

    void KeepDetails(string course, string dir)
    {
        string details = Path.Combine(CourseDir(course), ".hit-student.json"), copy = Path.Combine(dir, "course-details.json");
        if (!File.Exists(details)) return;
        if (File.Exists(copy)) File.SetAttributes(copy, FileAttributes.Normal);
        File.Copy(details, copy, true); File.SetAttributes(copy, FileAttributes.Normal);
    }

    static ArrayList LectureRows(Dictionary<string, object> meta) { return (meta.ContainsKey("lectures") ? meta["lectures"] as ArrayList : null) ?? new ArrayList(); }
    bool HasLectureRow(string course, int num) { return LectureRows(LoadMeta(course)).OfType<Dictionary<string, object>>().Any(r => Int(r, "num") == num); }

    internal async Task<string> DeleteLecture(string course, int num)
    {
        if (num < 1 || !ExistingLectures(course).Contains(num)) throw new Exception("הרצאה " + num + " כבר לא קיימת.");
        string id = TrashPrefix + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + num;
        await WithQuietCourse(course, async () =>
        {
            string dir = Path.Combine(OrderDir(course), id), root = CourseDir(course);
            Directory.CreateDirectory(Path.Combine(dir, "aside")); HideSumit(course);
            KeepDetails(course, dir);

            var j = new OrderJournal(); int c = 0;
            string topic = LectureTitleOf(course, num);
            if (topic == "הרצאה " + num) topic = SummaryTopic(StudyPagePath(course, num)) ?? "";
            if (Directory.Exists(LectureDir(course, num))) j.steps.Add(new[] { LectureDir(course, num), Path.Combine(dir, "lecture") });
            foreach (var h in NumberedHelpers(course).Where(h => h.Item2 == num)) j.steps.Add(new[] { h.Item1, Path.Combine(dir, "aside", (++c) + "-" + Path.GetFileName(h.Item1)) });
            string cards = FlashcardsFile(course, StudyPagePath(course, num));
            if (File.Exists(cards)) j.steps.Add(new[] { cards, Path.Combine(dir, "aside", (++c) + "-cards.json") });

            // What the course details hold under this number, so that a new lecture with the same number starts clean.
            var meta = LoadMeta(course); var rows = LectureRows(meta); var kept = new Dictionary<string, object>();
            var row = rows.OfType<Dictionary<string, object>>().FirstOrDefault(r => Int(r, "num") == num);
            foreach (string key in MetaByLecture) { object v; var d = Dict(meta, key); if (d != null && d.TryGetValue(num.ToString(), out v)) { kept[key] = v; d.Remove(num.ToString()); } }
            object chat = null; var chats = Dict(meta, "lectureChatHistories");
            if (chats != null && chats.TryGetValue("lesson:" + num, out chat)) chats.Remove("lesson:" + num);
            var sessions = Dict(meta, "lectureChatSessions"); if (sessions != null) sessions.Remove("lesson:" + num);
            if (row != null) rows.Remove(row);
            meta["lectures"] = rows;
            LoadProgress();
            string read = ProgressKey(course, num); bool wasRead = progress.ContainsKey(read) && (bool)progress[read][0];
            var questions = ReadLearningQuestions(course);
            // Paths are kept relative: the same OneDrive folder sits elsewhere on the student's other computer.
            File.WriteAllText(Path.Combine(dir, "deleted.json"), json.Serialize(new { num = num, title = topic, at = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture), row = row, kept = kept, chat = chat, read = wasRead,
                questions = questions.Where(q => Int(q, "n") == num).ToList(), steps = j.steps.Select(s => s.Select(p => p.Substring(root.Length + 1)).ToArray()).ToList() }), new UTF8Encoding(false));
            try
            {
                await Task.Run(() => MoveLectures(course, new Dictionary<int, int>(), dir, j, null));
                try
                {
                    j.state = "details"; SaveJournal(dir, j);
                    SaveMeta(course, meta);
                    if (HasLectureRow(course, num)) throw new IOException("פרטי הקורס לא נשמרו");
                }
                catch { RollBackOrder(dir, j); throw; }
            }
            catch { if (j.state == "rolled-back") try { Directory.Delete(dir, true); } catch { } throw; }
            j.state = "done"; SaveJournal(dir, j);
            if (wasRead) { progress[read] = new object[] { false, NowMs() }; SaveProgress(); SendProgress(); }
            if (questions.RemoveAll(q => Int(q, "n") == num) > 0) try { File.WriteAllText(LearningQuestionsFile(course), json.Serialize(questions)); } catch { }
            ForgetPublished(course, new List<int> { num });
            AfterLectureMoved(course);
        });
        SendCourseLocal(course);
        return id;
    }

    void AfterLectureMoved(string course)
    {
        // The last reordering can no longer be taken back step by step: its lectures are not the same ones.
        try { File.Delete(Path.Combine(OrderDir(course), "undo.json")); } catch { }
        foreach (string path in summaryChats.Keys.Where(p => IsInside(p, CourseDir(course))).ToList()) summaryChats.Remove(path);
        topicCache.Clear(); orderPlans.Remove(course);
    }

    Dictionary<string, object> ReadDeleted(string dir)
    {
        try
        {
            string file = Path.Combine(dir, "deleted.json"), journal = Path.Combine(dir, "journal.json");
            if (!File.Exists(file) || !File.Exists(journal) || json.Deserialize<OrderJournal>(File.ReadAllText(journal)).state != "done") return null;
            return json.Deserialize<Dictionary<string, object>>(File.ReadAllText(file, Encoding.UTF8));
        }
        catch { return null; }
    }

    List<object> DeletedLectures(string course)
    {
        var list = new List<object>();
        try
        {
            if (!Directory.Exists(OrderDir(course))) return list;
            foreach (string dir in Directory.GetDirectories(OrderDir(course), TrashPrefix + "*").OrderByDescending(d => d))
            {
                var d = ReadDeleted(dir);
                if (d != null) list.Add(new { id = Path.GetFileName(dir), num = Int(d, "num"), title = Str(d, "title"), at = Str(d, "at") });
            }
        }
        catch { }
        return list;
    }

    internal async Task<int> RestoreLecture(string course, string id)
    {
        string dir = Path.Combine(OrderDir(course), id);
        var d = id.StartsWith(TrashPrefix) && Path.GetFileName(id) == id && Directory.Exists(dir) ? ReadDeleted(dir) : null;
        if (d == null) throw new Exception("ההרצאה שנמחקה כבר לא נמצאת כאן.");
        int num = Int(d, "num");
        if (ExistingLectures(course).Contains(num) && !LectureIsEmpty(course, num)) throw new Exception("יש כבר הרצאה " + num + ". תן לה מספר אחר, ואז שחזר.");
        await WithQuietCourse(course, async () =>
        {
            string root = CourseDir(course);
            KeepDetails(course, dir);
            RemoveEmptyFolders(LectureDir(course, num));
            var j = new OrderJournal();
            foreach (ArrayList s in ((ArrayList)d["steps"]).Cast<ArrayList>().Reverse())
            {
                string home = Path.Combine(root, Convert.ToString(s[0])), here = Path.Combine(root, Convert.ToString(s[1]));
                if (!IsInside(home, root) || !IsInside(here, dir)) throw new Exception("פרטי ההרצאה שנמחקה לא תקינים.");
                if (PathThere(here) && !PathThere(home)) j.steps.Add(new[] { here, home });
                else if (here.EndsWith("\\lecture")) throw new Exception("הקבצים של ההרצאה עוד לא הסתנכרנו, או שהתיקייה שלה תפוסה. נסה שוב בעוד רגע.");
            }
            try
            {
                await Task.Run(() => MoveLectures(course, new Dictionary<int, int>(), dir, j, null));
                try
                {
                    j.state = "details"; SaveJournal(dir, j);
                    var meta = LoadMeta(course); var rows = LectureRows(meta);
                    foreach (var r in rows.OfType<Dictionary<string, object>>().Where(r => Int(r, "num") == num).ToList()) rows.Remove(r);
                    var row = Dict(d, "row"); if (row != null) rows.Add(row);
                    meta["lectures"] = rows;
                    foreach (var k in Dict(d, "kept") ?? new Dictionary<string, object>()) { var t = Dict(meta, k.Key) ?? new Dictionary<string, object>(); t[num.ToString()] = k.Value; meta[k.Key] = t; }
                    if (d.ContainsKey("chat") && d["chat"] != null) { var t = Dict(meta, "lectureChatHistories") ?? new Dictionary<string, object>(); t["lesson:" + num] = d["chat"]; meta["lectureChatHistories"] = t; }
                    SaveMeta(course, meta);
                    if (row != null && !HasLectureRow(course, num)) throw new IOException("פרטי הקורס לא נשמרו");
                }
                catch { RollBackOrder(dir, j); throw; }
            }
            // Still a deleted lecture that can be restored.
            catch { if (j.state == "rolled-back") { j.state = "done"; SaveJournal(dir, j); } throw; }
            j.state = "restored"; SaveJournal(dir, j);
            if (Bool(d, "read")) { LoadProgress(); progress[ProgressKey(course, num)] = new object[] { true, NowMs() }; SaveProgress(); SendProgress(); }
            var back = d.ContainsKey("questions") ? d["questions"] as ArrayList : null;
            if (back != null && back.Count > 0) { var all = ReadLearningQuestions(course); all.AddRange(back.OfType<Dictionary<string, object>>()); try { File.WriteAllText(LearningQuestionsFile(course), json.Serialize(all)); } catch { } }
            AfterLectureMoved(course);
            // Only the app's own notes are left in it; anything unexpected keeps the folder.
            if (!Directory.Exists(Path.Combine(dir, "lecture")) && NoFiles(Path.Combine(dir, "aside"))) try { Directory.Delete(dir, true); } catch { }
        });
        SendCourseLocal(course);
        AutoPublishSummary(course);
        return num;
    }

    async void DeleteLectureMessage(Dictionary<string, object> m)
    {
        string course = Str(m, "course"); int num = Int(m, "num");
        try { string id = await DeleteLecture(course, num); Send(new { type = "lectureDeleted", course = course, num = num, id = id, text = "הרצאה " + num + " נמחקה", error = false }); }
        catch (Exception ex) { Send(new { type = "lectureDeleted", course = course, num = num, id = "", text = OrderError(ex), error = true }); }
    }

    async void RestoreLectureMessage(Dictionary<string, object> m)
    {
        string course = Str(m, "course");
        try { int num = await RestoreLecture(course, Str(m, "id")); Send(new { type = "lectureRestored", course = course, num = num, text = "הרצאה " + num + " חזרה", error = false }); }
        catch (Exception ex) { Send(new { type = "lectureRestored", course = course, num = 0, text = OrderError(ex), error = true }); }
    }

    // The order the student set by hand: the same lectures, with the same numbers dealt out differently.
    internal OrderPlan ManualPlan(string course, ArrayList moves)
    {
        var plan = new OrderPlan { Id = Guid.NewGuid().ToString("N"), Course = course };
        foreach (var x in (moves ?? new ArrayList()).OfType<Dictionary<string, object>>())
        {
            int from = Int(x, "from"), to = Int(x, "to");
            if (from != to) { if (plan.Map.ContainsKey(from)) throw new Exception("הסדר לא תקין. סגור את החלון ונסה שוב."); plan.Map[from] = to; }
        }
        if (plan.Map.Count == 0 || !new HashSet<int>(plan.Map.Keys).SetEquals(plan.Map.Values)) throw new Exception("הסדר לא תקין. סגור את החלון ונסה שוב.");
        return plan;
    }

    async void OrganizeManual(Dictionary<string, object> m)
    {
        string course = Str(m, "course");
        try
        {
            string note = await ApplyOrder(ManualPlan(course, m.ContainsKey("moves") ? m["moves"] as ArrayList : null), null, true);
            Send(new { type = "organizeResult", course = course, text = "הסדר החדש נשמר." + note, error = false, undo = true });
        }
        catch (Exception ex) { Send(new { type = "organizeResult", course = course, text = OrderError(ex), error = true, undo = CanUndoOrder(course) }); }
    }

    // ---------- One file of a lecture ----------

    // Files go to the recycle bin of Windows, so a mistake can be taken back. Tests replace it.
    internal Func<string, bool> recycleFile = path =>
    {
        var op = new ShellFileOp { func = 3, from = path + "\0\0", flags = 0x0040 | 0x0010 | 0x0004 | 0x0400 };
        return SHFileOperation(ref op) == 0 && !op.aborted && !File.Exists(path);
    };

    // A file the student added to a lecture (slides, an exercise, a recording with its transcript). Never a summary, never outside the lecture.
    internal void DeleteLectureFile(string course, int num, string path)
    {
        string root = Path.GetFullPath(LectureDir(course, num)).TrimEnd('\\') + "\\", full = Path.GetFullPath(path);
        if (string.IsNullOrWhiteSpace(course) || num < 0 || !full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || IsSummaryFile(full)) throw new Exception("אפשר למחוק כאן רק קובץ שנוסף להרצאה.");
        if (!File.Exists(full)) return;
        if (!recycleFile(full)) throw new Exception("הקובץ לא נמחק. אם הוא פתוח, סגור אותו ונסה שוב.");
        string transcript = Path.Combine(Path.GetDirectoryName(full), Path.GetFileNameWithoutExtension(full) + " " + TranscriptSuffix + ".txt");
        if (full.StartsWith(Path.Combine(root, RecordingFolder) + "\\", StringComparison.OrdinalIgnoreCase) && File.Exists(transcript)) recycleFile(transcript);
    }

    void DeleteLectureFileMessage(Dictionary<string, object> m)
    {
        string course = Str(m, "course"); int num = Int(m, "num");
        try { DeleteLectureFile(course, num, Str(m, "path")); Toast("הקובץ הועבר לסל המיחזור", false); }
        catch (Exception ex) { Toast(ex.Message, true); }
        SendSectionLocal(course, num); SendCourseLocal(course);
    }

    // ---------- After 30 days ----------

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ShellFileOp { public IntPtr hwnd; public uint func; public string from; public string to; public ushort flags; public bool aborted; public IntPtr names; public string title; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref ShellFileOp op);

    internal List<string> ExpiredLectures(string course, DateTime nowUtc)
    {
        if (!Directory.Exists(OrderDir(course))) return new List<string>();
        return Directory.GetDirectories(OrderDir(course), TrashPrefix + "*").Where(dir =>
        {
            var d = ReadDeleted(dir); DateTime at;
            return d != null && DateTime.TryParse(Str(d, "at"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out at) && (nowUtc - at).TotalDays > TrashDays;
        }).ToList();
    }

    void EmptyOldTrash(string course)
    {
        if (selfTest) return;
        Task.Run(() =>
        {
            try
            {
                foreach (string dir in ExpiredLectures(course, DateTime.UtcNow))
                {
                    // To the recycle bin, without questions or windows.
                    var op = new ShellFileOp { func = 3, from = dir + "\0\0", flags = 0x0040 | 0x0010 | 0x0004 | 0x0400 };
                    SHFileOperation(ref op);
                }
            }
            catch { }
        });
    }
}
