using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// The "finished reading" ticks on lectures. They used to live in each browser's localStorage, so the PC, a second PC
// and the tablet each had their own. Now they live in one small file next to the courses ("<HIT>\.sumit\progress.json"),
// which is inside the student's OneDrive: every PC that runs SumIT on the same OneDrive sees the same ticks, and the
// phone and tablet see the PC's ticks through remote access.
// Each tick keeps when it was last changed, so when OneDrive leaves a conflict copy (two PCs changed it while offline)
// the copies are merged tick by tick and the newer change wins, also for a tick that was removed.
partial class HitStudent
{
    Dictionary<string, object[]> progress;   // key "course|num" -> { on (bool), changed (ms since 1970) }
    DateTime progressStamp = DateTime.MinValue;

    string ProgressFolder { get { return Path.Combine(AppRoot, ".sumit"); } }
    string ProgressFile { get { return Path.Combine(ProgressFolder, "progress.json"); } }

    static long NowMs() { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds; }

    // Reads the file again only when it changed on disk (by this PC, another PC through OneDrive, or a conflict copy).
    bool LoadProgress()
    {
        try
        {
            if (!Directory.Exists(ProgressFolder)) { if (progress == null) progress = new Dictionary<string, object[]>(); return false; }
            var files = Directory.GetFiles(ProgressFolder, "progress*.json");
            DateTime stamp = files.Length == 0 ? DateTime.MinValue : files.Max(f => File.GetLastWriteTimeUtc(f));
            if (progress != null && stamp == progressStamp && files.Length <= 1) return false;
            var merged = new Dictionary<string, object[]>(StringComparer.Ordinal);
            if (progress != null) foreach (var kv in progress) merged[kv.Key] = kv.Value;
            bool conflicts = false;
            foreach (var f in files)
            {
                bool main = string.Equals(f, ProgressFile, StringComparison.OrdinalIgnoreCase);
                if (!main) conflicts = true;
                Dictionary<string, object> doc;
                try { doc = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(f)); } catch { continue; }
                var marks = doc != null && doc.ContainsKey("read") ? doc["read"] as Dictionary<string, object> : null;
                if (marks == null) continue;
                foreach (var kv in marks)
                {
                    var o = kv.Value as Dictionary<string, object>;
                    if (o == null) continue;
                    bool on = Bool(o, "on");
                    long t = 0; try { t = Convert.ToInt64(o.ContainsKey("t") ? o["t"] : 0); } catch { }
                    object[] cur;
                    if (!merged.TryGetValue(kv.Key, out cur) || (long)cur[1] < t || (main && (long)cur[1] == t)) merged[kv.Key] = new object[] { on, t };
                }
            }
            progress = merged;
            progressStamp = stamp;
            if (conflicts && SaveProgress())
            {
                // The conflict copies are SumIT's own files and their ticks are now in progress.json (kept if saving failed).
                foreach (var f in files) if (!string.Equals(f, ProgressFile, StringComparison.OrdinalIgnoreCase)) try { File.Delete(f); } catch { }
            }
            return true;
        }
        catch { if (progress == null) progress = new Dictionary<string, object[]>(); return false; }
    }

    bool SaveProgress()
    {
        try
        {
            Directory.CreateDirectory(ProgressFolder);
            var read = new Dictionary<string, object>();
            foreach (var kv in progress.OrderBy(k => k.Key, StringComparer.Ordinal))
                read[kv.Key] = new Dictionary<string, object> { { "on", kv.Value[0] }, { "t", kv.Value[1] } };
            string temp = ProgressFile + ".tmp";
            File.WriteAllText(temp, json.Serialize(new Dictionary<string, object> { { "version", 1 }, { "read", read } }));
            if (File.Exists(ProgressFile)) File.Replace(temp, ProgressFile, null); else File.Move(temp, ProgressFile);
            progressStamp = File.GetLastWriteTimeUtc(ProgressFile);
            return true;
        }
        catch (Exception ex) { Toast("לא הצלחתי לשמור את הסימון: " + ex.Message, true); return false; }
    }

    void SendProgress()
    {
        if (progress == null) LoadProgress();
        Send(new { type = "readMarks", marks = progress.Where(kv => (bool)kv.Value[0]).Select(kv => kv.Key).ToArray() });
    }

    static string ProgressKey(string course, object num) { return course + "|" + Convert.ToString(num); }

    void SetRead(Dictionary<string, object> m)
    {
        LoadProgress();
        string course = Str(m, "course");
        if (course.Length == 0 || !m.ContainsKey("num")) return;
        progress[ProgressKey(course, m["num"])] = new object[] { Bool(m, "on"), NowMs() };
        SaveProgress();
        SendProgress();
    }

    // The ticks this browser kept in localStorage before they moved here. A tick already in the file (on or off) wins.
    void ImportRead(Dictionary<string, object> m)
    {
        LoadProgress();
        var keys = m.ContainsKey("keys") ? m["keys"] as System.Collections.ArrayList : null;
        if (keys == null) return;
        bool changed = false;
        foreach (var k in keys)
        {
            string key = Convert.ToString(k);
            if (string.IsNullOrEmpty(key) || key.IndexOf('|') < 0 || key.Length > 300 || progress.ContainsKey(key)) continue;
            progress[key] = new object[] { true, NowMs() };
            changed = true;
        }
        if (changed) { SaveProgress(); SendProgress(); }
    }

    // Called from the status timer: picks up ticks another PC made through OneDrive.
    void CheckProgressFile() { if (LoadProgress()) SendProgress(); }
}
