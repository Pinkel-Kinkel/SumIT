using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Local HTTP/1.1 + SSE server bound strictly to 127.0.0.1:47820 and exposed over HTTPS via
// `tailscale serve --https=8443` so the student can use SumIT from a phone or tablet.
partial class HitStudent
{
    const int RemotePort = 47820;
    const int RemoteHttpsPort = 8443;
    const int RemoteMaxHeaderBytes = 16 * 1024;
    // Chat questions carry up to six pictures (each up to ~2.8 MB as base64).
    const int RemoteMaxBodyBytes = 24 * 1024 * 1024;
    const int RemoteMaxSseClients = 64;
    const int RemoteMaxSseQueue = 500;
    const int RemoteSsePingMs = 20000;
    const int RemotePairCodeMinutes = 10;
    const int RemoteMaxPairFails = 5;
    const int RemotePairLockMinutes = 10;
    const string RemoteCookieName = "sumit_remote";
    const string TailscaleDefaultExe = @"C:\Program Files\Tailscale\tailscale.exe";
    const string RemotePcOnlyToast = "זמין רק במחשב";

    // Messages that open a Windows dialog, Explorer, WinForms overlay, or read/control the PC desktop.
    static readonly HashSet<string> RemoteRefusedTypes = new HashSet<string>(StringComparer.Ordinal)
    {
        // Contract explicit PC-only list
        "chooseFolder",
        "openFolder",
        "showFile",
        "openFile",
        "showSite",
        "installUpdate",
        "restartForUpdate",
        "openNotability",
        "linkNotability",
        "pickSyncFolder",
        "pickShareFolder",
        "openShareFolder",
        "importCourseZip",
        "exportCourseZip",
        "addRecordingFile",
        "importTimetable",
        // Desktop-only remote settings messages
        "remoteSet",
        "remoteNewCode",
        "remoteForget",
        "remoteState",
        // Additional messages in HandleUiMessage that open Windows dialogs, Explorer, clipboard, or PC-only UI
        "addFiles",
        "formulaSheet",
        "exportDiagnostics",
        "importSharedSummary",
        "shareSummary",
        "pickProfileImage",
        "openSyncLink",
        "pasteTimetable",
        "paste",
        "sendDeveloperLogs",
        "selectSummary",
        "siteAction",
        "cloudSummaryImport"
    };

    // Automatic UI layout/overlay callbacks from app.js that must not touch the PC's sitePanel
    // and must not spam toasts when triggered on a remote client.
    static readonly HashSet<string> RemoteIgnoredTypes = new HashSet<string>(StringComparer.Ordinal)
    {
        "placeSite",
        "hideSite",
        "revealSite",
        "siteNavigate",
        "cancelCloudImport",
        "setDownloadTarget"
    };

