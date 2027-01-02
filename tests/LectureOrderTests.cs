using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

// "סידור ההרצאות": renumbering and moving, always on a made-up course in a temporary folder.
// With SUMIT_ORDER_COURSE=<folder of a COPY of a real course> and SUMIT_ORDER_ASK=<text> it also asks the real AI.
class LectureOrderTests { [STAThread] static int Main() { return HitStudent.RunLectureOrderTests(); } }

partial class HitStudent
{
    static T Wait<T>(Func<Task<T>> work) { return Task.Run(work).GetAwaiter().GetResult(); }
    static void Put(string path, string text) { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, text, new UTF8Encoding(false)); }

    // Every file of the course with its content, except the safety copies of the feature itself.
    string Tree(string course)
    {
        using (var sha = SHA256.Create())
            return string.Join("\n", Directory.GetFiles(CourseDir(course), "*", SearchOption.AllDirectories).Where(f => !f.Contains("\\" + SumitDir + "\\order\\")).OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => f.Substring(CourseDir(course).Length) + " " + Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(f)))));
    }

    void MakeCourse(string course, params int[] nums)
    {
        var rows = new ArrayList();
        foreach (int n in nums)
        {
            string d = LectureDir(course, n);
            Put(Path.Combine(d, LecturerNotes, "הרצאה " + (n + 1) + " לוח 2022.txt"), "board of topic " + n);
            Put(Path.Combine(d, Exercises, "List_" + n + ".txt"), "sheet " + n);
            Put(Path.Combine(d, RecordingFolder, "הרצאה מספר " + n + ".mp4"), "video " + n);
            Put(Path.Combine(d, RecordingFolder, "הרצאה מספר " + n + " תמלול.txt"), "words " + n);
            Put(StudyPagePath(course, n), "<html><head><title>קורס - הרצאה " + n + "</title></head><body><h1>הרצאה " + n + ": נושא " + n + "</h1><p>מקור: הרצאה " + n + " לוח 2022.pdf</p>"
                + "<a href=\"../../" + Uri.EscapeDataString("הרצאה " + Math.Max(1, n - 1)) + "/x.html#a\">הרצאה " + Math.Max(1, n - 1) + "</a></body></html>");
            Put(Path.Combine(CourseDir(course), DigestRel(n).Replace('/', '\\')), "תקציר נושא " + n);
            Put(Path.Combine(CourseDir(course), SumitDir, "format", n + ".txt"), "3");
            Put(Path.Combine(CourseDir(course), SumitDir, "l" + n, "core.html"), "work " + n);
            Put(FlashcardsFile(course, StudyPagePath(course, n)), "cards " + n);
            rows.Add(new Dictionary<string, object> { { "num", n }, { "title", "הרצאה " + n }, { "date", "" }, { "due", "" } });
        }
        Put(Path.Combine(CourseDir(course), SumitDir, "course_log.md"), string.Join("\n", nums.Select(n => "| " + n + " | ok | הרצאות/הרצאה " + n + "/סיכום |")));
        SaveMeta(course, new Dictionary<string, object> { { "lectures", rows }, { "summaryNotes", nums.ToDictionary(n => n.ToString(), n => (object)("note " + n)) },
            { "lectureChatHistories", nums.ToDictionary(n => "lesson:" + n, n => (object)new ArrayList { "talk " + n }) } });
    }

    string Topic(string course, int n) { string f = Path.Combine(LectureDir(course, n), Exercises); return Directory.Exists(f) ? string.Join("+", Directory.GetFiles(f).Select(File.ReadAllText)) : "-"; }

    public static int RunLectureOrderTests()
    {
        int failed = 0;
        Action<string, bool> check = (label, ok) => { if (!ok) failed++; Console.WriteLine((ok ? "PASS: " : "FAIL: ") + label); };
        Console.OutputEncoding = Encoding.UTF8; string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "order-" + Guid.NewGuid().ToString("N"));
        using (var app = new HitStudent(new[] { "--demo" }))
        {
            app.settings["studyRoot"] = Path.Combine(root, "courses");
            try
            {
                string real = Environment.GetEnvironmentVariable("SUMIT_ORDER_COURSE");
                if (!string.IsNullOrEmpty(real)) { app.AskRealOrder(real); return 0; }

                // The text of the pages.
                var map = new Dictionary<int, int> { { 11, 10 } };
                check("links and headings follow, source files keep the lecturer's numbers", MapLectureText("הרצאה 11: גרין, בהרצאה 11. הרצאה 11 לוח 2022.pdf; הרצאות/הרצאה 11/תרגילים/הרצאה 11 לוח.pdf; הרצאה 1; הרצאה 110", map)
                    == "הרצאה 10: גרין, בהרצאה 10. הרצאה 11 לוח 2022.pdf; הרצאות/הרצאה 10/תרגילים/הרצאה 11 לוח.pdf; הרצאה 1; הרצאה 110");
                check("an exchange is done in one pass", MapLectureText("הרצאה 2 ואז הרצאה 3", new Dictionary<int, int> { { 2, 3 }, { 3, 2 } }) == "הרצאה 3 ואז הרצאה 2");

                // What the student described: lecture 10's material sits in lecture 11.
                string c = "קורס א";
                app.MakeCourse(c, 1, 2, 9, 11);
                app.progress = new Dictionary<string, object[]> { { c + "|11", new object[] { true, 1L } } };
                string before = app.Tree(c);
                var none = new Dictionary<string, string>();
                var plan = app.ReadOrderPlan(c, "```json\n{\"reply\":\"ok\",\"lectures\":[{\"from\":11,\"to\":10,\"why\":\"w\"}],\"files\":[],\"titles\":[]}\n```", none);
                check("plan is read", plan.Problem == "" && plan.Map.Count == 1 && plan.Map[11] == 10);
                Wait(() => app.ApplyOrder(plan, null, true));
                string page = File.ReadAllText(app.StudyPagePath(c, 10));
                check("the lecture moved with its files", app.Topic(c, 10) == "sheet 11" && !Directory.Exists(app.LectureDir(c, 11)));
                check("its page says the new number", page.Contains("<title>קורס - הרצאה 10<") && page.Contains("<h1>הרצאה 10:") && page.Contains("הרצאה 11 לוח 2022.pdf"));
                check("recording and transcript are named by the new number", File.Exists(Path.Combine(app.LectureDir(c, 10), RecordingFolder, "הרצאה מספר 10.mp4")) && File.Exists(Path.Combine(app.LectureDir(c, 10), RecordingFolder, "הרצאה מספר 10 תמלול.txt")));
                check("digest, cards, format and work folder moved", File.ReadAllText(Path.Combine(app.CourseDir(c), DigestRel(10).Replace('/', '\\'))).Contains("נושא 11") && File.ReadAllText(app.FlashcardsFile(c, app.StudyPagePath(c, 10))) == "cards 11"
                    && File.Exists(Path.Combine(app.CourseDir(c), ".sumit", "format", "10.txt")) && !File.Exists(Path.Combine(app.CourseDir(c), ".sumit", "format", "11.txt")) && Directory.Exists(Path.Combine(app.CourseDir(c), ".sumit", "l10")));
                check("course details moved", app.LectureTitleOf(c, 10) == "הרצאה 10" && app.SummaryNotes(c, 10) == "note 11" && Dict(app.LoadMeta(c), "lectureChatHistories").ContainsKey("lesson:10") && !app.ExistingLectures(c).Contains(11));
                check("the finished tick moved", (bool)app.progress[c + "|10"][0] && !(bool)app.progress[c + "|11"][0]);
                check("the log follows", File.ReadAllText(Path.Combine(app.CourseDir(c), ".sumit", "course_log.md")).Contains("| 10 | ok | הרצאות/הרצאה 10/"));
                check("undo is offered", app.CanUndoOrder(c));
                Task.Run(() => app.UndoOrder(c)).GetAwaiter().GetResult();
                check("undo returns every file as it was", app.Tree(c) == before);
                check("one undo only", !app.CanUndoOrder(c));

                // Lecture 11 is really lecture 10, except one sheet that truly belongs to 11; and one sheet of 9 belongs to 10.
                string nine = Path.Combine(app.LectureDir(c, 9), Exercises, "List_9.txt"), eleven = Path.Combine(app.LectureDir(c, 11), RecordingFolder, "הרצאה מספר 11.mp4");
                var ids = new Dictionary<string, string> { { "F1", nine }, { "F2", eleven } };
                plan = app.ReadOrderPlan(c, "{\"lectures\":[{\"from\":11,\"to\":10}],\"files\":[{\"file\":\"F1\",\"to\":10},{\"file\":\"F2\",\"to\":11}],\"titles\":[{\"num\":10,\"title\":\"משפט גרין\"}]}", ids);
                check("mixed plan is read", plan.Problem == "" && plan.Files.Count == 2 && plan.Files[1].From == 10);
                Wait(() => app.ApplyOrder(plan, null, true));
                check("files reached their lectures", app.Topic(c, 10).Contains("sheet 9") && app.Topic(c, 10).Contains("sheet 11") && app.Topic(c, 9) == "" && File.Exists(Path.Combine(app.LectureDir(c, 11), RecordingFolder, "הרצאה מספר 11.mp4")) && File.Exists(Path.Combine(app.LectureDir(c, 11), RecordingFolder, "הרצאה מספר 11 תמלול.txt")));
                check("the new lecture is listed and the title is set", app.ExistingLectures(c).Contains(11) && app.LectureTitleOf(c, 10) == "משפט גרין");
                Task.Run(() => app.UndoOrder(c)).GetAwaiter().GetResult();
                check("undo of a mixed change returns every file", app.Tree(c) == before);

                // Exchange, and an empty lecture in the way.
                plan = app.ReadOrderPlan(c, "{\"lectures\":[{\"from\":1,\"to\":2},{\"from\":2,\"to\":1}]}", none);
                Wait(() => app.ApplyOrder(plan, null, true));
                check("two lectures changed places", app.Topic(c, 1) == "sheet 2" && app.Topic(c, 2) == "sheet 1");
                Task.Run(() => app.UndoOrder(c)).GetAwaiter().GetResult();
                check("and back", app.Tree(c) == before);
                string e = "קורס ב"; app.MakeCourse(e, 9, 11);
                app.SaveLecture(e, new Dictionary<string, object> { { "num", 10 }, { "title", "" }, { "date", "" }, { "due", "" } });
                plan = app.ReadOrderPlan(e, "{\"lectures\":[{\"from\":11,\"to\":10}]}", none);
                check("an empty lecture takes the free number", plan.Problem == "" && plan.Map[10] == 11);
                Wait(() => app.ApplyOrder(plan, null, true));
                check("nothing was lost there", app.Topic(e, 10) == "sheet 11" && app.LectureIsEmpty(e, 11) && app.ExistingLectures(e).Count == 3);

                // Proposals that must be refused.
                Func<string, string> bad = a => app.ReadOrderPlan(c, a, ids).Problem;
                check("a lecture with material is never pushed aside", bad("{\"lectures\":[{\"from\":1,\"to\":2}]}").Contains("כבר קיימת"));
                check("unknown lecture, number, file and nonsense are refused", bad("{\"lectures\":[{\"from\":5,\"to\":6}]}") != "" && bad("{\"lectures\":[{\"from\":1,\"to\":999}]}") != "" && bad("{\"files\":[{\"file\":\"..\\\\x\",\"to\":1}]}") != "" && bad("hello") != "" && bad("{\"lectures\":[{\"from\":1,\"to\":5},{\"from\":2,\"to\":5}]}") != "");
                check("nothing to change is an answer, not a plan", app.ReadOrderPlan(c, "{\"reply\":\"הכול במקום\",\"lectures\":[],\"files\":[],\"titles\":[]}", none).Empty);

                // The same, when a file goes into the number that became free (a folder with the old name is made on the way).
                string mixed = "{\"lectures\":[{\"from\":11,\"to\":10}],\"files\":[{\"file\":\"F2\",\"to\":11},{\"file\":\"F1\",\"to\":12}]}";
                before = app.Tree(c); int cuts = 0; bool back = true;
                for (int fail = 0; fail < 200 && back; fail++)
                {
                    plan = app.ReadOrderPlan(c, mixed, ids); int at = fail; bool threw = false;
                    app.orderStepHook = i => { if (i == at) throw new IOException("test"); };
                    try { Wait(() => app.ApplyOrder(plan, null, true)); } catch (IOException) { threw = true; }
                    app.orderStepHook = null;
                    if (!threw) { cuts = fail; break; }
                    back = app.Tree(c) == before && !Directory.Exists(app.LectureDir(c, 12)) && !Directory.GetDirectories(Path.Combine(app.CourseDir(c), "הרצאות"), ".order-*").Any();
                }
                check("failure at each of the " + cuts + " steps of a mixed change hides nothing", back && cuts > 10);
                Task.Run(() => app.UndoOrder(c)).GetAwaiter().GetResult();
                check("and it can be undone", app.Tree(c) == before);

                // A recording moved to a lecture that has one by the same name: the pair stays together, and undo gives the old names back.
                string twin = Path.Combine(app.LectureDir(c, 2), RecordingFolder);
                Put(Path.Combine(twin, "הרצאה מספר 9.mp4"), "other video"); Put(Path.Combine(twin, "הרצאה מספר 9 תמלול.txt"), "other words");
                Put(Path.Combine(app.LectureDir(c, 9), Exercises, "hw.pdf"), "a"); Put(Path.Combine(app.LectureDir(c, 9), Exercises, "hw.docx"), "b"); Put(Path.Combine(app.LectureDir(c, 9), Exercises, PointersFolder, "hw - מפנים.pdf"), "p");
                string twins = app.Tree(c);
                var pair = new Dictionary<string, string> { { "F1", Path.Combine(app.LectureDir(c, 9), RecordingFolder, "הרצאה מספר 9.mp4") }, { "F2", Path.Combine(app.LectureDir(c, 9), Exercises, "hw.pdf") }, { "F3", Path.Combine(app.LectureDir(c, 9), Exercises, "hw.docx") } };
                plan = app.ReadOrderPlan(c, "{\"files\":[{\"file\":\"F1\",\"to\":2},{\"file\":\"F2\",\"to\":2},{\"file\":\"F3\",\"to\":2}]}", pair);
                Wait(() => app.ApplyOrder(plan, null, true));
                check("same names: nothing overwritten and the pair stays together", File.ReadAllText(Path.Combine(twin, "הרצאה מספר 9.mp4")) == "other video" && File.ReadAllText(Path.Combine(twin, "הרצאה מספר 9 (2).mp4")) == "video 9" && File.ReadAllText(Path.Combine(twin, "הרצאה מספר 9 (2) תמלול.txt")) == "words 9");
                Task.Run(() => app.UndoOrder(c)).GetAwaiter().GetResult();
                check("undo gives the old names back", app.Tree(c) == twins);
                foreach (string f in new[] { Path.Combine(twin, "הרצאה מספר 9.mp4"), Path.Combine(twin, "הרצאה מספר 9 תמלול.txt"), pair["F2"], pair["F3"], Path.Combine(app.LectureDir(c, 9), Exercises, PointersFolder, "hw - מפנים.pdf") }) File.Delete(f);

                // Course details that cannot be written.
                plan = app.ReadOrderPlan(c, "{\"lectures\":[{\"from\":11,\"to\":10}]}", none); before = app.Tree(c); bool stopped = false;
                using (File.Open(Path.Combine(app.CourseDir(c), ".hit-student.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
                    try { Wait(() => app.ApplyOrder(plan, null, true)); } catch (Exception) { stopped = true; }
                app.RecoverOrder(c);
                check("locked course details: the folders go back", stopped && app.Tree(c) == before);

                // A failure at any step leaves the course exactly as it was.
                before = app.Tree(c); int steps = 0; bool same = true;
                for (int fail = 0; fail < 200; fail++)
                {
                    plan = app.ReadOrderPlan(c, "{\"lectures\":[{\"from\":11,\"to\":10}],\"files\":[{\"file\":\"F1\",\"to\":10}]}", ids);
                    bool threw = false; int at = fail;
                    app.orderStepHook = i => { if (i == at) throw new IOException("test"); };
                    try { Wait(() => app.ApplyOrder(plan, null, true)); } catch (IOException) { threw = true; }
                    app.orderStepHook = null;
                    if (!threw) { steps = fail; break; }
                    if (app.Tree(c) != before) { same = false; break; }
                }
                check("failure at each of the " + steps + " steps puts everything back", same && steps > 10);
                Task.Run(() => app.UndoOrder(c)).GetAwaiter().GetResult();
                check("and the change after them worked and was undone", app.Tree(c) == before);

                // A file open in another program.
                plan = app.ReadOrderPlan(c, "{\"lectures\":[{\"from\":11,\"to\":10}]}", none);
                bool refused = false;
                using (File.Open(Path.Combine(app.LectureDir(c, 11), Exercises, "List_11.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
                    try { Wait(() => app.ApplyOrder(plan, null, true)); } catch (Exception) { refused = true; }
                check("an open file stops the change and nothing moved", refused && app.Tree(c) == before);

                // The computer went off in the middle.
                plan = app.ReadOrderPlan(c, "{\"lectures\":[{\"from\":11,\"to\":10},{\"from\":1,\"to\":2},{\"from\":2,\"to\":1}]}", none);
                bool recovered = true;
                for (int cut = 0; cut < 12; cut++)
                {
                    string dir = Path.Combine(app.OrderDir(c), "zz-crash-" + cut); Directory.CreateDirectory(Path.Combine(dir, "aside"));
                    var j = new OrderJournal { steps = app.OrderSteps(c, plan.Map, plan.Files, dir, Guid.NewGuid().ToString("N")) };
                    for (int i = 0; i <= cut; i++) MovePath(j.steps[i][0], j.steps[i][1]);
                    j.done = cut; app.SaveJournal(dir, j);      // the last move happened but was not written down
                    app.RecoverOrder(c);
                    if (app.Tree(c) != before) recovered = false;
                }
                check("a change cut in the middle is put back next time", recovered);
                string other = Path.Combine(app.OrderDir(c), "zz-other"); Directory.CreateDirectory(other);
                app.SaveJournal(other, new OrderJournal { pc = "OTHER-PC" });
                check("another computer's change is left alone", app.RecoverOrder(c).Contains("OTHER-PC"));
                Directory.Delete(other, true);

                // The messages of the page, from the question to the undo.
                before = app.Tree(c); string heard = null;
                app.orderAiOverride = system => { heard = system; return Task.FromResult("{\"reply\":\"כדאי לשנות\",\"lectures\":[{\"from\":11,\"to\":10,\"why\":\"w\"}]}"); };
                Action<Func<bool>> until = done => { var w = System.Diagnostics.Stopwatch.StartNew(); while (!done() && w.ElapsedMilliseconds < 20000) { System.Windows.Forms.Application.DoEvents(); System.Threading.Thread.Sleep(20); } };
                app.OrganizeAsk(new Dictionary<string, object> { { "course", c }, { "text", "תבדוק" }, { "requestId", "r1" } });
                until(() => !app.orderReading.Contains(c));
                check("the AI gets every lecture and the plan waits for approval", heard != null && heard.Contains("=== הרצאה 11 ===") && heard.Contains("List_11.txt") && app.orderPlans.ContainsKey(c) && app.Tree(c) == before);
                app.OrganizeApply(new Dictionary<string, object> { { "course", c }, { "planId", "wrong" } });
                check("a wrong plan id does nothing", app.Tree(c) == before);
                app.OrganizeApply(new Dictionary<string, object> { { "course", c }, { "planId", app.orderPlans[c].Id } });
                until(() => !app.orderMoving.Contains(c));
                check("approval carries it out", app.Topic(c, 10) == "sheet 11");
                app.OrganizeUndo(new Dictionary<string, object> { { "course", c } });
                until(() => !app.CanUndoOrder(c) && !app.orderMoving.Contains(c));
                check("and undo through the page", app.Tree(c) == before);
                if (app.Tree(c) != before) { Console.WriteLine("busy=" + app.OrderBusyReason(c) + " can=" + app.CanUndoOrder(c)); var x = before.Split('\n'); var y = app.Tree(c).Split('\n'); Console.WriteLine(string.Join("\n", x.Except(y).Select(l => "- " + l).Concat(y.Except(x).Select(l => "+ " + l)).Take(8))); }

                app.summaryQueued.Add(c + "|2");
                check("waits while a summary is being made", app.OrderBusyReason(c).Length > 0);
                app.summaryQueued.Clear();

                // Deleting a lecture: everything under its number leaves, nothing is lost, and it comes back exactly.
                c = "קורס מחיקה"; app.MakeCourse(c, 1, 2, 3);
                app.progress[c + "|2"] = new object[] { true, 1L };
                Put(app.LearningQuestionsFile(c), "[{\"n\":2,\"q\":\"a\"},{\"n\":3,\"q\":\"b\"}]");
                before = app.Tree(c);
                Func<string> row2 = () => app.json.Serialize(LectureRows(app.LoadMeta(c)).OfType<Dictionary<string, object>>().FirstOrDefault(r => Int(r, "num") == 2));
                string row = row2(), gone = Wait(() => app.DeleteLecture(c, 2));
                check("a deleted lecture leaves the course", !app.ExistingLectures(c).Contains(2) && !Directory.Exists(app.LectureDir(c, 2)) && app.Topic(c, 1) == "sheet 1" && app.Topic(c, 3) == "sheet 3");
                check("nothing of it waits for a new lecture 2", app.SummaryNotes(c, 2) == "" && !Dict(app.LoadMeta(c), "lectureChatHistories").ContainsKey("lesson:2") && !(bool)app.progress[c + "|2"][0]
                    && !File.Exists(Path.Combine(app.CourseDir(c), DigestRel(2).Replace('/', '\\'))) && !File.Exists(app.FlashcardsFile(c, app.StudyPagePath(c, 2))) && app.ReadLearningQuestions(c).Count == 1);
                check("it is listed with its topic", app.json.Serialize(app.DeletedLectures(c)).Contains("נושא 2") && app.DeletedLectures(c).Count == 1);
                for (int i = 0; i < 9; i++) { var swap = app.ReadOrderPlan(c, "{\"lectures\":[{\"from\":1,\"to\":3},{\"from\":3,\"to\":1}]}", none); Wait(() => app.ApplyOrder(swap, null, true)); if (i == 8) Task.Run(() => app.UndoOrder(c)).GetAwaiter().GetResult(); }
                check("later reordering does not throw it away", app.DeletedLectures(c).Count == 1);
                Put(Path.Combine(app.LectureDir(c, 2), Exercises, "new.txt"), "new");
                string why = ""; try { Wait(() => app.RestoreLecture(c, gone)); } catch (Exception ex) { why = ex.Message; }
                check("it never lands on a new lecture with the same number", why.Contains("יש כבר הרצאה 2") && app.Topic(c, 2) == "new");
                Directory.Delete(app.LectureDir(c, 2), true);
                app.orderStepHook = i => { if (i == 3) throw new IOException("locked"); };
                why = ""; try { Wait(() => app.RestoreLecture(c, gone)); } catch (Exception ex) { why = ex.Message; }
                check("a restore that fails in the middle can be tried again", why.Length > 0 && !Directory.Exists(app.LectureDir(c, 2)) && app.DeletedLectures(c).Count == 1);
                app.orderStepHook = null;
                Wait(() => app.RestoreLecture(c, gone));
                check("restore returns every file and detail", app.Topic(c, 2) == "sheet 2" && File.Exists(app.FlashcardsFile(c, app.StudyPagePath(c, 2))) && File.ReadAllText(app.StudyPagePath(c, 2)).Contains("נושא 2") && row2() == row
                    && app.SummaryNotes(c, 2) == "note 2" && Dict(app.LoadMeta(c), "lectureChatHistories").ContainsKey("lesson:2") && (bool)app.progress[c + "|2"][0] && app.ReadLearningQuestions(c).Count == 2);
                check("and leaves nothing behind", app.DeletedLectures(c).Count == 0 && !Directory.GetDirectories(app.OrderDir(c), TrashPrefix + "*").Any());

                string intact = app.Tree(c);
                app.orderStepHook = i => { if (i == 2) throw new IOException("locked"); };
                why = ""; try { Wait(() => app.DeleteLecture(c, 2)); } catch (Exception ex) { why = ex.Message; }
                app.orderStepHook = null;
                check("a delete that fails in the middle changes nothing", why.Length > 0 && app.Tree(c) == intact && app.DeletedLectures(c).Count == 0 && app.ExistingLectures(c).Contains(2));
                app.summaryQueued.Add(c + "|3");
                why = ""; try { Wait(() => app.DeleteLecture(c, 2)); } catch (Exception ex) { why = ex.Message; }
                app.summaryQueued.Clear();
                check("no deleting while a summary is being made", why.Length > 0 && app.ExistingLectures(c).Contains(2));
                Wait(() => app.DeleteLecture(c, 2));
                check("only after 30 days it goes to the recycle bin", app.ExpiredLectures(c, DateTime.UtcNow.AddDays(29)).Count == 0 && app.ExpiredLectures(c, DateTime.UtcNow.AddDays(31)).Count == 1);

                // The order set by hand.
                Func<string, ArrayList> moves = s => (ArrayList)app.json.Deserialize<Dictionary<string, object>>("{\"m\":" + s + "}")["m"];
                string one = app.Topic(c, 1), three = app.Topic(c, 3);
                Wait(() => app.ApplyOrder(app.ManualPlan(c, moves("[{\"from\":1,\"to\":3},{\"from\":3,\"to\":1}]")), null, true));
                check("lectures dragged by hand changed places", app.Topic(c, 1) == three && app.Topic(c, 3) == one);
                why = ""; try { app.ManualPlan(c, moves("[{\"from\":1,\"to\":3}]")); } catch (Exception ex) { why = ex.Message; }
                check("two lectures never get one number", why.Length > 0);

                // One wrong file is taken out of a lecture: to the recycle bin, and only files of that lecture.
                var binned = new List<string>(); app.recycleFile = f => { binned.Add(Path.GetFileName(f)); File.Delete(f); return true; };
                string rec = Path.Combine(app.LectureDir(c, 1), RecordingFolder); string video = Directory.GetFiles(rec, "*.mp4").First();
                app.DeleteLectureFile(c, 1, Directory.GetFiles(Path.Combine(app.LectureDir(c, 1), LecturerNotes)).First());
                app.DeleteLectureFile(c, 1, video);
                check("a file and a recording with its transcript are deleted", binned.Count == 3 && Directory.GetFiles(rec).Length == 0 && Directory.GetFiles(Path.Combine(app.LectureDir(c, 1), LecturerNotes)).Length == 0);
                int refusedFiles = 0;
                foreach (string wrong in new[] { app.StudyPagePath(c, 1), Directory.GetFiles(Path.Combine(app.LectureDir(c, 3), Exercises)).First(), Path.Combine(app.LectureDir(c, 1), "..", "..", ".hit-student.json"), app.LectureDir(c, 1) })
                    try { app.DeleteLectureFile(c, 1, wrong); } catch { refusedFiles++; }
                check("a summary, another lecture's file or a course file is refused", refusedFiles == 4 && binned.Count == 3);

                // A friend's file: only the ticked summaries, and into this course also when his is named differently.
                string box = Path.Combine(root, "box"); Directory.CreateDirectory(box);
                Put(app.StudyPagePath(c, 1), "<html><body><h1>א</h1></body></html>"); Put(app.StudyPagePath(c, 3), "<html><body><h1>ב</h1></body></html>");
                var idx = new Dictionary<string, object>();
                check("only ticked summaries go into the file", app.PublishCourseTo(box, c, idx, null, new HashSet<int> { 3 }) == 1 && Directory.GetFiles(box, "*.zip", SearchOption.AllDirectories).Length == 1);
                app.WriteSyncIndex(box, idx); app.AimSharedCourse(box, "שם אחר");
                app.SaveMeta("שם אחר", new Dictionary<string, object>()); string id = Str(app.settings, "syncId"); app.settings["syncId"] = "friend";
                Wait(async () => { await app.ImportFromFolder(box, null, true); return 0; });
                app.settings["syncId"] = id;
                check("it lands in the course it was opened from", ((IEnumerable)app.SharedSummaries("שם אחר", 3)).Cast<object>().Count() == 1);

                // The topic on the card, also when the page carries its fonts before the heading.
                string far = Path.Combine(root, "far.html");
                foreach (int pad in new[] { 10, 199990, 199999, 200001, 700000 }) { Put(far, "<html><head><style>" + new string('x', pad) + "</style></head><body><h1 class=\"a\">הרצאה 4: חיכוך <b>ותנועה</b></h1><p>x</p></body></html>"); app.topicCache.Clear(); check("topic after " + pad, app.SummaryTopic(far) == "חיכוך ותנועה"); }
                DateTime old = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc); File.SetLastWriteTimeUtc(far, old);
                app.PrepareStudyPage(far);
                check("a refreshed page keeps its time and waits for its formulas", File.GetLastWriteTimeUtc(far) == old && File.ReadAllText(far).Contains("sumit-wait"));
            }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL: " + ex); }
            finally { try { Directory.Delete(root, true); } catch { } }
        }
        Console.WriteLine(failed == 0 ? "PASS: lecture order" : failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    void AskRealOrder(string copy)
    {
        Console.OutputEncoding = Encoding.UTF8; settings["studyRoot"] = Path.GetDirectoryName(copy); string course = Path.GetFileName(copy);
        string apply = Environment.GetEnvironmentVariable("SUMIT_ORDER_APPLY");
        if (!string.IsNullOrEmpty(apply))      // a given change on the copy, and with SUMIT_ORDER_UNDO=1 back again
        {
            string before = Tree(course); var took = System.Diagnostics.Stopwatch.StartNew();
            var change = ReadOrderPlan(course, apply, new Dictionary<string, string>());
            Console.WriteLine("problem=[" + change.Problem + "] note=" + Wait(() => ApplyOrder(change, null, true)) + " " + took.ElapsedMilliseconds + " ms");
            if (Environment.GetEnvironmentVariable("SUMIT_ORDER_UNDO") == "1") { Task.Run(() => UndoOrder(course)).GetAwaiter().GetResult(); Console.WriteLine("same as before: " + (Tree(course) == before)); }
            return;
        }
        var ids = new Dictionary<string, string>(); var scans = new Dictionary<string, byte[]>();
        var window = Handle;      // the AI process reports through the window
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string context = Wait(() => OrderContext(course, ids, scans));
        Console.WriteLine("context " + context.Length + " chars, " + scans.Count + " scans, " + clock.ElapsedMilliseconds + " ms");
        File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "context.txt"), context);
        foreach (string ask in (Environment.GetEnvironmentVariable("SUMIT_ORDER_ASK") ?? "").Split('|'))
        {
            clock.Restart();
            var pics = scans.OrderBy(s => s.Key).ToList();
            var asking = Task.Run(() => SummaryClaude(OrderRules + (pics.Count > 0 ? "\nהתמונות המצורפות, לפי הסדר: " + string.Join(", ", pics.Select(p => p.Key)) : "") + "\n\n" + context, new List<Tuple<string, string>> { Tuple.Create("user", ask) }, pics.Count > 0 ? pics[0].Value : null, pics.Skip(1).Select(p => p.Value).ToList(), Environment.GetEnvironmentVariable("SUMIT_ORDER_MODEL") ?? "opus"));
            while (!asking.IsCompleted) { System.Windows.Forms.Application.DoEvents(); System.Threading.Thread.Sleep(30); }
            var r = asking.Result;
            var plan = ReadOrderPlan(course, r.Text, ids);
            Console.WriteLine("ASK " + ask + (r.Error ? " ERROR" : "") + "\n" + r.Text + "\nproblem=[" + plan.Problem + "] map=" + string.Join(",", plan.Map.Select(k => k.Key + ">" + k.Value)) + " files=" + string.Join(",", plan.Files.Select(f => Path.GetFileName(f.Path) + ":" + f.From + ">" + f.To)) + " " + clock.ElapsedMilliseconds + " ms\n");
        }
    }
}
