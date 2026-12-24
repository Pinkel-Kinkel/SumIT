using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
partial class HitStudent
{
    internal void PrepareStudyPage(string page)
    {
        if (!File.Exists(page)) return;
        string dir = Path.Combine(Path.GetDirectoryName(page), ".sumit-math");
        Directory.CreateDirectory(dir);
        string source = Path.Combine(WebDir, "vendor", "katex");
        foreach (string f in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            string dest = Path.Combine(dir, f.Substring(source.Length + 1));
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            if (!File.Exists(dest) || new FileInfo(dest).Length != new FileInfo(f).Length) File.Copy(f, dest, true);
        }
        CopyIfChanged(Path.Combine(WebDir, "study-math.js"), Path.Combine(dir, "study-math.js"));
        string html = File.ReadAllText(page, Encoding.UTF8), orig = html;
        if (!Regex.IsMatch(html, @"<!doctype\s+html", RegexOptions.IgnoreCase)) html = "<!doctype html>\n" + html;
        html = Regex.Replace(html, @"<!-- sumit-render-start -->[\s\S]*?<!-- sumit-render-end -->", "");
        // Without a viewport tag a phone lays the page out 980px wide and shrinks it; the render block adds the only one.
        html = Regex.Replace(html, @"<meta\b[^>]*name\s*=\s*['""]?viewport['""]?[^>]*>", "", RegexOptions.IgnoreCase);
        // Replace only KaTeX CDN resources, preserving the generated page's interactive behavior.
        html = Regex.Replace(html, @"<script\b[^>]*src\s*=\s*['""][^'""]*(?:katex|auto-render)[^'""]*['""][^>]*>\s*</script>", "", RegexOptions.IgnoreCase);
        html = Regex.Replace(html, @"<link\b[^>]*href\s*=\s*['""][^'""]*katex[^'""]*['""][^>]*>", "", RegexOptions.IgnoreCase);
        const string resources = "<!-- sumit-render-start --><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><link rel=\"stylesheet\" href=\".sumit-math/katex.min.css\">"
            + "<style>html,body{direction:rtl}body{font-family:'Segoe UI',Arial,sans-serif}p,li,td,th{unicode-bidi:plaintext}:is(p,li,td,th):has(> .sn:first-child,> b.step:first-child,> .step-title:first-child,> .step-label:first-child){unicode-bidi:isolate}.katex,.katex-display,.sumit-math{direction:ltr!important;unicode-bidi:isolate!important}.sumit-math{display:inline-block;max-width:100%}.katex-display{overflow-x:auto;overflow-y:hidden}td .katex,th .katex,td .katex-html,th .katex-html{white-space:nowrap!important}.sumit-math-error{color:#b45309}code,pre{direction:ltr;unicode-bidi:isolate}.sumit-step,.step{display:block;margin:.9em 0;line-height:1.75}.givens{margin:.6em 0 1em;padding:.6em .9em;border-inline-start:3px solid #64748b;background:rgba(100,116,139,.08);border-radius:6px}</style>"
            + "<script defer src=\".sumit-math/katex.min.js\"></script><script defer src=\".sumit-math/study-math.js\"></script><!-- sumit-render-end -->";
        html = InsertInHead(html, resources);
        html = EmbedPagePictures(html, Path.GetDirectoryName(page));
        if (html == orig) { AddBookLayout(page); return; }   // nothing new: no write, so OneDrive has nothing to upload
        string temp = page + ".rendering";
        File.WriteAllText(temp, html, new UTF8Encoding(false));
        File.Copy(temp, page, true); File.Delete(temp);
        AddBookLayout(page);
    }

    // Before </head>. A page without that tag gets it after <head>, <html> or the doctype: anything before the doctype
    // puts the browser in quirks mode, where no formula is drawn.
    internal static string InsertInHead(string html, string tags)
    {
        int head = html.LastIndexOf("</head>", StringComparison.OrdinalIgnoreCase);
        if (head >= 0) return html.Insert(head, tags);
        foreach (string start in new[] { @"<head\b[^>]*>", @"<html\b[^>]*>", @"<!doctype[^>]*>" })
        {
            var m = Regex.Match(html, start, RegexOptions.IgnoreCase);
            if (m.Success) return html.Insert(m.Index + m.Length, tags);
        }
        return tags + html;
    }

    static void CopyIfChanged(string from, string to)
    {
        if (File.Exists(to) && File.ReadAllBytes(from).SequenceEqual(File.ReadAllBytes(to))) return;
        File.Copy(from, to, true);
    }
}
