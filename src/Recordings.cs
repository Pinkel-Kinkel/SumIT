using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

class Job
{
    public int Id;
    public string Url;
    public string Name;
    public string Dir;                // null = the recordings folder from settings
    public bool Transcript;
    public string State = "queued";   // queued | running | done | failed
    public string Status = "ממתין...";
    public int Progress = -1;         // -1 = indeterminate
    public string VideoPath;
    public string TranscriptPath;
    public bool TranscriptOnly;       // a recording from a previous year: only its text is needed, for the exam page
    public string Course;             // set for a lesson's recording, so the lesson card can show it
    public int Lecture;
    public Action<Job> Finished;
}

partial class HitStudent
{
    const string TranscriptSuffix = "תמלול"; // תמלול

    readonly List<Job> jobs = new List<Job>();
    readonly Queue<Job> pending = new Queue<Job>();
    int nextJobId = 1;
    bool working;
    TaskCompletionSource<string> playInfoTcs;
    bool zoomCancelled;
    bool zoomNeedsTranscript;   // the job wants only the subtitles, so an answer without them is not enough yet
    string infoWithoutTranscript;

    void AddJob(Job j)
    {
        j.Id = nextJobId++;
        jobs.Add(j);
        SendJob(j);
        pending.Enqueue(j);
        Pump();
    }

    void RetryJob(Job job)
    {
        if (job == null || job.State != "failed") return;
        Update(job, "queued", "ממתין...", -1);
        pending.Enqueue(job);
        Pump();
    }

    Job FindJob(Dictionary<string, object> m)
    {
        int id = Int(m, "id");
        return jobs.Find(j => j.Id == id);
    }

    void SendJob(Job j)
    {
        Send(new
        {
            type = "job", id = j.Id, name = j.Name, url = j.Url, state = j.State, status = j.Status, progress = j.Progress,
            hasVideo = j.VideoPath != null, hasTranscript = j.TranscriptPath != null, course = j.Course, num = j.Lecture, past = j.TranscriptOnly
        });
    }

    void Update(Job j, string state, string status, int progress)
    {
        j.State = state;
        j.Status = status;
        j.Progress = progress;
        SendJob(j);
    }

    void Log(Job j, string line) { Send(new { type = "log", id = j.Id, line = line }); }

