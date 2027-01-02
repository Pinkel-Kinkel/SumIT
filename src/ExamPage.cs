using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// The end-of-semester exam page: a short page for each topic of the course, always in the same order.
// The student reads it under stress before the exam, so little is visible at once and everything else is folded.
partial class HitStudent
{
    internal const int ExamTopicMaxWords = 260;

    const string ExamPrepPolicy =
        "דף ההכנה למבחן (בסוף הסמסטר): הדף שממנו הסטודנט חוזר על כל הקורס. הוא לחוץ, ולכן הדף חייב להיות רגוע, קצר לעין ומסודר לפי נושאים. הכללים כאן גוברים על כל כלל אחר שמבקש פירוט: מה שארוך נכנס לתוך פתרון מקופל, ומה שלא עוזר לפתור שאלה לא נכנס בכלל.\n"
        + "העיקרון: נושא אחד = עמוד אחד קצר. האפליקציה מציגה כל נושא כעמוד נפרד עם רשימת נושאים בצד. התבנית המחייבת היא templates/exam_topic.html מהשיטה: קרא אותה לפני הכתיבה והעתק את המבנה ואת שמות המחלקות בדיוק. עטוף את הדף ב-templates/page_shell.html. אל תכתוב nav.toc.\n"
        + "כל נושא הוא <section class=\"topic\" id=\"t-...\" data-part=\"החלק בקורס\" data-tab=\"שם קצר לתפריט\">, ישירות בתוך .wrap. עמודי העזר (start, method, t-write, t-sheet, practice) מקבלים גם data-kind=\"tool\". הסדר בדף:\n"
        + "1. start 'מאיפה מתחילים': מבנה המבחן בשלוש תיבות (זמן, כמה שאלות פותרים, מה מותר להביא); ואז 'מה כנראה יהיה במבחן' (div.likely): 5 עד 8 סוגי התרגילים הסבירים ביותר, מהסביר ביותר ומטה, כל אחד בשורה: <a href=\"#t-...\"><b>מה מבקשים בתרגיל</b><span>מה צריך לדעת לעשות, בכמה מילים</span><i>כמעט בטוח / סביר מאוד / סביר</i></a>; אחריו שאר הנושאים מהנפוץ לנדיר (div.topicmap) עם קישור לכל אחד; ושורה אחת: זו הערכה, ולכן לומדים גם את השאר.\n"
        + "2. method 'איזו שיטה לבחור': מה רואים בשאלה, ולידו השיטה כקישור לנושא (div.pick). בלי הסברים.\n"
        + "3. הנושאים עצמם, לפי סדר הלימוד בקורס, כל נושא שנלמד או נבחן. נושא רחב מתחלק לשניים. בכל נושא בדיוק הסדר הזה: כותרת; בכמה מבחנים הופיע (p.freq); הרעיון במשפט או שניים (p.topic-idea); ציור אחד שמראה את הרעיון; איך מזהים (div.spot); 1-3 נוסחאות, כל אחת בכרטיס .fx עם שורה אחת של משמעות; איך פותרים ב-3 עד 6 צעדים קצרים (ol.steps); המלכודת שמורידה נקודות (callout warn); ו-2 עד 4 שאלות אמיתיות ממבחנים בכרטיסי details.q מקופלים, החדשה ביותר קודם, הראשונה מסומנת 'דוגמה פתורה'. מקרים נפרדים של אותו נושא מוצגים זה ליד זה (div.cases) ולא בפסקאות.\n"
        + "דגש מההרצאות: מתחת ל-p.freq, בנושא שהמרצה נתן לו דגש בהקלטות או במצגות של הסמסטר הזה, שורה <p class=\"freq stress\">. כתוב בה עובדה קצרה שמראה למה זה סביר: 'דגש חזק בהרצאות השנה: שלוש דוגמאות, וחזרה עליו בשתי הרצאות'. חזק = נאמר שזה חשוב או למבחן, או שחזרו עליו בכמה הרצאות; בינוני = הוקדש לו הרבה זמן או כמה דוגמאות. בלי ראיה בהקלטות או במצגות אין שורה כזו, וכשאין הקלטות מהסמסטר לא כותבים על דגש בכלל. אותו דגש מסומן גם בעמוד start: בשורות div.likely מוסיפים <em class=\"stress\">דגש בהרצאות</em>, ונושא עם דגש חזק עולה בסדר גם אם הופיע במעט מבחנים.\n"
        + "4. t-write 'מה חייבים לכתוב בתשובה': עד 8 שורות שנלמדו מהפתרונות הרשמיים של הקורס, לא עצות כלליות.\n"
        + "5. t-sheet 'דף הנוסחאות': מה חסר בדף שמקבלים במבחן וצריך לזכור, ואיפה נמצא כל דבר אחר. אם אין דף נוסחאות במבחן: כל הנוסחאות, אחת בשורה.\n"
        + "דף הנוסחאות חובה: בכל כרטיס .fx כותבים על <div class=\"eq\"> את data-sheet=\"yes\" אם הנוסחה בדף הנוסחאות של המבחן, או data-sheet=\"no\" אם לא, אחרי שבדקת בדף עצמו. האפליקציה כותבת את זה ליד הנוסחה. רק אם הסטודנט לא צירף דף לא מסמנים.\n"
        + "6. practice 'מבחן תרגול': מבחן חדש אחד במבנה האמיתי, מסומן כמומצא, data-source=\"תרגול שנוצר\", עם פתרונות באותו מבנה.\n"
        + "גבול קשיח: החלק הגלוי של נושא (כל מה שמחוץ ל-details) הוא עד 260 מילים. פסקה היא עד שני משפטים. בלי טבלאות רחבות, בלי כמה נוסחאות באותו תא, ובלי אותו הסבר פעמיים.\n"
        + "פתרונות: שורות .exsteps, בכל שורה שלב אחד של חישוב (exmath) ומשפט קצר אחד מה עשינו ולמה (exwhy). לא מדלגים על צעד ולא כותבים פסקאות. את התשובה הסופית כותבים ב-p.ans. בדוק כל תוצאה בהצבה, גם כשיש פתרון רשמי; אם הפתרון הרשמי שגוי, כתוב זאת במשפט אחד.\n"
        + "בתוך פתרון: נוסחה כללית נכתבת במסגרת <div class=\"formula\" data-sheet=\"yes|no\">$$...$$</div> לפני ההצבה הראשונה בה, ומציבים בה ישר בלי לפתח אותה. מה שנמצא בסעיף קודם נכנס כנתון ('מסעיף א: $a=5.77$') ולא מחושב שוב; אם התשובה של סעיף ב כמעט מוכנה מסעיף א, הפתרון הוא שורה או שתיים.\n"
        + "עברית ומתמטיקה בלי בלבול: כל המילים בעברית, בלי מילים או ראשי תיבות באנגלית (חוץ ממונח שהקורס עצמו כותב רק באנגלית, כמו שם של פקודה או רכיב). כל סימן מתמטי, גם אות אחת, בתוך $...$. בתוך משפט רק ביטוי קצר; כל דבר ארוך בשורה נפרדת עם $$...$$. פסקה, סעיף או תא בטבלה לא מתחילים בנוסחה או באות לועזית. אין עברית בתוך נוסחה. טווחים במילים ('מ-2019 עד 2025').\n"
        + "ציורים: כל נושא מקבל ציור שמראה את הרעיון, וגם שאלה שהנתון שלה הוא משהו שרואים (גרף, גוף, מעגל, פונקציה שמוגדרת בחלקים). גרף של פונקציה לא מציירים ביד: כותבים קובץ JSON ומריצים את scripts/plot.py מהשיטה, שמחשב את הנקודות ומחזיר SVG. בתוך הציור רק אותיות וספרות; ההסבר בעברית בכיתוב שמתחתיו.\n"
        + "איך מחליטים מה סביר: לפני הכתיבה דרג את הנושאים ואת סוגי התרגילים לפי ארבעה דברים יחד: (א) כמה פעמים ובאיזו צורה הופיעו במבחני השנים הקודמות, ומבחנים של המרצה הנוכחי ומהשנים האחרונות שוקלים יותר; (ב) מה המרצה אמר השנה בהקלטות, במפורש או ברמז (סביר שיהיה, חשוב, כדאי לתרגל, לא יהיה, כמה זמן הקדיש לנושא, דוגמה שחזר עליה); (ג) מה חוזר בשיעורי הבית ובתרגול; (ד) מה נלמד בפועל השנה. נושא שהמרצה אמר שלא ייכלל יורד מהדף. בלי הקלטות מחליטים לפי המבחנים והתרגילים בלבד.\n"
        + "בדף כותבים את המסקנה ולא את הסיבה: חוץ משורת הדגש שלמעלה לא כותבים 'המרצה רמז', לא 'המרצה אמר', לא ציטוט, לא שם הקלטה, לא חותמת זמן ולא 'לפי התמלול'. מסדרים ומדגישים לפי המסקנה, והסטודנט מקבל פשוט מה ללמוד ובאיזה סדר. את הציטוטים, המקורות, הספירה והמגבלות כותבים רק בקובץ 'פרופיל המרצה'.\n"
        + "ראיות: ספור רק מה שקראת בפועל. אל תמציא ציטוט, מספר הופעות או נוסח שאלה. אין בדף משפטי פתיחה וסיום, איחולים, עצות לימוד כלליות, או הסברים על איך הדף נבנה.\n"
        + "לפני שמירה עבור על כל נושא ושאל על כל משפט: האם הסטודנט יפתור פחות טוב בלעדיו? אם לא, מחק אותו.\n";

