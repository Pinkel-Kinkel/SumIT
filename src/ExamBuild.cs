using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

// What happened to the last build of the exam page. The page file alone cannot tell: an old page, or one that was cut
// in the middle, looks the same as a finished one. Kept in the course folder, so the student's other computers know too.
partial class HitStudent
{
    string ExamBuildFile(string course) { return Path.Combine(CourseDir(course), SumitDir, "exam-build.json"); }
    string ExamPageFile(string course) { return Path.Combine(CourseDir(course), Exams, ExamPrepPage); }

    static string PageHash(string page)
    {
        try { using (var sha = SHA256.Create()) return File.Exists(page) ? Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(page))) : ""; }
        catch { return "?"; }
    }

    Dictionary<string, object> LoadExamBuild(string course)
    {
        try { return File.Exists(ExamBuildFile(course)) ? json.DeserializeObject(File.ReadAllText(ExamBuildFile(course), Encoding.UTF8)) as Dictionary<string, object> : null; }
        catch { return null; }
    }

    // state: building, done or failed. "before" is the page as it was when the build started.
    void SaveExamBuild(string course, string state, string before, int recordings, string reason)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ExamBuildFile(course)));
            File.WriteAllText(ExamBuildFile(course), json.Serialize(new Dictionary<string, object> {
                { "state", state }, { "at", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) }, { "pc", Environment.MachineName },
                { "before", before }, { "recordings", recordings }, { "reason", Trunc(reason ?? "", 300) } }), new UTF8Encoding(false));
        }
        catch (Exception ex) { Diagnostic("exam-build", "", FailureKind(ex.Message)); }
    }

    // For the exam tab. Null when there is neither a page nor a build.
    object ExamBuildInfo(string course)
    {
        string page = ExamPageFile(course);
        bool exists = File.Exists(page);
        var saved = LoadExamBuild(course);
        if (saved == null && !exists) return null;
        var transcripts = PastTranscripts(course);
        if (saved == null)
        {
            // Built before SumIT kept this record: only the dates can tell something.
            DateTime written = File.GetLastWriteTimeUtc(page);
            bool older = transcripts.Count > 0 && transcripts.All(f => File.GetLastWriteTimeUtc(f) > written);
            return new { state = "unknown", at = written.ToLocalTime().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), recordings = 0, total = transcripts.Count, reason = "", changed = false, older = older };
        }
        string state = Str(saved, "state");
        DateTime at;
        if (!DateTime.TryParse(Str(saved, "at"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out at)) at = DateTime.UtcNow;
        if (state == "building")
        {
            if (Str(saved, "pc") != Environment.MachineName) state = DateTime.UtcNow - at.ToUniversalTime() < TimeSpan.FromHours(6) ? "elsewhere" : "stopped";
            else if (!courseOperations.Contains("exam|" + course)) state = "stopped";   // SumIT or the computer was closed in the middle
        }
        if (state == "done" && !exists) return null;
        int recordings = 0; object count;
        if (saved.TryGetValue("recordings", out count)) int.TryParse(Convert.ToString(count, CultureInfo.InvariantCulture), out recordings);
        return new { state = state, at = at.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture), recordings = recordings, total = transcripts.Count,
            reason = Str(saved, "reason"), changed = exists && (state == "failed" || state == "stopped") && PageHash(page) != Str(saved, "before"), older = false };
    }
}