    // A lecture recording the student pasted, numbered by lecture (not by Moodle section, which in many courses
    // is "exercises" / "exams" rather than a week). Saved as "הקלטות\הרצאה N.mp4" + "הרצאה N תמלול.txt".
    // A recording the student already has on the PC (or a transcript of it): copied into the lecture's recording folder.
    // A transcript file (.txt / .vtt / .srt) is saved next to the video under its name, as Zoom's own transcripts are.
    void AddRecordingFromPc(string course, int num, string customName)
    {
        if (num < 1 || num > 200) return;
        string[] picked;
        using (var dlg = new OpenFileDialog { Multiselect = true, Title = "בחר הקלטה (וגם תמלול, אם יש)", Filter = "הקלטה או תמלול|*.mp4;*.m4a;*.webm;*.mkv;*.txt;*.vtt;*.srt", InitialDirectory = Directory.Exists(LectureDir(course, num)) ? LectureDir(course, num) : Directory.Exists(CourseDir(course)) ? CourseDir(course) : "" })
        {
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            picked = dlg.FileNames;
        }
        string dir = Path.Combine(LectureDir(course, num), RecordingFolder);
        Directory.CreateDirectory(dir);
        string[] videoExt = { ".mp4", ".m4a", ".webm", ".mkv" };
        var videos = picked.Where(f => videoExt.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList();
        string baseName = SafeName(string.IsNullOrWhiteSpace(customName) ? "הרצאה מספר " + num : customName);
        string last = null;
        int copied = 0;
        foreach (string f in videos)
        {
            string name = videos.Count == 1 ? baseName : SafeName(Path.GetFileNameWithoutExtension(f));
            string ext = Path.GetExtension(f).ToLowerInvariant();
            string unique = name;
            for (int i = 2; File.Exists(Path.Combine(dir, unique + ext)); i++) unique = name + " (" + i + ")";
            File.Copy(f, Path.Combine(dir, unique + ext), false);
            last = unique; copied++;
        }
        foreach (string f in picked.Where(f => !videoExt.Contains(Path.GetExtension(f).ToLowerInvariant())))
        {
            string name = last != null && videos.Count == 1 ? last : SafeName(Path.GetFileNameWithoutExtension(f));
            File.Copy(f, TranscriptFile(dir, name), true);
            copied++;
        }
        SendSectionLocal(course, num);
        SendCourseLocal(course);
        Toast(copied == 1 ? "הקובץ נוסף להרצאה " + num : copied + " קבצים נוספו להרצאה " + num, false);
    }

    void QueueLectureRecording(string course, int lecture, string url, string name = "")
    {
        if (!QueueRecording(course, lecture, url, true, name)) Toast("ההקלטה לא נוספה: היא כבר בהורדה, או שהקורס או מספר ההרצאה לא נמצאו", true);
    }

    // manual = the user pasted this link into the lesson, so download it even if it was downloaded before.
    bool QueueRecording(string course, int num, string url, bool manual, string customName = "")
    {
        if (!manual || string.IsNullOrWhiteSpace(course) || num < 1 || num > 200 || !Directory.Exists(CourseDir(course))) return false;
        Directory.CreateDirectory(LectureDir(course, num));
        // Not Path.GetExtension: it throws on a Hebrew name with a quote mark in it (מד"ר).
        customName = (customName ?? "").Trim();
        if (customName.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)) customName = customName.Substring(0, customName.Length - 4);
        var meta = LoadMeta(course);
        var done = meta.ContainsKey("recordings") ? ((ArrayList)meta["recordings"]).Cast<object>().Select(o => o.ToString()).ToList() : new List<string>();
        string id = url.Split('?')[0];
        if ((!manual && done.Contains(id)) || jobs.Any(j => j.Url.Split('?')[0] == id && (j.State == "queued" || j.State == "running"))) return false;

        string dir = Path.Combine(LectureDir(course, num), RecordingFolder);
        int already = jobs.Count(j => j.Dir == dir);
        string name = SafeName(string.IsNullOrWhiteSpace(customName) ? "הרצאה מספר " + num + (already > 0 ? " חלק " + (already + 1) : "") : customName);
        string baseName = name;
        for (int suffix = 2; File.Exists(Path.Combine(dir, name + ".mp4")) || jobs.Any(j => j.Dir == dir && j.Name == name); suffix++) name = baseName + " (" + suffix + ")"; // "שיעור N" / "שיעור N חלק 2"
        AddJob(new Job
        {
            Url = url, Name = name, Transcript = true, Dir = dir, Course = course, Lecture = num,
            Finished = j =>
            {
                if (j.State == "done")
                {
                    var m2 = LoadMeta(course);
                    var list = m2.ContainsKey("recordings") ? (ArrayList)m2["recordings"] : new ArrayList();
                    list.Add(id);
                    m2["recordings"] = list;
                    SaveMeta(course, m2);
                }
                SendSectionLocal(course, num);
                SendCourseLocal(course);
            }
        });
        return true;
    }