    // What a finished exam page still gets wrong for the reader: not divided by topics, a topic that is too long, no figure, English in the text.
    // hasSheet: the exam's formula sheet is attached, so every formula must say whether it is on it.
    internal static List<string> ExamPageIssues(string html, bool hasSheet = false)
    {
        var issues = new List<string>();
        html = Regex.Replace(html, @"<!--[\s\S]*?-->|<(script|style)\b[^>]*>[\s\S]*?</\1\s*>", "", RegexOptions.IgnoreCase);
        var starts = Regex.Matches(html, @"<section\b[^>]*>", RegexOptions.IgnoreCase).Cast<Match>().Where(m => QuestionHasClass(m.Value, "topic")).ToList();
        if (PracticeExamIsEmpty(html)) issues.Add("יש כותרת של מבחן תרגול, אבל אין מתחתיה שאלות. כתוב עכשיו את כל השאלות של מבחן התרגול, כל אחת כ-<details class=\"q\"> עם נוסח מלא, רמז ופתרון מלא. אם אי אפשר, מחק את הכותרת ואת ההסבר שלה");
        if (starts.Count < 4) { issues.Add("הדף לא מחולק לנושאים: כל נושא צריך להיות <section class=\"topic\"> משלו, לפי templates/exam_topic.html"); return issues; }
        for (int i = 0; i < starts.Count; i++)
        {
            string tag = starts[i].Value, id = QuestionAttribute(tag, "id");
            string body = html.Substring(starts[i].Index, (i + 1 < starts.Count ? starts[i + 1].Index : html.Length) - starts[i].Index);
            bool tool = QuestionAttribute(tag, "data-kind") == "tool" || Regex.IsMatch(id, "^(start|method|practice|t-write|t-sheet)$");
            string text = PlainWords(body), visible = PlainWords(OutsideDetails(body));
            int words = Regex.Matches(visible, @"[\u0590-\u05FF][\u0590-\u05FF""'׳״]*").Count;
            // The student wants the conclusion ("learn this first"), not who said what in which lecture.
            if (Regex.IsMatch(text, @"(המרצה|המתרגל(?:ת)?|המורה)\s+(?:\S+\s+){0,2}?(אמרה?|רמזה?|ציינה?|הזכירה?|הדגישה?)|לפי ה(תמלול|הקלטה)|נאמר ב(הקלטה|שנה קודמת)")) issues.Add("בנושא " + id + " כתוב מה המרצה אמר או רמז. מחק את האזכור והשאר רק את המסקנה: מה ללמוד ובאיזה סדר");
            if (!tool && words > ExamTopicMaxWords * 5 / 4) issues.Add("הנושא " + id + " עמוס: " + words + " מילים גלויות במקום " + ExamTopicMaxWords + " לכל היותר. קצר, או העבר פירוט לתוך פתרון מקופל");
            if (!tool && !Regex.IsMatch(OutsideDetails(body), @"<(svg|img)\b", RegexOptions.IgnoreCase)) issues.Add("בנושא " + id + " אין ציור שמראה את הרעיון");
            int unmarked = !hasSheet ? 0 : Regex.Matches(body, @"<div\b[^>]*>", RegexOptions.IgnoreCase).Cast<Match>()
                .Count(m => QuestionHasClass(m.Value, "formula") && QuestionAttribute(m.Value, "data-sheet").Length == 0)
                + Regex.Matches(body, @"<div class=""fx"">\s*(<div\b[^>]*>)", RegexOptions.IgnoreCase).Cast<Match>().Count(m => QuestionAttribute(m.Groups[1].Value, "data-sheet").Length == 0);
            if (unmarked > 0) issues.Add("בנושא " + id + " יש " + unmarked + " נוסחאות בלי סימון אם הן בדף הנוסחאות. פתח את הדף, בדוק כל אחת והוסף data-sheet=\"yes\" או data-sheet=\"no\"");
            var english = Regex.Matches(text, @"\b[A-Za-z]{4,}\b").Cast<Match>().Select(m => m.Value).Distinct().ToList();
            if (english.Count > 3) issues.Add("בנושא " + id + " מעורבבות מילים באנגלית בטקסט: " + string.Join(", ", english.Take(5)) + ". כתוב אותן בעברית, או בתוך $...$ אם הן מתמטיקה");
        }
        return issues;
    }

