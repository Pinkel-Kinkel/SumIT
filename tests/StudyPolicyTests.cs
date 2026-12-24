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
        string dir = Path.Combine(Path.GetTempPath(), "sumit-img-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Path.Combine(dir, "img"));
        File.WriteAllBytes(Path.Combine(dir, "img", "a b.png"), new byte[] { 1, 2, 3 }); File.WriteAllText(Path.Combine(dir, "secret.png"), "x");
        string embedded = HitStudent.EmbedPagePictures("<img alt='x' src=\"img/a%20b.png\"><img src='img/../secret.png'><img src='img/none.png'>", dir);
        Check(embedded == "<img alt='x' src=\"data:image/png;base64,AQID\"><img src='img/../secret.png'><img src='img/none.png'>", "pictures beside the page are embedded, and only from its img folder");
        Directory.Delete(dir, true);
        if (args.Length > 0) Check(HitStudent.MissingQuestionStatements(File.ReadAllText(args[0])).Count == 0, "real physics homework passes structure check");
    }
}
