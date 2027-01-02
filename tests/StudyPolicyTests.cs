using System;
using System.IO;
using System.Linq;
class StudyPolicyTests
{
    static void Check(bool value, string name) { if (!value) throw new Exception(name); Console.WriteLine("PASS " + name); }
    static string Card(string body) { return "<details class='q' id='use-1'><summary>Question</summary><div class='qbody'>" + body + "</div></details>"; }
    [STAThread] static void Main(string[] args)
    {
        string statement = "<section class='question-statement' data-source='sheet.pdf, p1, Q1'><h4>Question</h4><p>A train moves at 34 m/s. Find its distance after 10 seconds.</p></section>";
        Check(HitStudent.MissingQuestionStatements(Card(statement + "<details class='reveal'><summary>Solution</summary>340 m</details>")).Count == 0, "complete sourced statement before solution accepted");
        Check(HitStudent.MissingQuestionStatements(Card("<p>Hint only</p><details><summary>Solution</summary>340 m</details>")).Count == 1, "solution without question rejected");
        Check(HitStudent.MissingQuestionStatements(Card("<details><summary>Solution</summary>" + statement + "</details>")).Count == 1, "statement hidden inside solution rejected");
        Check(HitStudent.MissingQuestionStatements(Card(statement.Replace("data-source='sheet.pdf, p1, Q1'", ""))).Count == 1, "missing source rejected");
        Check(HitStudent.MissingQuestionStatements(Card("<!--" + statement + "-->")).Count == 1, "comment cannot satisfy question check");
        Check(HitStudent.MissingQuestionStatements(Card(statement) + Card("<p>Only answer</p>")).Count == 1, "every subpart checked independently");
        Check(HitStudent.MissingQuestionStatements("<h1>Summary without exercises</h1>").Count == 1, "missing exercise section rejected");
        // The figure a question refers to must be inside the question, not only in the answer.
        string svg = "<figure id='fig'><svg><defs><marker id='tip'/></defs><circle r='2' marker-end='url(#tip)'/></svg><figcaption>אלקטרון סביב גרעין</figcaption></figure>";
        Func<string, string, string, string> q = (id, text, figure) => "<details class='q' id='" + id + "'><div class='qbody'><section class='question-statement' data-source='sheet.pdf, p1'><p>" + text + "</p>" + figure + "<p class='question-source'>מקור</p></section><details class='reveal'>" + svg + "</details></div></details>";
        Check(HitStudent.MissingStatementFigures(q("a", "אלקטרון מסתובב סביב גרעין (ציור 8-1).", "")).Single() == "a (ציור 8-1)", "figure only in the solution is reported");
        Check(HitStudent.MissingStatementFigures(q("a", "אלקטרון מסתובב סביב גרעין (ציור 8-1).", svg)).Count == 0, "figure inside the question accepted");
        Check(HitStudent.MissingStatementFigures(q("a", "הגופים קשורים בחוט, כמתואר באיור.", "")).Count == 1, "unnumbered figure reference is noticed");
        Check(HitStudent.MissingStatementFigures(q("a", "שרטטו את גרף הפונקציה וחשבו את השטח.", "")).Count == 0, "a drawing the student is asked for stays in the solution");
        Check(HitStudent.MissingStatementFigures(q("a", "ראו ציור 2.", "").Replace("data-source", "data-figure='missing' data-source")).Count == 0, "a figure missing from the source can be declared");
        string shared = HitStudent.ShareStatementFigures(q("a", "(א) ציור 8-1", svg) + q("b", "(ב) ציור 8\u20111".Replace('\u2011', '-'), "") + q("c", "ציור 8-2", ""));
        Check(HitStudent.MissingStatementFigures(shared).Single() == "c (ציור 8-2)" && shared.Contains("id='tip-c1-b'") && shared.Contains("url(#tip-c1-b)") && shared.Contains("id='tip'"), "subparts receive the shared figure with their own ids");
        Check(HitStudent.ShareStatementFigures(shared) == shared && HitStudent.MissingQuestionStatements(shared).Count == 0, "sharing figures is stable and keeps the cards valid");
        Check(HitStudent.ShareStatementFigures(q("a", "ציור 1", svg) + q("b", "ציור 1", "").Replace("sheet.pdf", "other.pdf")).Contains("-c1-") == false, "a figure is not copied between different sheets");
        Check(HitStudent.MissingStatementFigures(q("a", "ראו ציור 2.", svg.Replace("אלקטרון סביב גרעין", "ציור 2. החיצים הם תוספת לפתרון"))).Single().StartsWith("a (ציור 2) ["), "a question figure with parts of the solution is reported");
        Func<string, string> steps = why => "<details class=\"q\" id=\"s\"><details class=\"reveal\"><div class=\"step\">" + why + "$$a=b$$</div><div class=\"step\">" + why + "$$b=c$$</div></details></details>";
        Check(HitStudent.UnexplainedSteps(steps("<b>צעד 1</b>")).Single() == "s (2 צעדים)" && HitStudent.UnexplainedSteps(steps("<p>מחלקים את שני האגפים במסה</p>")).Count == 0, "formula steps without an explanation are found");
        // The exam page: one short page per topic, with a figure and without English words.
        string template = File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "engine", "templates", "exam_topic.html"));
        Func<string, string> page = extra => "<div class='wrap'>" + string.Concat(Enumerable.Range(1, 4).Select(i => template.Replace("t-exact", "t-" + i))) + extra + "</div>";
        Check(HitStudent.ExamPageIssues(page("")).Count == 0, "the topic template passes its own check: " + string.Join("; ", HitStudent.ExamPageIssues(page(""))));
        Check(HitStudent.ExamPageIssues(page(""), true).Count == 0 && HitStudent.ExamPageIssues(page("").Replace(" data-sheet=\"yes\"", ""), true).All(i => i.Contains("דף הנוסחאות")) && HitStudent.ExamPageIssues(page("").Replace(" data-sheet=\"yes\"", ""), true).Count == 4 && HitStudent.ExamPageIssues(page("").Replace(" data-sheet=\"yes\"", "")).Count == 0, "with a formula sheet attached every formula says whether it is on it");
        Check(HitStudent.ExamPageIssues(page("<section class='topic' id='t-h'><h2>גבולות</h2><p>המרצה אמר שזה יהיה במבחן</p></section>")).Any(i => i.Contains("המרצה אמר")), "what the lecturer said is not written on the exam page");
        var talk = HitStudent.ExamTalkLines("[00:01] א: שלום לכולם\n[00:02] א: מבחינה גיאומטרית זה שטח\n[00:03] א: נקודה\n[00:04] א: עוד נקודה\n[00:05] א: ועוד\n[00:06] א: סביר להניח שזה יהיה במבחן\n[00:07] א: כי זה חוזר", 1000);
        Check(talk.Count == 3 && talk[1].Contains("סביר להניח") && !talk.Any(l => l.Contains("גיאומטרית")), "exam talk in a transcript is collected with the lines around it");
        Check(HitStudent.ExamPageIssues(page("<section class='topic' id='practice'><h2>6. מבחן תרגול</h2><p>5 שאלות של 25 נקודות</p></section>")).Single().Contains("אין מתחתיה שאלות"), "a practice exam without questions is reported");
        Check(HitStudent.ExamPageIssues(page("<section class='topic' id='practice'><h2>מבחן תרגול</h2><h3>חלק א</h3><details class='q' id='pa-1'></details></section>")).Count == 0, "a practice exam with questions passes");
        Check(HitStudent.ExamPageIssues("<h2 id='course-summary'>סיכום</h2><p>טקסט</p>").Single().Contains("לא מחולק"), "an exam page that is not divided by topics is sent back");
        string words = string.Join(" ", Enumerable.Repeat("מילה", 400));
        Check(HitStudent.ExamPageIssues(page("<section class='topic' id='t-x'><svg></svg><p>" + words + "</p></section>")).Single().Contains("עמוס"), "an overloaded topic is reported");
        Check(HitStudent.ExamPageIssues(page("<section class='topic' id='t-x'><svg></svg><details><p>" + words + "</p></details></section>")).Count == 0, "a long folded solution is allowed");
        Check(HitStudent.ExamPageIssues(page("<section class='topic' id='t-x'><p>the general solution with separation $x$</p></section>")).Count == 2, "a topic without a figure and with English text is reported");
        string dir = Path.Combine(Path.GetTempPath(), "sumit-img-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Path.Combine(dir, "img"));
        File.WriteAllBytes(Path.Combine(dir, "img", "a b.png"), new byte[] { 1, 2, 3 }); File.WriteAllText(Path.Combine(dir, "secret.png"), "x");
        string embedded = HitStudent.EmbedPagePictures("<img alt='x' src=\"img/a%20b.png\"><img src='img/../secret.png'><img src='img/none.png'>", dir);
        Check(embedded == "<img alt='x' src=\"data:image/png;base64,AQID\"><img src='img/../secret.png'><img src='img/none.png'>", "pictures beside the page are embedded, and only from its img folder");
        Directory.Delete(dir, true);
        if (args.Length > 0) Check(HitStudent.MissingQuestionStatements(File.ReadAllText(args[0])).Count == 0, "real physics homework passes structure check");
    }
}