    // The page promised a practice exam and stopped before writing its questions (an AI that ran out in the middle).
    internal static bool PracticeExamIsEmpty(string html)
    {
        html = Regex.Replace(html, @"<!--[\s\S]*?-->|<(script|style|nav)\b[^>]*>[\s\S]*?</\1\s*>", "", RegexOptions.IgnoreCase);
        var heads = Regex.Matches(html, @"<h([1-6])\b[^>]*>([\s\S]*?)</h\1\s*>", RegexOptions.IgnoreCase).Cast<Match>().ToList();
        for (int i = 0; i < heads.Count; i++)
        {
            if (!Regex.IsMatch(PlainWords(heads[i].Groups[2].Value), "מבחן\\s+(ל)?תרגול")) continue;
            int level = int.Parse(heads[i].Groups[1].Value), from = heads[i].Index + heads[i].Length;
            var next = heads.Skip(i + 1).FirstOrDefault(h => int.Parse(h.Groups[1].Value) <= level);
            string body = html.Substring(from, (next == null ? html.Length : next.Index) - from);
            if (!Regex.Matches(body, @"<details\b[^>]*>", RegexOptions.IgnoreCase).Cast<Match>().Any(m => QuestionHasClass(m.Value, "q"))) return true;
        }
        return false;
    }

    static string OutsideDetails(string html)
    {
        string before;
        do { before = html; html = Regex.Replace(html, @"<details\b[^>]*>(?:(?!<details\b)[\s\S])*?</details\s*>", " ", RegexOptions.IgnoreCase); } while (html != before);
        return html;
    }
    static string PlainWords(string html)
    {
        html = Regex.Replace(html, @"<svg\b[\s\S]*?</svg\s*>", " ", RegexOptions.IgnoreCase);
        html = Regex.Replace(html, @"\$\$[\s\S]*?\$\$|\$[^$]*\$", " ");
        return System.Net.WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " "));
    }
}