    static readonly Dictionary<string, string> RemoteMimeTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { ".html", "text/html; charset=utf-8" },
        { ".htm", "text/html; charset=utf-8" },
        { ".css", "text/css; charset=utf-8" },
        { ".js", "application/javascript; charset=utf-8" },
        { ".mjs", "application/javascript; charset=utf-8" },
        { ".json", "application/json; charset=utf-8" },
        { ".webmanifest", "application/manifest+json; charset=utf-8" },
        { ".svg", "image/svg+xml" },
        { ".png", "image/png" },
        { ".jpg", "image/jpeg" },
        { ".jpeg", "image/jpeg" },
        { ".gif", "image/gif" },
        { ".webp", "image/webp" },
        { ".bmp", "image/bmp" },
        { ".ico", "image/x-icon" },
        { ".pdf", "application/pdf" },
        { ".woff2", "font/woff2" },
        { ".woff", "font/woff" },
        { ".ttf", "font/ttf" },
        { ".otf", "font/otf" },
        { ".txt", "text/plain; charset=utf-8" },
        { ".md", "text/plain; charset=utf-8" },
        { ".csv", "text/csv; charset=utf-8" },
        { ".vtt", "text/vtt; charset=utf-8" },
        { ".srt", "text/plain; charset=utf-8" },
        { ".xml", "application/xml; charset=utf-8" },
        { ".mp4", "video/mp4" },
        { ".m4a", "audio/mp4" },
        { ".mp3", "audio/mpeg" },
        { ".webm", "video/webm" },
        { ".wav", "audio/wav" },
        { ".zip", "application/zip" }
    };

    readonly object remoteLock = new object();
    readonly object remoteClientsLock = new object();
    readonly Dictionary<string, RemoteSseClient> remoteClients = new Dictionary<string, RemoteSseClient>(StringComparer.Ordinal);
    readonly List<Dictionary<string, object>> remoteTokenList = new List<Dictionary<string, object>>();

    TcpListener remoteListener;
    volatile bool remoteRunning;
    bool remoteBusy;
    bool? remotePendingToggle;
    bool remoteServeEnabled;
    bool remoteProbedOnce;
    string remoteUrl = "";
    volatile string remoteOwnerLogin = "";
    string remoteTailscaleState = "missing";
    string remoteError = "";
    string remotePairCode = "";
    DateTime remotePairExpires = DateTime.MinValue;
    int remotePairFails;
    DateTime remotePairLockedUntil = DateTime.MinValue;
    System.Windows.Forms.Timer remoteCodeTimer;

    // Set on the UI thread only while handling a message dispatched from a remote client.
    string currentRemoteClient;
    // Cached status messages so a remote client connecting mid-poll still receives them immediately.
    object lastAiStatusMsg;
    object lastMoodleMsg;

    static JavaScriptSerializer NewRemoteJson()
    {
        return new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    }

    // ---------- Settings / token store ----------

    void LoadRemoteTokensFromSettings()
    {
        lock (remoteLock)
        {
            remoteTokenList.Clear();
            object raw;
            if (!settings.TryGetValue("remoteTokens", out raw)) return;
            var list = raw as IEnumerable;
            if (list == null) return;
            foreach (object item in list)
            {
                var d = item as Dictionary<string, object>;
                if (d == null) continue;
                string hash = Str(d, "hash").Trim().ToLowerInvariant();
                if (hash.Length != 64) continue;
                remoteTokenList.Add(new Dictionary<string, object>
                {
                    { "hash", hash },
                    { "name", Trunc(Str(d, "name"), 80) },
                    { "created", Str(d, "created") }
                });
            }
        }
    }

    ArrayList SnapshotRemoteTokensForSettings()
    {
        var arr = new ArrayList();
        lock (remoteLock)
        {
            foreach (var d in remoteTokenList)
            {
                arr.Add(new Dictionary<string, object>
                {
                    { "hash", Str(d, "hash") },
                    { "name", Str(d, "name") },
                    { "created", Str(d, "created") }
                });
            }
        }
        return arr;
    }

    int RemoteDeviceCount()
    {
        lock (remoteLock) return remoteTokenList.Count;
    }

    internal static string Sha256Hex(string input)
    {
        using (var sha = SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input ?? ""));
            var sb = new StringBuilder(64);
            for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }

    internal static bool FixedTimeEquals(string a, string b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        int diff = 0;
        for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
        return diff == 0;
    }

    static string NewRandomToken()
    {
        byte[] bytes = new byte[32];
        using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    static string NewSixDigitCode()
    {
        byte[] b = new byte[4];
        using (var rng = new RNGCryptoServiceProvider())
        {
            // Rejection sampling to avoid modulo bias: floor(2^32 / 1_000_000) * 1_000_000 = 4_294_000_000.
            while (true)
            {
                rng.GetBytes(b);
                uint v = BitConverter.ToUInt32(b, 0);
                if (v < 4294000000u) return (v % 1000000u).ToString("D6", CultureInfo.InvariantCulture);
            }
        }
    }

    static string DeviceNameFromUserAgent(string ua)
    {
        if (string.IsNullOrWhiteSpace(ua)) return "מכשיר לא ידוע";
        string u = ua.Trim();
        if (u.IndexOf("iPad", StringComparison.OrdinalIgnoreCase) >= 0) return "iPad";
        if (u.IndexOf("iPhone", StringComparison.OrdinalIgnoreCase) >= 0) return "iPhone";
        if (u.IndexOf("Android", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            int idx = u.IndexOf("SM-", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                int end = idx;
                while (end < u.Length && u[end] != ';' && u[end] != ')' && u[end] != ' ') end++;
                return "Galaxy " + Trunc(u.Substring(idx, end - idx), 24);
            }
            return u.IndexOf("Mobile", StringComparison.OrdinalIgnoreCase) >= 0 ? "Android" : "Android Tablet";
        }
        return Trunc(u, 60);
    }

    bool VerifyRemoteToken(string token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 256) return false;
        string candidateHash = Sha256Hex(token);
        bool matched = false;
        lock (remoteLock)
        {
            for (int i = 0; i < remoteTokenList.Count; i++)
            {
                string stored = Str(remoteTokenList[i], "hash");
                if (FixedTimeEquals(candidateHash, stored)) matched = true;
            }
        }
        return matched;
    }

    // ---------- Path security helpers ----------

    internal static string EnsureTrailingBackslash(string dir)
    {
        if (string.IsNullOrEmpty(dir)) return "";
        string full = Path.GetFullPath(dir);
        return full.EndsWith("\\", StringComparison.Ordinal) ? full : full + "\\";
    }

    internal static bool IsPathInsideRoot(string candidatePath, string rootDir)
    {
        if (string.IsNullOrEmpty(candidatePath) || string.IsNullOrEmpty(rootDir)) return false;
        try
        {
            string root = EnsureTrailingBackslash(rootDir);
            string full = Path.GetFullPath(candidatePath);
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    // Resolves a URL path relative to rootDir (URL-encoded, '/' separators) and checks Path.GetFullPath
    // against rootDir with a trailing backslash. Returns null on any invalid/escaping path.
    internal static string ResolveSafeFilePath(string rootDir, string encodedRelPath)
    {
        if (string.IsNullOrEmpty(rootDir) || string.IsNullOrEmpty(encodedRelPath)) return null;
        if (encodedRelPath.StartsWith("/", StringComparison.Ordinal) || encodedRelPath.StartsWith("\\", StringComparison.Ordinal)) return null;
        string[] rawSegments = encodedRelPath.Split('/');
        var parts = new string[rawSegments.Length];
        for (int i = 0; i < rawSegments.Length; i++)
        {
            string rawSeg = rawSegments[i];
            if (rawSeg.Length == 0) return null;
            string seg;
            try { seg = Uri.UnescapeDataString(rawSeg); }
            catch { return null; }
            if (seg.Length == 0 || seg == "." || seg == "..") return null;
            if (seg.IndexOf('/') >= 0 || seg.IndexOf('\\') >= 0 || seg.IndexOf(':') >= 0 || seg.IndexOf('\0') >= 0) return null;
            parts[i] = seg;
        }
        try
        {
            string root = EnsureTrailingBackslash(rootDir);
            string combined = Path.Combine(root, string.Join("\\", parts));
            string full = Path.GetFullPath(combined);
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return null;
            return full;
        }
        catch { return null; }
    }

    internal static string RemoteRelativeFileUrl(string studyRoot, string fullFilePath)
    {
        if (string.IsNullOrEmpty(studyRoot) || string.IsNullOrEmpty(fullFilePath)) return null;
        try
        {
            string root = EnsureTrailingBackslash(studyRoot);
            string full = Path.GetFullPath(fullFilePath);
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return null;
            string rel = full.Substring(root.Length);
            if (rel.Length == 0) return null;
            string[] segs = rel.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (segs.Length == 0) return null;
            for (int i = 0; i < segs.Length; i++) segs[i] = Uri.EscapeDataString(segs[i]);
            return "/files/" + string.Join("/", segs);
        }
        catch { return null; }
    }

    string RemoteFileUrl(string fullFilePath)
    {
        return RemoteRelativeFileUrl(StudyRoot, fullFilePath);
    }

    // ---------- Remote UI message routing & refusals ----------

    internal static bool IsRemoteRefusedMessage(string type, Dictionary<string, object> m)
    {
        if (RemoteRefusedTypes.Contains(type)) return true;
        if (type == "setCourseBackground" && Str(m, "mode") == "image") return true;
        return false;
    }

    void SendRemoteOnlyPcToast(string clientId)
    {
        SendToRemoteClient(clientId, new { type = "toast", text = RemotePcOnlyToast, error = false });
    }

    void HandleRemoteUiMessage(string clientId, Dictionary<string, object> m)
    {
        if (demo || m == null) return;
        string type = Str(m, "type");
        if (RemoteIgnoredTypes.Contains(type)) return;
        if (IsRemoteRefusedMessage(type, m))
        {
            SendRemoteOnlyPcToast(clientId);
            return;
        }
        string prev = currentRemoteClient;
        currentRemoteClient = clientId;
        try
        {
            HandleUiMessage(m);
        }
        catch (Exception ex)
        {
            SendToRemoteClient(clientId, new { type = "toast", text = ex.Message, error = true });
        }
        finally
        {
            currentRemoteClient = prev;
        }
    }

    void HandleRemoteViewFile(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            string full = Path.GetFullPath(path);
            if (IsPathInsideRoot(full, StudyRoot) && File.Exists(full)
                && Path.GetExtension(full).Equals(".html", StringComparison.OrdinalIgnoreCase)
                && !SummaryBeingWritten(full))
            {
                PrepareStudyPage(full);
            }
        }
        catch { }
        OpenLocal(path);
    }

    // ---------- Tailscale control & desktop settings messages ----------

    static string FindTailscaleExe()
    {
        if (File.Exists(TailscaleDefaultExe)) return TailscaleDefaultExe;
        return FindOnPath("tailscale.exe");
    }

    // ---------- SumIT's own Tailscale name ----------
    // Android ties an installed web app to a host name (not a port), so SumIT on the PC's own name would open in any
    // other web app the student installed from that name. When the app folder has a "tailscale-node" state (a second,
    // user-mode Tailscale device called "sumit", signed in once), SumIT runs it and serves itself at
    // https://sumit.<tailnet>/ instead of https://<pc>.<tailnet>:8443/.
    const string OwnNodePipe = @"\\.\pipe\sumit-tailscaled";
    string OwnNodeDir { get { return Path.Combine(AppDir, "tailscale-node"); } }
    Process ownNodeProc;
    bool remoteUseOwnNode;

    static string OwnNodeArgs(string args) { return "--socket=" + OwnNodePipe + " " + args; }

    bool OwnNodeConfigured()
    {
        try { return Directory.Exists(OwnNodeDir) && Directory.GetFiles(OwnNodeDir, "*", SearchOption.AllDirectories).Length > 0; }
        catch { return false; }
    }

    // True when the "sumit" device is running and signed in; sets the URL and the owner login from it.
    async Task<bool> TryOwnNodeAsync(bool allowStart)
    {
        string ts = FindTailscaleExe();
        if (ts == null || !OwnNodeConfigured()) return false;
        var st = await Exec(ts, OwnNodeArgs("status --json"), null, 8000);
        string raw = (st.Item2 ?? "").Trim();
        if (!raw.StartsWith("{", StringComparison.Ordinal))
        {
            if (!allowStart) return false;
            string tsd = Path.Combine(Path.GetDirectoryName(ts), "tailscaled.exe");
            if (!File.Exists(tsd)) return false;
            try
            {
                if (ownNodeProc == null || ownNodeProc.HasExited)
                    ownNodeProc = Process.Start(new ProcessStartInfo(tsd, "--tun=userspace-networking --port=0 --windows-mode=dev --socket=" + OwnNodePipe + " --statedir=" + Q(OwnNodeDir))
                    { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = false, RedirectStandardError = false });
            }
            catch { return false; }
            for (int i = 0; i < 20 && !raw.StartsWith("{", StringComparison.Ordinal); i++)
            {
                await Task.Delay(750);
                st = await Exec(ts, OwnNodeArgs("status --json"), null, 8000);
                raw = (st.Item2 ?? "").Trim();
            }
            // A freshly started device needs a moment to reach "Running".
            for (int i = 0; i < 20 && raw.IndexOf("\"Running\"", StringComparison.Ordinal) < 0; i++)
            {
                await Task.Delay(750);
                st = await Exec(ts, OwnNodeArgs("status --json"), null, 8000);
                raw = (st.Item2 ?? "").Trim();
            }
        }
        Dictionary<string, object> parsed = null;
        try { if (raw.StartsWith("{", StringComparison.Ordinal)) parsed = NewRemoteJson().Deserialize<Dictionary<string, object>>(raw); }
        catch { }
        if (parsed == null || !Str(parsed, "BackendState").Equals("Running", StringComparison.OrdinalIgnoreCase)) return false;
        var self = Dict(parsed, "Self");
        string dns = Str(self, "DNSName").Trim().TrimEnd('.');
        if (dns.Length == 0) return false;
        string owner = "";
        try { owner = Str(Dict(Dict(parsed, "User"), Convert.ToString(self.ContainsKey("UserID") ? self["UserID"] : "", CultureInfo.InvariantCulture)), "LoginName").Trim(); }
        catch { }
        remoteOwnerLogin = owner;
        remoteTailscaleState = "ok";
        remoteUrl = "https://" + dns + "/";
        return true;
    }

    void StopOwnNode()
    {
        var p = ownNodeProc;
        ownNodeProc = null;
        if (p == null) return;
        try { if (!p.HasExited) p.Kill(); } catch { }
        try { p.Dispose(); } catch { }
    }

    async Task ProbeTailscaleAsync()
    {
        remoteUseOwnNode = await TryOwnNodeAsync(Bool(settings, "remoteAccess"));
        if (remoteUseOwnNode) return;
        string ts = FindTailscaleExe();
        if (ts == null)
        {
            remoteTailscaleState = "missing";
            remoteUrl = "";
            return;
        }
        var res = await Exec(ts, "status --json", null, 15000);
        string raw = (res.Item2 ?? "").Trim();
        Dictionary<string, object> parsed = null;
        try
        {
            if (raw.StartsWith("{", StringComparison.Ordinal))
                parsed = NewRemoteJson().Deserialize<Dictionary<string, object>>(raw);
        }
        catch { }

        if (parsed != null)
        {
            string backend = Str(parsed, "BackendState");
            var self = Dict(parsed, "Self");
            string dns = Str(self, "DNSName").Trim().TrimEnd('.');
            // The Tailscale account this PC is signed in with: the student's own devices on it need no pairing code.
            string owner = "";
            try
            {
                var users = Dict(parsed, "User");
                var ownerUser = Dict(users, Convert.ToString(self.ContainsKey("UserID") ? self["UserID"] : "", CultureInfo.InvariantCulture));
                owner = Str(ownerUser, "LoginName").Trim();
            }
            catch { }
            remoteOwnerLogin = owner;
            if (backend.Equals("Running", StringComparison.OrdinalIgnoreCase))
            {
                if (dns.Length > 0)
                {
                    remoteTailscaleState = "ok";
                    remoteUrl = "https://" + dns + ":" + RemoteHttpsPort + "/";
                    return;
                }
                remoteTailscaleState = "error";
                remoteUrl = "";
                if (remoteError.Length == 0) remoteError = "MagicDNS אינו פעיל ב-Tailscale";
                return;
            }
            if (backend.Equals("NeedsLogin", StringComparison.OrdinalIgnoreCase)
                || backend.Equals("Stopped", StringComparison.OrdinalIgnoreCase)
                || backend.Equals("NoState", StringComparison.OrdinalIgnoreCase))
            {
                remoteTailscaleState = "loggedOut";
                remoteUrl = "";
                return;
            }
        }

        if (raw.IndexOf("Logged out", StringComparison.OrdinalIgnoreCase) >= 0
            || raw.IndexOf("not logged in", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            remoteTailscaleState = "loggedOut";
            remoteUrl = "";
            return;
        }

        remoteTailscaleState = "error";
        remoteUrl = "";
        if (remoteError.Length == 0 && raw.Length > 0) remoteError = Trunc(raw, 200);
    }

    void SendDesktopOnly(object message)
    {
        if (shuttingDown || IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke((MethodInvoker)delegate { SendDesktopOnly(message); }); }
            catch { }
            return;
        }
        if (ui != null && ui.CoreWebView2 != null)
            ui.CoreWebView2.PostWebMessageAsJson(json.Serialize(message));
    }

    void SendRemoteState()
    {
        string code = "";
        int minutes = RemotePairCodeMinutes;
        int devices;
        lock (remoteLock)
        {
            devices = remoteTokenList.Count;
            if (remotePairCode.Length == 6)
            {
                if (DateTime.UtcNow < remotePairExpires)
                {
                    code = remotePairCode;
                    minutes = Math.Max(1, (int)Math.Ceiling((remotePairExpires - DateTime.UtcNow).TotalMinutes));
                }
                else
                {
                    remotePairCode = "";
                    remotePairExpires = DateTime.MinValue;
                }
            }
        }
        SendDesktopOnly(new
        {
            type = "remote",
            on = remoteRunning,
            url = remoteUrl ?? "",
            code = code,
            codeMinutes = minutes,
            devices = devices,
            tailscale = remoteTailscaleState ?? "missing",
            error = remoteError ?? ""
        });
    }

    async void RefreshRemoteState()
    {
        if (remoteProbedOnce) SendRemoteState();
        if (remoteBusy)
        {
            if (!remoteProbedOnce) SendRemoteState();
            return;
        }
        await ProbeTailscaleAsync();
        remoteProbedOnce = true;
        SendRemoteState();
    }

    async void StartRemoteAccessOnLaunch()
    {
        if (remoteBusy) return;
        remoteBusy = true;
        try
        {
            await StartRemoteAccessAsync(false);
        }
        finally
        {
            remoteBusy = false;
        }
        if (remotePendingToggle.HasValue)
        {
            bool next = remotePendingToggle.Value;
            remotePendingToggle = null;
            if (next != remoteRunning) SetRemoteAccess(next);
        }
    }

    async void SetRemoteAccess(bool on)
    {
        if (remoteBusy)
        {
            remotePendingToggle = on;
            return;
        }
        remoteBusy = true;
        try
        {
            if (on) await StartRemoteAccessAsync(true);
            else await StopRemoteAccessAsync(true);
        }
        finally
        {
            remoteBusy = false;
        }
        if (remotePendingToggle.HasValue)
        {
            bool next = remotePendingToggle.Value;
            remotePendingToggle = null;
            if (next != remoteRunning) SetRemoteAccess(next);
        }
    }

    async Task StartRemoteAccessAsync(bool userInitiated)
    {
        remoteError = "";
        if (userInitiated)
        {
            settings["remoteAccess"] = true;
            SaveSettings();
        }
        await ProbeTailscaleAsync();
        remoteProbedOnce = true;
        if (remoteTailscaleState != "ok")
        {
            if (remoteTailscaleState == "missing") remoteError = "Tailscale לא מותקן במחשב";
            else if (remoteTailscaleState == "loggedOut") remoteError = "יש להתחבר ל-Tailscale במחשב";
            else if (remoteError.Length == 0) remoteError = "Tailscale לא זמין";
            StopRemoteServer();
            if (userInitiated) { settings["remoteAccess"] = false; SaveSettings(); }
            SendRemoteState();
            return;
        }

        if (!remoteRunning)
        {
            try { StartRemoteServer(); }
            catch (Exception ex)
            {
                remoteError = "לא ניתן להפעיל את השרת המקומי: " + ex.Message;
                if (userInitiated) { settings["remoteAccess"] = false; SaveSettings(); }
                SendRemoteState();
                return;
            }
        }

        string ts = FindTailscaleExe();
        // Only configure HTTPS port 8443; never touch port 443.
        Tuple<int, string> serve;
        if (remoteUseOwnNode)
        {
            // SumIT's own device: the whole name is SumIT's, so it takes the normal HTTPS port there.
            serve = await Exec(ts, OwnNodeArgs("serve --bg --https=443 http://127.0.0.1:" + RemotePort), null, 20000);
            if (serve.Item1 == 0) await Exec(ts, "serve --https=" + RemoteHttpsPort + " off", null, 15000);
        }
        else serve = await Exec(ts, "serve --bg --https=" + RemoteHttpsPort + " http://127.0.0.1:" + RemotePort, null, 20000);
        if (serve.Item1 != 0)
        {
            StopRemoteServer();
            remoteTailscaleState = "error";
            string msg = (serve.Item2 ?? "").Trim();
            remoteError = msg.Length > 0 ? Trunc(msg, 240) : "הפעלת tailscale serve נכשלה";
            if (userInitiated) { settings["remoteAccess"] = false; SaveSettings(); }
            SendRemoteState();
            return;
        }

        remoteServeEnabled = true;
        remoteError = "";
        if (userInitiated && RemoteDeviceCount() == 0)
        {
            GeneratePairingCodeInternal();
        }
        SendRemoteState();
    }

    async Task StopRemoteAccessAsync(bool userInitiated)
    {
        remoteError = "";
        if (userInitiated)
        {
            settings["remoteAccess"] = false;
            SaveSettings();
        }
        ClearPairingCodeInternal();
        StopRemoteServer();
        string ts = FindTailscaleExe();
        if (ts != null)
        {
            // Only turn off HTTPS port 8443; never touch port 443.
            await Exec(ts, "serve --https=" + RemoteHttpsPort + " off", null, 15000);
            if (remoteUseOwnNode) await Exec(ts, OwnNodeArgs("serve --https=443 off"), null, 15000);
        }
        StopOwnNode();
        remoteServeEnabled = false;
        await ProbeTailscaleAsync();
        remoteProbedOnce = true;
        SendRemoteState();
    }

    void StopRemoteAccessOnClose()
    {
        bool hadServe = remoteServeEnabled || remoteRunning;
        ClearPairingCodeInternal();
        StopRemoteServer();
        if (remoteCodeTimer != null)
        {
            try { remoteCodeTimer.Stop(); remoteCodeTimer.Dispose(); }
            catch { }
            remoteCodeTimer = null;
        }
        if (hadServe)
        {
            remoteServeEnabled = false;
            string ts = FindTailscaleExe();
            if (ts != null)
            {
                try
                {
                    var psi = new ProcessStartInfo(ts, "serve --https=" + RemoteHttpsPort + " off")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using (var p = Process.Start(psi))
                    {
                        if (p != null) p.WaitForExit(3000);
                    }
                }
                catch { }
            }
        }
        // The "sumit" device goes offline with the app; its serve setting is kept in its state for next time.
        StopOwnNode();
    }

    void GeneratePairingCodeInternal()
    {
        string code = NewSixDigitCode();
        lock (remoteLock)
        {
            remotePairCode = code;
            remotePairExpires = DateTime.UtcNow.AddMinutes(RemotePairCodeMinutes);
            remotePairFails = 0;
            remotePairLockedUntil = DateTime.MinValue;
        }
        ArmRemoteCodeExpiryTimer();
    }

    void ClearPairingCodeInternal()
    {
        lock (remoteLock)
        {
            remotePairCode = "";
            remotePairExpires = DateTime.MinValue;
        }
        if (remoteCodeTimer != null)
        {
            try { remoteCodeTimer.Stop(); }
            catch { }
        }
    }

    void ArmRemoteCodeExpiryTimer()
    {
        if (shuttingDown || IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke((MethodInvoker)ArmRemoteCodeExpiryTimer); }
            catch { }
            return;
        }
        if (remoteCodeTimer == null)
        {
            remoteCodeTimer = new System.Windows.Forms.Timer();
            remoteCodeTimer.Tick += delegate
            {
                remoteCodeTimer.Stop();
                SendRemoteState();
            };
        }
        remoteCodeTimer.Stop();
        remoteCodeTimer.Interval = RemotePairCodeMinutes * 60 * 1000 + 500;
        remoteCodeTimer.Start();
    }

    void NewRemotePairCode()
    {
        if (!remoteRunning)
        {
            SendRemoteState();
            return;
        }
        GeneratePairingCodeInternal();
        SendRemoteState();
    }

    void ForgetRemoteDevices()
    {
        lock (remoteLock)
        {
            remoteTokenList.Clear();
            remotePairCode = "";
            remotePairExpires = DateTime.MinValue;
        }
        settings["remoteTokens"] = new ArrayList();
        SaveSettings();
        CloseAllRemoteClients();
        SendRemoteState();
    }

    // ---------- Server lifecycle & SSE broadcasting ----------

    void StartRemoteServer()
    {
        if (remoteRunning) return;
        var listener = new TcpListener(IPAddress.Loopback, RemotePort);
        listener.Start();
        remoteListener = listener;
        remoteRunning = true;
        var acceptThread = new Thread(new ThreadStart(delegate { RemoteAcceptLoop(listener); }))
        {
            IsBackground = true,
            Name = "SumIT-RemoteAccept"
        };
        acceptThread.Start();
    }

    void StopRemoteServer()
    {
        remoteRunning = false;
        var listener = remoteListener;
        remoteListener = null;
        if (listener != null)
        {
            try { listener.Stop(); }
            catch { }
        }
        CloseAllRemoteClients();
    }

    void CloseAllRemoteClients()
    {
        RemoteSseClient[] snapshot;
        lock (remoteClientsLock)
        {
            snapshot = new RemoteSseClient[remoteClients.Count];
            remoteClients.Values.CopyTo(snapshot, 0);
            remoteClients.Clear();
        }
        for (int i = 0; i < snapshot.Length; i++) snapshot[i].Close();
    }

    void RemoteAcceptLoop(TcpListener listener)
    {
        while (remoteRunning && !shuttingDown)
        {
            TcpClient tcp;
            try { tcp = listener.AcceptTcpClient(); }
            catch { if (!remoteRunning || shuttingDown) break; continue; }
            ThreadPool.QueueUserWorkItem(delegate { HandleRemoteConnection(tcp); });
        }
    }

    // Non-blocking broadcast called from Send() on the UI thread.
    void BroadcastRemoteJson(string payload)
    {
        if (string.IsNullOrEmpty(payload)) return;
        RemoteSseClient[] snapshot;
        lock (remoteClientsLock)
        {
            if (remoteClients.Count == 0) return;
            snapshot = new RemoteSseClient[remoteClients.Count];
            remoteClients.Values.CopyTo(snapshot, 0);
        }
        for (int i = 0; i < snapshot.Length; i++) snapshot[i].Enqueue(payload);
    }

    void SendToRemoteClient(string clientId, object message)
    {
        if (string.IsNullOrEmpty(clientId) || message == null) return;
        RemoteSseClient client;
        lock (remoteClientsLock)
        {
            if (!remoteClients.TryGetValue(clientId, out client)) return;
        }
        string payload = NewRemoteJson().Serialize(message);
        client.Enqueue(payload);
    }

    void RegisterRemoteSseClient(string clientId, TcpClient tcp, NetworkStream stream, bool gzip)
    {
        RemoteSseClient old = null;
        RemoteSseClient client;
        lock (remoteClientsLock)
        {
            if (remoteClients.Count >= RemoteMaxSseClients && !remoteClients.ContainsKey(clientId))
            {
                WriteSimpleResponse(stream, 503, "Service Unavailable", "Too many clients");
                try { tcp.Close(); } catch { }
                return;
            }
            remoteClients.TryGetValue(clientId, out old);
            client = new RemoteSseClient(clientId, tcp, stream, OnRemoteClientClosed, gzip);
            remoteClients[clientId] = client;
        }
        if (old != null) old.Close();
        client.Start();
    }

    void OnRemoteClientClosed(RemoteSseClient client)
    {
        lock (remoteClientsLock)
        {
            RemoteSseClient current;
            if (remoteClients.TryGetValue(client.Id, out current) && object.ReferenceEquals(current, client))
                remoteClients.Remove(client.Id);
        }
    }

    // ---------- Minimal HTTP/1.1 connection handler ----------

    void HandleRemoteConnection(TcpClient tcp)
    {
        bool keepOpen = false;
        try
        {
            tcp.NoDelay = true;
            tcp.ReceiveTimeout = 10000;
            tcp.SendTimeout = 15000;
            NetworkStream stream = tcp.GetStream();

            // Read request headers strictly capped at 16 KB.
            byte[] headerBuf = new byte[RemoteMaxHeaderBytes];
            int filled = 0;
            int headerEnd = -1;
            while (headerEnd < 0)
            {
                if (filled >= RemoteMaxHeaderBytes)
                {
                    WriteSimpleResponse(stream, 431, "Request Header Fields Too Large", "Header too large");
                    return;
                }
                int n = stream.Read(headerBuf, filled, RemoteMaxHeaderBytes - filled);
                if (n <= 0) return;
                int scanFrom = Math.Max(0, filled - 3);
                filled += n;
                headerEnd = FindHeaderEnd(headerBuf, scanFrom, filled);
            }

            string headerText = Encoding.UTF8.GetString(headerBuf, 0, headerEnd);
            string[] lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length == 0 || lines[0].Length == 0)
            {
                WriteSimpleResponse(stream, 400, "Bad Request", "Bad Request");
                return;
            }

            string[] reqLine = lines[0].Split(' ');
            if (reqLine.Length < 2)
            {
                WriteSimpleResponse(stream, 400, "Bad Request", "Bad Request");
                return;
            }

            string method = reqLine[0].ToUpperInvariant();
            string rawTarget = reqLine[1];
            int hashIdx = rawTarget.IndexOf('#');
            if (hashIdx >= 0) rawTarget = rawTarget.Substring(0, hashIdx);
            int qIdx = rawTarget.IndexOf('?');
            string path = qIdx >= 0 ? rawTarget.Substring(0, qIdx) : rawTarget;
            string query = qIdx >= 0 ? rawTarget.Substring(qIdx + 1) : "";

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length == 0) continue;
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string k = line.Substring(0, colon).Trim();
                string v = line.Substring(colon + 1).Trim();
                if (k.Equals("Cookie", StringComparison.OrdinalIgnoreCase) && headers.ContainsKey(k))
                    headers[k] = headers[k] + "; " + v;
                else
                    headers[k] = v;
            }

            int leftoverOffset = headerEnd + 4;
            int leftoverLen = filled - leftoverOffset;

            // Public pairing endpoints (no auth cookie required).
            if (method == "GET" && path == "/pair")
            {
                ServeStaticFile(stream, Path.Combine(WebDir, "pair.html"), WebDir, headers);
                return;
            }
            if (method == "POST" && path == "/api/pair")
            {
                byte[] pairBody;
                int pairErr;
                if (!ReadRequestBody(stream, headers, headerBuf, leftoverOffset, leftoverLen, out pairBody, out pairErr))
                {
                    WriteBodyError(stream, pairErr);
                    return;
                }
                HandlePairPost(stream, headers, pairBody);
                return;
            }

            // Every other route requires a valid authentication cookie.
            if (!HasValidRemoteCookie(headers) && !IsOwnerTailscaleRequest(headers))
            {
                bool htmlOrRoot = method == "GET" && (path == "/"
                    || path.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".htm", StringComparison.OrdinalIgnoreCase));
                if (htmlOrRoot) WriteRedirect(stream, "/pair");
                else WriteSimpleResponse(stream, 401, "Unauthorized", "Unauthorized");
                return;
            }

            // Authenticated routes.
            if (method == "GET" && path == "/api/events")
            {
                string clientId = QueryParam(query, "client");
                if (string.IsNullOrEmpty(clientId) || clientId.Length > 128)
                    clientId = "c-" + Guid.NewGuid().ToString("N");
                keepOpen = true;
                // Not compressed: .NET Framework's GZipStream.Flush does not push a message out on its own, so updates
                // would wait for the next one. Pages and files are compressed instead (ServeStaticFile).
                RegisterRemoteSseClient(clientId, tcp, stream, false);
                return;
            }

            if (method == "POST" && path == "/api/msg")
            {
                byte[] msgBody;
                int msgErr;
                if (!ReadRequestBody(stream, headers, headerBuf, leftoverOffset, leftoverLen, out msgBody, out msgErr))
                {
                    WriteBodyError(stream, msgErr);
                    return;
                }
                HandleRemoteMsgPost(stream, QueryParam(query, "client"), msgBody);
                return;
            }

            if (method == "GET" && path.StartsWith("/files/", StringComparison.Ordinal))
            {
                string rel = path.Substring("/files/".Length);
                string resolved = ResolveSafeFilePath(StudyRoot, rel);
                if (resolved == null)
                {
                    WriteSimpleResponse(stream, 403, "Forbidden", "Forbidden");
                    return;
                }
                ServeStaticFile(stream, resolved, StudyRoot, headers);
                return;
            }

            if (method == "GET")
            {
                string resolved;
                if (path == "/")
                    resolved = Path.GetFullPath(Path.Combine(WebDir, "ui.html"));
                else if (path.StartsWith("/", StringComparison.Ordinal))
                    resolved = ResolveSafeFilePath(WebDir, path.Substring(1));
                else
                    resolved = null;

                if (resolved == null)
                {
                    WriteSimpleResponse(stream, 403, "Forbidden", "Forbidden");
                    return;
                }
                ServeStaticFile(stream, resolved, WebDir, headers);
                return;
            }

            WriteSimpleResponse(stream, 405, "Method Not Allowed", "Method Not Allowed");
        }
        catch { }
        finally
        {
            if (!keepOpen)
            {
                try
                {
                    // Half-close send side and drain already-buffered bytes so error replies (e.g. 431/413)
                    // are not aborted by a TCP RST when closing the socket on Windows.
                    tcp.Client.Shutdown(SocketShutdown.Send);
                    NetworkStream ns = tcp.GetStream();
                    byte[] drain = new byte[1024];
                    int drained = 0;
                    while (ns.DataAvailable && drained < 8192)
                    {
                        int dn = ns.Read(drain, 0, drain.Length);
                        if (dn <= 0) break;
                        drained += dn;
                    }
                }
                catch { }
                try { tcp.Close(); }
                catch { }
            }
        }
    }

    static int FindHeaderEnd(byte[] buf, int start, int length)
    {
        for (int i = start; i <= length - 4; i++)
        {
            if (buf[i] == '\r' && buf[i + 1] == '\n' && buf[i + 2] == '\r' && buf[i + 3] == '\n')
                return i;
        }
        return -1;
    }

    static void WriteBodyError(NetworkStream stream, int statusCode)
    {
        if (statusCode == 413) WriteSimpleResponse(stream, 413, "Payload Too Large", "Payload too large");
        else WriteSimpleResponse(stream, 400, "Bad Request", "Bad Request");
    }

    static bool ReadRequestBody(NetworkStream stream, Dictionary<string, string> headers, byte[] leftoverBuf, int leftoverOffset, int leftoverLen, out byte[] body, out int errorStatus)
    {
        body = new byte[0];
        errorStatus = 0;

        string expect;
        if (headers.TryGetValue("Expect", out expect) && expect.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            try
            {
                byte[] cont = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                stream.Write(cont, 0, cont.Length);
                stream.Flush();
            }
            catch { }
        }

        string te;
        if (headers.TryGetValue("Transfer-Encoding", out te) && te.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return ReadChunkedBody(stream, leftoverBuf, leftoverOffset, leftoverLen, out body, out errorStatus);
        }

        string clStr;
        if (!headers.TryGetValue("Content-Length", out clStr)) return true;

        long contentLen;
        if (!long.TryParse(clStr.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out contentLen) || contentLen < 0)
        {
            errorStatus = 400;
            return false;
        }
        if (contentLen > RemoteMaxBodyBytes)
        {
            errorStatus = 413;
            return false;
        }
        int total = (int)contentLen;
        if (total == 0) return true;

        byte[] result = new byte[total];
        int copied = Math.Min(leftoverLen, total);
        if (copied > 0) Buffer.BlockCopy(leftoverBuf, leftoverOffset, result, 0, copied);
        while (copied < total)
        {
            int n = stream.Read(result, copied, total - copied);
            if (n <= 0)
            {
                errorStatus = 400;
                return false;
            }
            copied += n;
        }
        body = result;
        return true;
    }

    static bool ReadChunkedBody(NetworkStream stream, byte[] leftoverBuf, int leftoverOffset, int leftoverLen, out byte[] body, out int errorStatus)
    {
        body = new byte[0];
        errorStatus = 0;
        var reader = new PrefixedReader(stream, leftoverBuf, leftoverOffset, leftoverLen);
        using (var ms = new MemoryStream())
        {
            while (true)
            {
                string sizeLine = reader.ReadLine(64);
                if (sizeLine == null) { errorStatus = 400; return false; }
                int semi = sizeLine.IndexOf(';');
                if (semi >= 0) sizeLine = sizeLine.Substring(0, semi);
                int chunkSize;
                if (!int.TryParse(sizeLine.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out chunkSize) || chunkSize < 0)
                {
                    errorStatus = 400;
                    return false;
                }
                if (chunkSize == 0)
                {
                    // Consume trailing CRLF / empty trailer line.
                    reader.ReadLine(64);
                    break;
                }
                if (ms.Length + chunkSize > RemoteMaxBodyBytes)
                {
                    errorStatus = 413;
                    return false;
                }
                byte[] chunk = new byte[chunkSize];
                if (!reader.ReadExact(chunk, 0, chunkSize))
                {
                    errorStatus = 400;
                    return false;
                }
                ms.Write(chunk, 0, chunkSize);
                if (reader.ReadLine(4) == null)
                {
                    errorStatus = 400;
                    return false;
                }
            }
            body = ms.ToArray();
            return true;
        }
    }

    bool HasValidRemoteCookie(Dictionary<string, string> headers)
    {
        string cookieHeader;
        if (!headers.TryGetValue("Cookie", out cookieHeader) || string.IsNullOrEmpty(cookieHeader)) return false;
        string[] parts = cookieHeader.Split(';');
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i].Trim();
            int eq = p.IndexOf('=');
            if (eq <= 0) continue;
            string name = p.Substring(0, eq).Trim();
            if (!name.Equals(RemoteCookieName, StringComparison.Ordinal)) continue;
            string val = p.Substring(eq + 1).Trim();
            if (VerifyRemoteToken(val)) return true;
        }
        return false;
    }

    // `tailscale serve` adds Tailscale-User-Login for requests from a person's device on the tailnet and drops any
    // copy the client sent, so a device signed in to the same Tailscale account as this PC is the student's own.
    // Tagged devices and people the PC was shared with carry no header or another login and still need a code.
    bool IsOwnerTailscaleRequest(Dictionary<string, string> headers)
    {
        string owner = remoteOwnerLogin;
        if (string.IsNullOrEmpty(owner)) return false;
        string login;
        if (!headers.TryGetValue("Tailscale-User-Login", out login)) return false;
        return login.Trim().Equals(owner, StringComparison.OrdinalIgnoreCase);
    }

    static string QueryParam(string query, string key)
    {
        if (string.IsNullOrEmpty(query)) return "";
        string[] pairs = query.Split('&');
        for (int i = 0; i < pairs.Length; i++)
        {
            string p = pairs[i];
            int eq = p.IndexOf('=');
            string k = eq >= 0 ? p.Substring(0, eq) : p;
            string v = eq >= 0 ? p.Substring(eq + 1) : "";
            try
            {
                if (Uri.UnescapeDataString(k.Replace('+', ' ')) == key)
                    return Uri.UnescapeDataString(v.Replace('+', ' '));
            }
            catch { }
        }
        return "";
    }

    void HandlePairPost(NetworkStream stream, Dictionary<string, string> headers, byte[] bodyBytes)
    {
        Dictionary<string, object> data;
        try
        {
            string text = Encoding.UTF8.GetString(bodyBytes);
            data = NewRemoteJson().Deserialize<Dictionary<string, object>>(text);
        }
        catch
        {
            WriteJsonResponse(stream, 200, "OK", "{\"ok\":false}", null);
            return;
        }

        string submitted = Str(data, "code").Trim();
        string ua;
        headers.TryGetValue("User-Agent", out ua);

        string issuedToken = null;
        bool stateChanged = false;
        bool locked = false;

        lock (remoteLock)
        {
            DateTime now = DateTime.UtcNow;
            if (now < remotePairLockedUntil)
            {
                // Locked out after 5 wrong attempts.
                locked = true;
            }
            else
            {
                bool active = remotePairCode.Length == 6 && now < remotePairExpires;
                bool match = active && FixedTimeEquals(submitted, remotePairCode);
                if (match)
                {
                    // Single-use pairing code: clear immediately and issue random 32-byte token.
                    remotePairCode = "";
                    remotePairExpires = DateTime.MinValue;
                    remotePairFails = 0;
                    issuedToken = NewRandomToken();
                    remoteTokenList.Add(new Dictionary<string, object>
                    {
                        { "hash", Sha256Hex(issuedToken) },
                        { "name", DeviceNameFromUserAgent(ua) },
                        { "created", now.ToString("o") }
                    });
                    stateChanged = true;
                }
                else
                {
                    remotePairFails++;
                    if (remotePairFails >= RemoteMaxPairFails)
                    {
                        remotePairLockedUntil = now.AddMinutes(RemotePairLockMinutes);
                        remotePairFails = 0;
                        locked = true;
                        if (remotePairCode.Length > 0)
                        {
                            remotePairCode = "";
                            remotePairExpires = DateTime.MinValue;
                            stateChanged = true;
                        }
                    }
                }
            }
        }

        if (stateChanged && !shuttingDown && !IsDisposed && IsHandleCreated)
        {
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (shuttingDown || IsDisposed) return;
                    settings["remoteTokens"] = SnapshotRemoteTokensForSettings();
                    SaveSettings();
                    SendRemoteState();
                });
            }
            catch { }
        }

        if (issuedToken != null)
        {
            string cookie = RemoteCookieName + "=" + issuedToken + "; Path=/; Max-Age=31536000; HttpOnly; Secure; SameSite=Strict";
            WriteJsonResponse(stream, 200, "OK", "{\"ok\":true}", cookie);
        }
        else if (locked)
        {
            WriteJsonResponse(stream, 200, "OK", "{\"ok\":false,\"locked\":true}", null);
        }
        else
        {
            WriteJsonResponse(stream, 200, "OK", "{\"ok\":false}", null);
        }
    }

    void HandleRemoteMsgPost(NetworkStream stream, string clientId, byte[] bodyBytes)
    {
        Dictionary<string, object> msg;
        try
        {
            string text = Encoding.UTF8.GetString(bodyBytes);
            msg = NewRemoteJson().Deserialize<Dictionary<string, object>>(text);
        }
        catch
        {
            WriteSimpleResponse(stream, 400, "Bad Request", "Invalid JSON");
            return;
        }
        if (msg == null)
        {
            WriteSimpleResponse(stream, 400, "Bad Request", "Invalid JSON");
            return;
        }
        if (!shuttingDown && !IsDisposed && IsHandleCreated && !demo)
        {
            string cid = clientId ?? "";
            Dictionary<string, object> payload = msg;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (shuttingDown || IsDisposed) return;
                    HandleRemoteUiMessage(cid, payload);
                });
            }
            catch { }
        }
        byte[] resp = Encoding.ASCII.GetBytes("HTTP/1.1 204 No Content\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
        stream.Write(resp, 0, resp.Length);
        stream.Flush();
    }

    static string ContentTypeFor(string path)
    {
        string ext = Path.GetExtension(path) ?? "";
        string mime;
        return RemoteMimeTypes.TryGetValue(ext, out mime) ? mime : "application/octet-stream";
    }

    static void ServeStaticFile(NetworkStream stream, string fullPath, string rootDir, Dictionary<string, string> headers)
    {
        if (!IsPathInsideRoot(fullPath, rootDir) || !File.Exists(fullPath))
        {
            WriteSimpleResponse(stream, 404, "Not Found", "Not Found");
            return;
        }

        // Over a phone network every byte and round trip counts (the connection is often relayed): the browser keeps
        // a copy and asks "changed?" (ETag -> 304), and text files go compressed.
        string etag = null;
        try
        {
            var info = new FileInfo(fullPath);
            etag = "\"" + info.Length.ToString("x", CultureInfo.InvariantCulture) + "-" + info.LastWriteTimeUtc.Ticks.ToString("x", CultureInfo.InvariantCulture) + "\"";
            string inm;
            if (headers != null && headers.TryGetValue("If-None-Match", out inm) && inm.IndexOf(etag, StringComparison.Ordinal) >= 0)
            {
                byte[] nm = Encoding.ASCII.GetBytes("HTTP/1.1 304 Not Modified\r\nETag: " + etag + "\r\nCache-Control: " + RemoteCacheControl(fullPath) + "\r\nConnection: close\r\n\r\n");
                stream.Write(nm, 0, nm.Length);
                stream.Flush();
                return;
            }
            string ae;
            bool wantsRange = headers != null && headers.ContainsKey("Range");
            if (!wantsRange && headers != null && headers.TryGetValue("Accept-Encoding", out ae) && ae.IndexOf("gzip", StringComparison.OrdinalIgnoreCase) >= 0
                && IsCompressible(fullPath) && info.Length > 1024 && info.Length < 64L * 1024 * 1024)
            {
                byte[] gz = GzipCached(fullPath, etag);
                var hb = new StringBuilder();
                hb.Append("HTTP/1.1 200 OK\r\n");
                hb.Append("Content-Type: ").Append(ContentTypeFor(fullPath)).Append("\r\n");
                hb.Append("Content-Encoding: gzip\r\nVary: Accept-Encoding\r\n");
                hb.Append("Content-Length: ").Append(gz.Length.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
                hb.Append("ETag: ").Append(etag).Append("\r\n");
                hb.Append("Cache-Control: ").Append(RemoteCacheControl(fullPath)).Append("\r\n");
                hb.Append("X-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n");
                byte[] h = Encoding.ASCII.GetBytes(hb.ToString());
                stream.Write(h, 0, h.Length);
                stream.Write(gz, 0, gz.Length);
                stream.Flush();
                return;
            }
        }
        catch { etag = null; }

        try
        {
            using (var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                long totalLen = fs.Length;
                long start = 0;
                long end = totalLen - 1;
                bool partial = false;

                string rangeHeader;
                if (totalLen > 0 && headers != null && headers.TryGetValue("Range", out rangeHeader)
                    && rangeHeader.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
                {
                    string spec = rangeHeader.Substring(6).Trim();
                    int comma = spec.IndexOf(',');
                    if (comma >= 0) spec = spec.Substring(0, comma).Trim();
                    int dash = spec.IndexOf('-');
                    if (dash >= 0)
                    {
                        string s1 = spec.Substring(0, dash).Trim();
                        string s2 = spec.Substring(dash + 1).Trim();
                        long rStart, rEnd;
                        if (s1.Length == 0 && long.TryParse(s2, NumberStyles.Integer, CultureInfo.InvariantCulture, out rEnd) && rEnd > 0)
                        {
                            start = Math.Max(0, totalLen - rEnd);
                            end = totalLen - 1;
                            partial = true;
                        }
                        else if (long.TryParse(s1, NumberStyles.Integer, CultureInfo.InvariantCulture, out rStart) && rStart >= 0 && rStart < totalLen)
                        {
                            start = rStart;
                            if (s2.Length > 0 && long.TryParse(s2, NumberStyles.Integer, CultureInfo.InvariantCulture, out rEnd))
                                end = Math.Min(totalLen - 1, Math.Max(start, rEnd));
                            else
                                end = totalLen - 1;
                            partial = true;
                        }
                    }
                }

                long sendLen = totalLen == 0 ? 0 : (end - start + 1);
                var sb = new StringBuilder();
                if (partial)
                    sb.Append("HTTP/1.1 206 Partial Content\r\n");
                else
                    sb.Append("HTTP/1.1 200 OK\r\n");
                sb.Append("Content-Type: ").Append(ContentTypeFor(fullPath)).Append("\r\n");
                sb.Append("Content-Length: ").Append(sendLen.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
                sb.Append("Accept-Ranges: bytes\r\n");
                if (partial)
                    sb.Append("Content-Range: bytes ").Append(start.ToString(CultureInfo.InvariantCulture)).Append('-')
                      .Append(end.ToString(CultureInfo.InvariantCulture)).Append('/')
                      .Append(totalLen.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
                sb.Append("Cache-Control: ").Append(RemoteCacheControl(fullPath)).Append("\r\n");
                if (etag != null) sb.Append("ETag: ").Append(etag).Append("\r\n");
                sb.Append("X-Content-Type-Options: nosniff\r\n");
                sb.Append("Connection: close\r\n\r\n");

                byte[] hdr = Encoding.ASCII.GetBytes(sb.ToString());
                stream.Write(hdr, 0, hdr.Length);

                if (sendLen > 0)
                {
                    if (start > 0) fs.Seek(start, SeekOrigin.Begin);
                    byte[] buf = new byte[65536];
                    long remaining = sendLen;
                    while (remaining > 0)
                    {
                        int toRead = (int)Math.Min(buf.Length, remaining);
                        int n = fs.Read(buf, 0, toRead);
                        if (n <= 0) break;
                        stream.Write(buf, 0, n);
                        remaining -= n;
                    }
                }
                stream.Flush();
            }
        }
        catch
        {
            try { WriteSimpleResponse(stream, 500, "Internal Server Error", "Error"); }
            catch { }
        }
    }

    static bool IsCompressible(string path)
    {
        string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
        return ext == ".html" || ext == ".htm" || ext == ".js" || ext == ".mjs" || ext == ".css" || ext == ".json" || ext == ".svg"
            || ext == ".webmanifest" || ext == ".txt" || ext == ".md" || ext == ".csv" || ext == ".xml" || ext == ".vtt" || ext == ".srt";
    }

    // Fonts and KaTeX never change under the same name; the app's own files and summaries are checked every time (ETag).
    static string RemoteCacheControl(string path)
    {
        string p = path.Replace('/', '\\');
        bool fixedAsset = p.IndexOf("\\vendor\\", StringComparison.OrdinalIgnoreCase) >= 0 || p.IndexOf("\\.sumit-math\\", StringComparison.OrdinalIgnoreCase) >= 0;
        return fixedAsset ? "private, max-age=604800" : "private, no-cache";
    }

    static readonly object gzipCacheLock = new object();
    static readonly Dictionary<string, byte[]> gzipCache = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
    static readonly Queue<string> gzipCacheOrder = new Queue<string>();

    static byte[] GzipCached(string fullPath, string etag)
    {
        string key = fullPath + "|" + etag;
        lock (gzipCacheLock)
        {
            byte[] hit;
            if (gzipCache.TryGetValue(key, out hit)) return hit;
        }
        byte[] raw;
        using (var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var ms = new MemoryStream()) { fs.CopyTo(ms); raw = ms.ToArray(); }
        byte[] gz;
        using (var outMs = new MemoryStream())
        {
            using (var g = new System.IO.Compression.GZipStream(outMs, System.IO.Compression.CompressionLevel.Optimal, true)) g.Write(raw, 0, raw.Length);
            gz = outMs.ToArray();
        }
        lock (gzipCacheLock)
        {
            if (!gzipCache.ContainsKey(key))
            {
                gzipCache[key] = gz;
                gzipCacheOrder.Enqueue(key);
                while (gzipCacheOrder.Count > 80) gzipCache.Remove(gzipCacheOrder.Dequeue());
            }
        }
        return gz;
    }

    static void WriteRedirect(NetworkStream stream, string location)
    {
        string resp = "HTTP/1.1 302 Found\r\n"
            + "Location: " + location + "\r\n"
            + "Content-Length: 0\r\n"
            + "Cache-Control: no-store\r\n"
            + "Connection: close\r\n\r\n";
        byte[] bytes = Encoding.ASCII.GetBytes(resp);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }

    static void WriteJsonResponse(NetworkStream stream, int code, string reason, string jsonBody, string setCookie)
    {
        byte[] body = Encoding.UTF8.GetBytes(jsonBody ?? "{}");
        var sb = new StringBuilder();
        sb.Append("HTTP/1.1 ").Append(code.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(reason).Append("\r\n");
        sb.Append("Content-Type: application/json; charset=utf-8\r\n");
        sb.Append("Content-Length: ").Append(body.Length.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
        sb.Append("Cache-Control: no-store\r\n");
        if (!string.IsNullOrEmpty(setCookie)) sb.Append("Set-Cookie: ").Append(setCookie).Append("\r\n");
        sb.Append("Connection: close\r\n\r\n");
        byte[] hdr = Encoding.ASCII.GetBytes(sb.ToString());
        stream.Write(hdr, 0, hdr.Length);
        if (body.Length > 0) stream.Write(body, 0, body.Length);
        stream.Flush();
    }

    static void WriteSimpleResponse(NetworkStream stream, int code, string reason, string text)
    {
        byte[] body = Encoding.UTF8.GetBytes(text ?? reason);
        string hdrStr = "HTTP/1.1 " + code.ToString(CultureInfo.InvariantCulture) + " " + reason + "\r\n"
            + "Content-Type: text/plain; charset=utf-8\r\n"
            + "Content-Length: " + body.Length.ToString(CultureInfo.InvariantCulture) + "\r\n"
            + "Cache-Control: no-store\r\n"
            + "Connection: close\r\n\r\n";
        byte[] hdr = Encoding.ASCII.GetBytes(hdrStr);
        stream.Write(hdr, 0, hdr.Length);
        if (body.Length > 0) stream.Write(body, 0, body.Length);
        stream.Flush();
    }

    // ---------- Helper classes ----------

    sealed class PrefixedReader
    {
        readonly Stream stream;
        readonly byte[] prefix;
        int pos;
        readonly int end;

        public PrefixedReader(Stream stream, byte[] buf, int offset, int length)
        {
            this.stream = stream;
            this.prefix = buf;
            this.pos = offset;
            this.end = offset + length;
        }

        int ReadByteInternal()
        {
            if (pos < end) return prefix[pos++];
            return stream.ReadByte();
        }

        public string ReadLine(int maxLen)
        {
            var sb = new StringBuilder();
            while (sb.Length <= maxLen)
            {
                int b = ReadByteInternal();
                if (b < 0) return null;
                if (b == '\n')
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] == '\r') sb.Length--;
                    return sb.ToString();
                }
                sb.Append((char)b);
            }
            return null;
        }

        public bool ReadExact(byte[] dst, int offset, int count)
        {
            int done = 0;
            if (pos < end)
            {
                int avail = Math.Min(end - pos, count);
                Buffer.BlockCopy(prefix, pos, dst, offset, avail);
                pos += avail;
                done += avail;
            }
            while (done < count)
            {
                int n = stream.Read(dst, offset + done, count - done);
                if (n <= 0) return false;
                done += n;
            }
            return true;
        }
    }

    sealed class RemoteSseClient
    {
        public readonly string Id;
        readonly TcpClient tcp;
        readonly NetworkStream stream;
        readonly Action<RemoteSseClient> onClosed;
        readonly object sync = new object();
        readonly Queue<string> queue = new Queue<string>();
        volatile bool closed;

        readonly bool gzip;

        public RemoteSseClient(string id, TcpClient tcp, NetworkStream stream, Action<RemoteSseClient> onClosed, bool gzip)
        {
            this.gzip = gzip;
            Id = id;
            this.tcp = tcp;
            this.stream = stream;
            this.onClosed = onClosed;
        }

        public void Start()
        {
            var t = new Thread(new ThreadStart(WriterLoop))
            {
                IsBackground = true,
                Name = "SumIT-SSE-" + Id
            };
            t.Start();
        }

        public void Enqueue(string jsonPayload)
        {
            if (closed) return;
            lock (sync)
            {
                if (closed) return;
                // A phone that stopped reading (asleep) would silently lose messages; drop the connection instead,
                // so it reconnects and asks for the whole state again.
                if (queue.Count >= RemoteMaxSseQueue) { closed = true; queue.Clear(); Monitor.PulseAll(sync); try { tcp.Close(); } catch { } return; }
                queue.Enqueue(jsonPayload);
                Monitor.Pulse(sync);
            }
        }

        public void Close()
        {
            if (closed) return;
            closed = true;
            lock (sync) Monitor.PulseAll(sync);
            try { tcp.Close(); }
            catch { }
        }

        void WriterLoop()
        {
            try
            {
                tcp.NoDelay = true;
                tcp.SendTimeout = 15000;
                byte[] headerBytes = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 200 OK\r\n"
                    + "Content-Type: text/event-stream; charset=utf-8\r\n"
                    + "Cache-Control: no-cache, no-transform\r\n"
                    + (gzip ? "Content-Encoding: gzip\r\nVary: Accept-Encoding\r\n" : "")
                    + "Connection: keep-alive\r\n"
                    + "X-Accel-Buffering: no\r\n\r\n");
                stream.Write(headerBytes, 0, headerBytes.Length);
                stream.Flush();
                // One compressed stream for the whole connection: repeated JSON (course lists) shrinks a lot. Each
                // message is flushed on its own, so it still arrives at once.
                Stream outStream = gzip ? (Stream)new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionLevel.Fastest, true) : stream;
                byte[] hello = Encoding.ASCII.GetBytes(": connected\n\n");
                outStream.Write(hello, 0, hello.Length);
                outStream.Flush();

                byte[] pingBytes = Encoding.ASCII.GetBytes(": ping\n\n");
                while (!closed)
                {
                    string next = null;
                    lock (sync)
                    {
                        if (queue.Count == 0 && !closed)
                            Monitor.Wait(sync, RemoteSsePingMs);
                        if (closed) break;
                        if (queue.Count > 0) next = queue.Dequeue();
                    }
                    if (next != null)
                    {
                        if (next.IndexOf('\n') >= 0 || next.IndexOf('\r') >= 0)
                            next = next.Replace('\r', ' ').Replace('\n', ' ');
                        // Big messages (course lists, ~150 KB of JSON) go as one gzip block in base64, which the page
                        // unpacks (remote-host.js); on a relayed phone connection that is ~8x less to send.
                        if (next.Length > 8192)
                        {
                            byte[] rawMsg = Encoding.UTF8.GetBytes(next);
                            using (var gms = new MemoryStream())
                            {
                                using (var gz = new System.IO.Compression.GZipStream(gms, System.IO.Compression.CompressionLevel.Fastest, true)) gz.Write(rawMsg, 0, rawMsg.Length);
                                next = "gz:" + Convert.ToBase64String(gms.ToArray());
                            }
                        }
                        byte[] frame = Encoding.UTF8.GetBytes("data: " + next + "\n\n");
                        outStream.Write(frame, 0, frame.Length);
                        outStream.Flush();
                        stream.Flush();
                    }
                    else
                    {
                        outStream.Write(pingBytes, 0, pingBytes.Length);
                        outStream.Flush();
                        stream.Flush();
                    }
                }
            }
            catch { }
            finally
            {
                Close();
                onClosed(this);
            }
        }
    }
}