    async void OnZoomResponse(object sender, CoreWebView2WebResourceResponseReceivedEventArgs e)
    {
        var tcs = playInfoTcs;
        if (tcs == null || tcs.Task.IsCompleted) return;
        if (e.Request.Uri.IndexOf("/play/info", StringComparison.OrdinalIgnoreCase) < 0) return;
        try
        {
            var stream = await e.Response.GetContentAsync();
            if (stream == null) return;
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                string body = reader.ReadToEnd();
                // Without a valid session Zoom answers this call too, just without the video URL.
                if (!body.Contains("Mp4Url")) return;
                if (zoomNeedsTranscript && !Regex.IsMatch(body, "\"transcriptUrl\"\\s*:\\s*\"[^\"]")) infoWithoutTranscript = body;
                else tcs.TrySetResult(body);
            }
        }
        catch { }
    }

    // The recording page as the student sees it: null while it has no video player yet.
    async Task<string> ProbeZoomPage()
    {
        try
        {
            string v = await EvalAsync(zoom, "const v=document.querySelector('video');if(!v)return '';"
                + "const src=[v.currentSrc,v.src].concat([].map.call(v.querySelectorAll('source'),s=>s.src)).find(s=>/^https:/.test(s||''))||'';"
                + "const t=document.querySelector('track[src]');"
                + "const h=document.querySelector('[class*=topic],h1');"
                + "return JSON.stringify({result:{viewMp4Url:src,transcriptUrl:t&&/^https:/.test(t.src)?t.src:'',meet:{topic:((h&&h.textContent)||document.title||'').trim()}}});", 8000);
            string s = json.Deserialize<string>(v);
            return string.IsNullOrEmpty(s) ? null : s;
        }
        catch { return null; }
    }

    async void Pump()
    {
        if (working) return;
        working = true;
        while (pending.Count > 0)
        {
            var job = pending.Dequeue();
            try { await RunJob(job); }
            catch (Exception ex) { Log(job, "Error: " + ex.Message); Update(job, "failed", "משהו השתבש - ראה פרטים", 0); }
            if (job.Finished != null) { try { job.Finished(job); } catch { } }
        }
        working = false;
        RestoreUiFront();
        if (zoom.CoreWebView2 != null) zoom.CoreWebView2.Navigate("about:blank");
    }

    // The app's page comes forward again, and the summary or site the student has open stays on top of it.
    // Always this one, never ui.BringToFront() alone: Moodle signs in again in the background while a summary is being read,
    // and the page would cover the summary, leaving only the loading circle.
    void RestoreUiFront()
    {
        ui.BringToFront();
        if (sitePanel != null && sitePanel.Visible) sitePanel.BringToFront();
    }

    async Task RunJob(Job job)
    {
        if (!IsZoomUrl(job.Url))
        {
            Update(job, "failed", "זה לא קישור להקלטת Zoom", 0); // זה לא קישור להקלטת Zoom
            return;
        }
        Update(job, "running", "פותח את ההקלטה...", -1);
        Log(job, "Opening " + job.Url);

        // 1. Load the recording page in the built-in browser. If HIT/Zoom wants a sign-in, show it to the user.
        // Leave the previous recording first: while the next page loads, its player and subtitles would be read again.
        playInfoTcs = null;
        zoom.CoreWebView2.Navigate("about:blank");
        for (int i = 0; i < 25 && (zoom.Source == null || zoom.Source.ToString() != "about:blank"); i++) await Task.Delay(200);
        zoomNeedsTranscript = job.TranscriptOnly;
        infoWithoutTranscript = null;
        TimeSpan? playerSeen = null;
        playInfoTcs = new TaskCompletionSource<string>();
        zoomCancelled = false;
        zoom.CoreWebView2.Navigate(job.Url);
        var clock = Stopwatch.StartNew();
        var lastProbe = TimeSpan.Zero;
        bool shown = false;
        string lastSrc = "";
        TimeSpan pageSince = TimeSpan.Zero, pressedAt = TimeSpan.MinValue;
        while (!playInfoTcs.Task.IsCompleted)
        {
            await Task.Delay(400);
            if (zoomCancelled)
            {
                Update(job, "failed", "בוטל - לחץ נסה שוב אחרי ההתחברות", 0);
                return;
            }
            string src = zoom.Source == null ? "" : zoom.Source.ToString();
            bool onRecording = src.IndexOf("/rec/", StringComparison.OrdinalIgnoreCase) >= 0;
            // Zoom does not always send its play-info call (or sends it before the page is ready), so the open
            // recording page is also read directly: the video player's file and the subtitles track.
            if (onRecording && clock.Elapsed.TotalSeconds > 6 && clock.Elapsed - lastProbe > TimeSpan.FromSeconds(2))
            {
                lastProbe = clock.Elapsed;
                string found = await ProbeZoomPage();
                // The subtitles can join the page after the player. When only they are wanted, wait for them, counting from
                // the moment the player appeared (a sign-in before it can take minutes).
                if (job.TranscriptOnly)
                {
                    if (playerSeen == null && (found != null || infoWithoutTranscript != null)) playerSeen = clock.Elapsed;
                    bool waited = playerSeen != null && (clock.Elapsed - playerSeen.Value).TotalSeconds > 20;
                    if (found == null || !found.Contains("\"transcriptUrl\":\"https")) found = waited ? found ?? infoWithoutTranscript : null;
                }
                if (found != null && (job.TranscriptOnly || found.Contains("\"viewMp4Url\":\"https") || clock.Elapsed.TotalSeconds > 30))
                {
                    Log(job, "Read the recording from the open page.");
                    playInfoTcs.TrySetResult(found);
                    break;
                }
            }
            if (src != lastSrc) { lastSrc = src; pageSince = clock.Elapsed; }
            string step = "wait";
            if (!shown && !onRecording && src.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                bool hitPage = IsSignInUrl(src) && new Uri(src).Host.EndsWith(".hit.ac.il", StringComparison.OrdinalIgnoreCase);
                var p = hitPage ? await ProbeLoginPage(zoom) : new Dictionary<string, object>();
                step = SignInStep(hitPage, (clock.Elapsed - pageSince).TotalSeconds, Bool(p, "form"), Bool(p, "filled") && Bool(p, "user") && Bool(p, "button"),
                    Str(p, "error").Length > 0, AutoLoginAllowed(), pressedAt == TimeSpan.MinValue ? -1 : (clock.Elapsed - pressedAt).TotalSeconds);
                if (step == "press")
                {
                    pressedAt = clock.Elapsed;
                    Update(job, "running", "נכנס ל-HIT...", -1);
                    try { await CdpClick(zoom.CoreWebView2, Convert.ToDouble(p["x"], CultureInfo.InvariantCulture), Convert.ToDouble(p["y"], CultureInfo.InvariantCulture)); } catch { }
                }
                // A wrong password, or a code by SMS: no more automatic presses, so the student is not flooded with codes.
                if (step == "failed") autoLoginBlocked = true;
                if (step == "code") { settings["autoLoginPausedUntil"] = DateTime.UtcNow.AddHours(12).ToString("o", CultureInfo.InvariantCulture); SaveSettings(); }
                if (step != "wait") Diagnostic("zoomLogin", "", step);
            }
            if (!shown && (step == "show" || step == "failed" || step == "code" || (clock.Elapsed.TotalSeconds > 40 && (clock.Elapsed - pageSince).TotalSeconds > 12)))
            {
                shown = true;
                zoomPanel.BringToFront();
                Update(job, "running", "מחכה שתתחבר...", -1);
                Log(job, "Zoom needs a sign-in; showing the browser.");
            }
            if (clock.Elapsed.TotalMinutes > 10)
            {
                Update(job, "failed", "פג הזמן להמתנה ל-Zoom", 0);
                return;
            }
        }
        if (shown) RestoreUiFront();

        var info = json.Deserialize<Dictionary<string, object>>(playInfoTcs.Task.Result);
        var result = Dict(info, "result");
        string mp4Url = Str(result, "viewMp4Url");
        string transcriptUrl = Str(result, "transcriptUrl");
        string topic = Str(Dict(result, "meet"), "topic");

        string dir = job.Dir ?? RecordingsDir;
        string baseName = SafeName(job.Name.Length > 0 ? job.Name : (topic.Length > 0 ? topic : "Zoom recording"));
        Directory.CreateDirectory(dir);
        string name = baseName;
        for (int i = 2; File.Exists(Path.Combine(dir, name + ".mp4")) || File.Exists(TranscriptFile(dir, name)); i++)
            name = baseName + " (" + i + ")";
        job.Name = name;
        Log(job, "Recording: " + (topic.Length > 0 ? topic : "(no title)") + " -> saving as \"" + name + "\"");

        // 2. Transcript: fetch it from inside the Zoom page so it uses the same session.
        if (job.Transcript)
        {
            if (transcriptUrl.Length == 0) Log(job, "This recording has no audio transcript.");
            else
            {
                Update(job, "running", "מוריד תמלול...", -1);
                string vtt = null;
                try
                {
                    string v = await EvalAsync(zoom, "const r=await fetch(" + json.Serialize(transcriptUrl) + ",{credentials:'include'});"
                                               + "if(!r.ok) throw new Error('HTTP '+r.status);return await r.text();", 60000);
                    vtt = json.Deserialize<string>(v);
                }
                catch (Exception ex) { Log(job, "Transcript: " + ex.Message); }
                if (vtt != null && vtt.Contains("-->"))
                {
                    job.TranscriptPath = TranscriptFile(dir, name);
                    File.WriteAllText(job.TranscriptPath, VttToText(vtt, name + " " + TranscriptSuffix), new UTF8Encoding(true));
                    Log(job, "Transcript saved: " + job.TranscriptPath);
                }
                else Log(job, "Couldn't download the transcript.");
            }
        }

        if (job.TranscriptOnly)
        {
            bool saved = job.TranscriptPath != null;
            Update(job, saved ? "done" : "failed", saved ? "התמלול נשמר" : transcriptUrl.Length == 0 ? "אין להקלטה הזו תמלול ב-Zoom, אז אי אפשר להשתמש בה בדף ההכנה" : "הורדת התמלול נכשלה", saved ? 100 : 0);
            return;
        }

        // 3. Video: hand the browser's session to yt-dlp.
        string ytdlp = FindYtDlp();
        if (ytdlp == null)
        {
            Update(job, "running", "מכין את כלי ההורדה (פעם ראשונה בלבד)...", -1);
            await Exec("winget", "install --id yt-dlp.yt-dlp -e --silent --accept-source-agreements --accept-package-agreements");
            ytdlp = FindYtDlp();
        }
        if (ytdlp == null)
        {
            Log(job, "yt-dlp not found. Install it with: winget install yt-dlp.yt-dlp");
            Update(job, "failed", "כלי ההורדה לא מותקן", 0);
            return;
        }
        string cookieFile = Path.Combine(DataDir, "zoom-cookies-" + Guid.NewGuid().ToString("N") + ".txt");
        await WriteCookies(cookieFile);
        string agent = zoom.CoreWebView2.Settings.UserAgent;
        string referer = new Uri(zoom.Source.ToString()).GetLeftPart(UriPartial.Authority) + "/";
        string output = Path.Combine(dir, name.Replace("%", "%%") + ".%(ext)s");
        string common = "--cookies " + Q(cookieFile) + " --user-agent " + Q(agent) + " --referer " + Q(referer)
                      + " --encoding utf-8 --newline --no-mtime --no-playlist --no-exec -o " + Q(output);

        Update(job, "running", "מוריד וידאו...", 0);
        bool ok = false;
        try
        {
            if (mp4Url.StartsWith("https://")) ok = await RunYtDlp(job, ytdlp, common + " -- " + Q(mp4Url));
            if (!ok)
            {
                Log(job, "Trying the Zoom page link instead...");
                string page = zoom.Source == null ? "" : zoom.Source.ToString();
                ok = await RunYtDlp(job, ytdlp, common + " -- " + Q(IsZoomUrl(page) && page.IndexOf("/rec/", StringComparison.OrdinalIgnoreCase) >= 0 ? page : job.Url));
            }
        }
        finally { try { File.Delete(cookieFile); } catch { } }

        if (ok)
        {
            foreach (string f in Directory.GetFiles(dir, name + ".*"))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".mp4" || ext == ".m4a" || ext == ".webm" || ext == ".mkv") job.VideoPath = f;
            }
            Update(job, "done", job.TranscriptPath != null ? "הוידאו והתמלול נשמרו" : "הוידאו נשמר", 100);
        }
        else
        {
            Update(job, "failed", job.TranscriptPath != null ? "התמלול נשמר, הוידאו נכשל" : "ההורדה נכשלה - ראה פרטים", 0);
        }
    }

    static string TranscriptFile(string dir, string name)
    {
        // "הרצאה 1" -> "הרצאה 1 תמלול.txt"
        return Path.Combine(dir, name + " " + TranscriptSuffix + ".txt");
    }

    async Task WriteCookies(string file)
    {
        var cookies = await zoom.CoreWebView2.CookieManager.GetCookiesAsync(null);
        var sb = new StringBuilder("# Netscape HTTP Cookie File\n");
        var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        foreach (var c in cookies)
        {
            if (!c.Domain.TrimStart('.').EndsWith("zoom.us", StringComparison.OrdinalIgnoreCase)) continue;
            DateTime expires = c.IsSession ? DateTime.UtcNow.AddDays(1) : c.Expires.ToUniversalTime();
            sb.Append(c.Domain).Append('\t')
              .Append(c.Domain.StartsWith(".") ? "TRUE" : "FALSE").Append('\t')
              .Append(c.Path).Append('\t')
              .Append(c.IsSecure ? "TRUE" : "FALSE").Append('\t')
              .Append((long)(expires - epoch).TotalSeconds).Append('\t')
              .Append(c.Name).Append('\t')
              .Append(c.Value).Append('\n');
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
    }

    Process downloadProcess;   // stopped when the app closes
    void OnUi(Action work)
    {
        if (shuttingDown || IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke((MethodInvoker)delegate { work(); }); } catch { }
    }

    Task<bool> RunYtDlp(Job job, string exe, string args)
    {
        var tcs = new TaskCompletionSource<bool>();
        var psi = new ProcessStartInfo(exe, args)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
        psi.EnvironmentVariables["PYTHONUTF8"] = "1";
        var p = new Process { StartInfo = psi };
        p.OutputDataReceived += (s, e) => { if (e.Data != null) OnUi(() => HandleLine(job, e.Data)); };
        p.ErrorDataReceived += (s, e) => { if (e.Data != null) OnUi(() => Log(job, e.Data)); };
        p.Exited += delegate
        {
            p.WaitForExit();
            int code = p.ExitCode;
            p.Dispose();
            downloadProcess = null;
            OnUi(() => tcs.TrySetResult(code == 0));
        };
        try
        {
            p.Start();
            downloadProcess = p;
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            p.EnableRaisingEvents = true;
        }
        catch (Exception ex)
        {
            Log(job, "Couldn't start " + Path.GetFileName(exe) + ": " + ex.Message);
            tcs.TrySetResult(false);
        }
        return tcs.Task;
    }

    static readonly Regex ProgressLine = new Regex(@"^\[download\]\s+([\d.]+)%\s+of\s+~?\s*([\d.]+\S+)(?:.*?at\s+(\S+))?(?:.*?ETA\s+(\S+))?");

    void HandleLine(Job job, string line)
    {
        var m = ProgressLine.Match(line);
        if (m.Success)
        {
            double pct;
            if (double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out pct))
            {
                string status = "מוריד וידאו · " + m.Groups[1].Value + "% מתוך " + m.Groups[2].Value;
                if (m.Groups[4].Success && !m.Groups[4].Value.StartsWith("Unknown")) status += " · נשארו " + m.Groups[4].Value;
                Update(job, "running", status, (int)pct);
                if (pct < 100) return;
            }
        }
        Log(job, line);
    }

    static string FindYtDlp()
    {
        string packages = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet\Packages");
        if (Directory.Exists(packages))
        {
            foreach (string dir in Directory.GetDirectories(packages, "yt-dlp.yt-dlp_*"))
            {
                string exe = Path.Combine(dir, "yt-dlp.exe");
                if (File.Exists(exe)) return exe;
            }
        }
        return FindOnPath("yt-dlp.exe");
    }
}
