// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// Versions and updates from GitHub releases (check, download, verify, swap).

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Framesmith
{
    // ------------------------------------------------------------------
    // Versions and updates (GitHub releases)
    // ------------------------------------------------------------------
    public static class Versions
    {
        // "v1.2.3-beta" -> 1.2.3 with "beta" as the pre-release part
        static void Split(string v, out int[] nums, out string pre)
        {
            v = (v ?? "").Trim();
            if (v.StartsWith("v") || v.StartsWith("V")) v = v.Substring(1);
            pre = "";
            int dash = v.IndexOfAny(new[] { '-', '+', ' ' });
            if (dash >= 0) { pre = v.Substring(dash + 1); v = v.Substring(0, dash); }
            var parts = v.Split('.');
            nums = new int[Math.Max(3, parts.Length)];
            for (int i = 0; i < parts.Length; i++)
            {
                int n;
                var m = Regex.Match(parts[i], @"^\d+");
                nums[i] = m.Success && int.TryParse(m.Value, NumberStyles.None, CultureInfo.InvariantCulture, out n) ? n : 0;
            }
        }

        public static int Compare(string a, string b)
        {
            int[] x, y; string px, py;
            Split(a, out x, out px);
            Split(b, out y, out py);
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                int p = i < x.Length ? x[i] : 0, q = i < y.Length ? y[i] : 0;
                if (p != q) return p < q ? -1 : 1;
            }
            if (px == py) return 0;
            if (px == "") return 1;   // 1.2.0 is newer than 1.2.0-beta
            if (py == "") return -1;
            return Math.Sign(string.CompareOrdinal(px, py));
        }

        public static bool Valid(string v) { return !string.IsNullOrEmpty(v) && Regex.IsMatch(v.Trim(), @"^[vV]?\d+(\.\d+)*"); }

        public static string Clean(string v)
        {
            v = (v ?? "").Trim();
            return v.StartsWith("v") || v.StartsWith("V") ? v.Substring(1) : v;
        }
    }

    public class Release
    {
        public string Tag, Version, Page, Published, AssetName, AssetUrl, AssetDigest;
        public string RepoPath;   // "Owner/Framesmith" from the release page (the repository may have moved)
        public long AssetSize;
        public bool HasCompanion { get { return !string.IsNullOrEmpty(AssetUrl); } }
    }

    public static class Updates
    {
        // Where releases come from: the addon's repository (to know when Framesmith itself is newer)
        // and the companion's own repository (its exe is downloaded from there).
        public const string Owner = "Mortarworks";
        public const string AddonRepo = Owner + "/Framesmith";
        public const string Repo = Owner + "/FramesmithCompanion";
        public const string GitHubPage = "https://github.com/" + Repo + "/releases";
        public const string AddonPage = "https://github.com/" + AddonRepo;
        public static string ApiFor(string repo) { return "https://api.github.com/repos/" + repo + "/releases/latest"; }
        public const string CurseForge = "https://www.curseforge.com/wow/addons/framesmith";
        public const string UserAgent = "Framesmith-Companion";
        public const string AssetName = "Framesmith-Companion.exe";
        // The asset link must be on github.com; its download may hop to these GitHub hosts
        static readonly string[] DownloadHosts = { "github.com", "objects.githubusercontent.com", "release-assets.githubusercontent.com", "github-releases.githubusercontent.com" };

        public static string ExePath { get { return System.Reflection.Assembly.GetExecutingAssembly().Location; } }

        public static Release Parse(string json)
        {
            var ser = new System.Web.Script.Serialization.JavaScriptSerializer();
            var o = ser.DeserializeObject(json) as Dictionary<string, object>;
            if (o == null) throw new FormatException("Not a release");
            var r = new Release();
            r.Tag = Str(o, "tag_name");
            if (!Versions.Valid(r.Tag)) throw new FormatException("The release has no version tag");
            r.Version = Versions.Clean(r.Tag);
            r.Page = Str(o, "html_url");
            r.Published = Str(o, "published_at");
            var pm = Regex.Match(r.Page ?? "", @"^https://github\.com/([A-Za-z0-9-]+/[A-Za-z0-9._-]+)/releases/", RegexOptions.IgnoreCase);
            r.RepoPath = pm.Success ? pm.Groups[1].Value : Repo;
            var assets = Get(o, "assets") as object[];
            if (assets != null)
            {
                Dictionary<string, object> best = null;
                foreach (var a in assets.OfType<Dictionary<string, object>>())
                {
                    var name = Str(a, "name") ?? "";
                    if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || name.IndexOf("Companion", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (best == null || string.Equals(name, AssetName, StringComparison.OrdinalIgnoreCase)) best = a;
                }
                if (best != null)
                {
                    r.AssetName = Str(best, "name");
                    r.AssetUrl = Str(best, "browser_download_url");
                    r.AssetDigest = Str(best, "digest");
                    var size = Get(best, "size");
                    r.AssetSize = size == null ? 0 : Convert.ToInt64(size, CultureInfo.InvariantCulture);
                }
            }
            return r;
        }

        static object Get(Dictionary<string, object> t, string k) { object v; return t.TryGetValue(k, out v) ? v : null; }
        static string Str(Dictionary<string, object> t, string k) { return Get(t, k) as string; }

        internal static HttpWebRequest Request(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = UserAgent;
            req.Timeout = 20000;
            req.ReadWriteTimeout = 60000;
            req.AllowAutoRedirect = false;
            req.Proxy = WebRequest.DefaultWebProxy;
            return req;
        }

        // The newest release, or null with a short reason ("no releases yet", offline...)
        public static Release Fetch(string repo, out string why)
        {
            why = null;
            // tests: FRAMESMITH_TEST_RELEASE (the companion's) / FRAMESMITH_TEST_ADDON_RELEASE (the addon's;
            // falls back to the other) = a release .json file used instead of asking GitHub
            var fake = Environment.GetEnvironmentVariable(repo == AddonRepo ? "FRAMESMITH_TEST_ADDON_RELEASE" : "FRAMESMITH_TEST_RELEASE");
            if (string.IsNullOrEmpty(fake)) fake = Environment.GetEnvironmentVariable("FRAMESMITH_TEST_RELEASE");
            if (!string.IsNullOrEmpty(fake))
            {
                try { return Parse(Text.Read(fake)); }
                catch (Exception ex) { why = "Test release: " + ex.Message; return null; }
            }
            try
            {
                var req = Request(ApiFor(repo));
                req.Accept = "application/vnd.github+json";
                req.AllowAutoRedirect = true;
                using (var res = (HttpWebResponse)req.GetResponse())
                using (var rd = new StreamReader(res.GetResponseStream(), Encoding.UTF8))
                    return Parse(rd.ReadToEnd());
            }
            catch (WebException ex)
            {
                var res = ex.Response as HttpWebResponse;
                if (res == null) why = "Couldn't reach GitHub (offline?).";
                else if (res.StatusCode == HttpStatusCode.NotFound) why = "No releases yet.";
                else if ((int)res.StatusCode == 403 || (int)res.StatusCode == 429) why = "GitHub says to wait a bit before asking again.";
                else why = "GitHub answered " + (int)res.StatusCode + ".";
            }
            catch (Exception ex) { why = "Couldn't read GitHub's answer: " + ex.Message; }
            return null;
        }

        public static bool HostOk(Uri u)
        {
            return u.Scheme == Uri.UriSchemeHttps && u.IsDefaultPort && DownloadHosts.Contains(u.Host.ToLowerInvariant());
        }

        // The link GitHub gives must be a companion release download on github.com: this repository,
        // or where GitHub says it moved to (repoPath from the release page; GitHub redirects the API
        // when a repository changes owner). Same repository name only.
        public static bool AssetUrlOk(string url, string repoPath = null)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return false;
            if (u.Scheme != Uri.UriSchemeHttps || !u.IsDefaultPort || u.Host.ToLowerInvariant() != "github.com") return false;
            var name = Repo.Substring(Repo.IndexOf('/'));
            if (repoPath != null && !repoPath.EndsWith(name, StringComparison.OrdinalIgnoreCase)) repoPath = null;
            foreach (var repo in new[] { Repo, repoPath })
                if (!string.IsNullOrEmpty(repo) && u.AbsolutePath.StartsWith("/" + repo + "/releases/download/", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static string AddonVersion(string addOns)
        {
            try
            {
                var toc = Path.Combine(addOns ?? "", "Framesmith", "Framesmith.toc");
                if (!File.Exists(toc)) return null;
                foreach (var line in File.ReadAllLines(toc))
                {
                    var m = Regex.Match(line, @"^##\s*Version\s*:\s*(\S+)");
                    if (m.Success) return m.Groups[1].Value;
                }
            }
            catch { }
            return null;
        }

        // Downloads the companion from the release next to the running exe and checks it. Returns the file.
        public static string Download(Release r, string exe)
        {
            if (!r.HasCompanion) throw new InvalidOperationException("This release has no companion download.");
            if (!AssetUrlOk(r.AssetUrl, r.RepoPath)) throw new InvalidOperationException("The download link isn't a Framesmith release on github.com.");
            var dest = exe + ".new";
            var url = new Uri(r.AssetUrl);
            for (int hop = 0; ; hop++)
            {
                if (hop > 5) throw new InvalidOperationException("Too many redirects.");
                if (!HostOk(url)) throw new InvalidOperationException("The download went to " + url.Host + ", not GitHub.");
                var req = Request(url.AbsoluteUri);
                req.Accept = "application/octet-stream";
                using (var res = (HttpWebResponse)req.GetResponse())
                {
                    int code = (int)res.StatusCode;
                    if (code >= 300 && code < 400)
                    {
                        var loc = res.Headers["Location"];
                        if (string.IsNullOrEmpty(loc)) throw new InvalidOperationException("A redirect with nowhere to go.");
                        url = new Uri(url, loc);
                        continue;
                    }
                    if (code != 200) throw new InvalidOperationException("The download answered " + code + ".");
                    using (var s = res.GetResponseStream())
                    using (var f = File.Create(dest))
                    {
                        var buf = new byte[81920];
                        long total = 0;
                        int n;
                        while ((n = s.Read(buf, 0, buf.Length)) > 0)
                        {
                            total += n;
                            if (total > 50L * 1024 * 1024) throw new InvalidOperationException("The download is far too big.");
                            f.Write(buf, 0, n);
                        }
                    }
                    break;
                }
            }
            var bad = Verify(dest, r);
            if (bad != null) { try { File.Delete(dest); } catch { } throw new InvalidOperationException("The download didn't check out: " + bad); }
            return dest;
        }

        // null when the file looks right: a Windows program, the size and SHA-256 GitHub lists, and it
        // says the release's version when asked (--version)
        public static string Verify(string file, Release r)
        {
            var bytes = File.ReadAllBytes(file);
            if (bytes.Length < 2 || bytes[0] != 'M' || bytes[1] != 'Z') return "not a Windows program";
            if (r.AssetSize > 0 && bytes.Length != r.AssetSize) return "size " + bytes.Length + ", expected " + r.AssetSize;
            if (!string.IsNullOrEmpty(r.AssetDigest) && r.AssetDigest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
            {
                using (var sha = SHA256.Create())
                {
                    var hex = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                    if (hex != r.AssetDigest.Substring(7).ToLowerInvariant()) return "SHA-256 doesn't match";
                }
            }
            var said = AskVersion(file);
            if (said == null) return "it didn't answer --version";
            if (Versions.Compare(said, r.Version) != 0) return "it says it's " + said + ", the release is " + r.Version;
            return null;
        }

        public static string AskVersion(string exe)
        {
            var report = Path.Combine(Path.GetTempPath(), "framesmith-companion-version-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(exe, "--version --report \"" + report + "\"") { UseShellExecute = false, CreateNoWindow = true };
                using (var p = System.Diagnostics.Process.Start(psi))
                {
                    if (!p.WaitForExit(20000)) { try { p.Kill(); } catch { } return null; }
                    if (p.ExitCode != 0 || !File.Exists(report)) return null;
                }
                return File.ReadAllText(report).Trim();
            }
            catch { return null; }
            finally { try { File.Delete(report); } catch { } }
        }

        // Swaps the new exe in. The running one can't be deleted but can be renamed, so it becomes .old.
        public static void Install(string newFile, string exe)
        {
            var old = exe + ".old";
            if (File.Exists(old))
            {
                try { File.Delete(old); }
                catch { old = exe + "." + DateTime.Now.ToString("yyyyMMddHHmmss") + ".old"; }
            }
            File.Move(exe, old);
            try { File.Move(newFile, exe); }
            catch { File.Move(old, exe); throw; }
        }

        // Deletes .old copies left by an update (and a half-done .new). Returns how many went.
        public static int Cleanup(string exe)
        {
            int n = 0;
            var dir = Path.GetDirectoryName(exe);
            var name = Path.GetFileName(exe);
            foreach (var f in Directory.GetFiles(dir, name + "*.old").Concat(Directory.GetFiles(dir, name + ".new")))
            {
                try { File.Delete(f); n++; } catch { }
            }
            return n;
        }
    }

}
