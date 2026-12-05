// Framesmith by generalwrex. Created 2026-12-04.
// Read the LICENSE file before using any of this code.
// Addon Mockery Forever inside the companion: a fake WoW Forever client that runs an addon, plays its
// test scenario and writes a scenes page; or a live page you can click around in.
// It needs Node and a copy of Addon Mockery. The companion uses what's on the PC (node on PATH or in
// Program Files; your own Mockery folder), or downloads both into %APPDATA%\Framesmith Companion:
//   Node: the current v22 zip from nodejs.org, checked against nodejs.org's SHASUMS256.txt
//   Mockery: the newest release zip from GitHub, checked against GitHub's SHA-256 digest
// Downloads only go to those hosts (redirects followed by hand).

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Framesmith
{
    public static class Mock
    {
        public const string MockRepo = "generalwrex/AddonMockeryForever";
        public const string NodeDist = "https://nodejs.org/dist/latest-v22.x/";
        // FRAMESMITH_DATA (tests) puts the downloads somewhere else
        static readonly string Home = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FRAMESMITH_DATA")) ? Environment.GetEnvironmentVariable("FRAMESMITH_DATA") :
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Framesmith Companion");
        static readonly string NodeHome = Path.Combine(Home, "node");
        static readonly string MockHome = Path.Combine(Home, "mockery");
        public static readonly string ScenesDir = Path.Combine(Path.GetTempPath(), "Framesmith Companion", "mock");

        // ------------------------------------------------------------------ finding them
        public static string FindNode()
        {
            foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
                try { var p = Path.Combine(d.Trim(), "node.exe"); if (d.Trim().Length > 0 && File.Exists(p)) return p; } catch { }
            foreach (var p in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
                if (!string.IsNullOrEmpty(p) && File.Exists(Path.Combine(p, "nodejs", "node.exe"))) return Path.Combine(p, "nodejs", "node.exe");
            return Downloaded(NodeHome, "node.exe");
        }

        public static bool IsMockery(string dir) { return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "src", "addonmock.js")); }

        // your own copy (setting), one next to the companion's folder, or the downloaded one
        public static string FindMockery(string mine)
        {
            if (IsMockery(mine)) return mine;
            var exeDir = Path.GetDirectoryName(Updates.ExePath);
            foreach (var up in new[] { "..", Path.Combine("..", "..") })
            {
                try { var d = Path.GetFullPath(Path.Combine(exeDir, up, "AddonMockeryForever")); if (IsMockery(d)) return d; } catch { }
            }
            var docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AddonMockeryForever");
            if (IsMockery(docs)) return docs;
            var got = Downloaded(MockHome, Path.Combine("src", "addonmock.js"));
            return got == null ? null : Path.GetDirectoryName(Path.GetDirectoryName(got));
        }

        // newest folder under root that holds file (at most two levels down)
        static string Downloaded(string root, string file)
        {
            if (!Directory.Exists(root)) return null;
            foreach (var d in Directory.GetDirectories(root).OrderByDescending(x => Directory.GetCreationTimeUtc(x)))
            {
                if (File.Exists(Path.Combine(d, file))) return Path.Combine(d, file);
                foreach (var e in Directory.GetDirectories(d)) if (File.Exists(Path.Combine(e, file))) return Path.Combine(e, file);
            }
            return null;
        }

        public static string NodeVersion(string node)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(node, "--version") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                using (var p = System.Diagnostics.Process.Start(psi)) { var v = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(5000); return v; }
            }
            catch { return null; }
        }

        public static string MockeryVersion(string dir)
        {
            try
            {
                foreach (var f in new[] { Path.Combine(dir, "VERSION"), Path.Combine(dir, "src", "VERSION") })
                    if (File.Exists(f)) return File.ReadAllText(f).Trim();
                foreach (var f in new[] { Path.Combine(dir, "src", "package.json"), Path.Combine(dir, "package.json") })
                    if (File.Exists(f)) { var m = Regex.Match(File.ReadAllText(f), "\"version\"\\s*:\\s*\"([^\"]+)\""); if (m.Success) return m.Groups[1].Value; }
                var marker = Path.Combine(dir, ".framesmith-version");
                if (File.Exists(marker)) return File.ReadAllText(marker).Trim();
            }
            catch { }
            return null;
        }

        // ------------------------------------------------------------------ downloading them
        // GET with redirects followed by hand, only to the given hosts, at most maxBytes
        static byte[] Get(string url, string[] hosts, long maxBytes)
        {
            var u = new Uri(url);
            for (int hop = 0; ; hop++)
            {
                if (hop > 6) throw new InvalidOperationException("too many redirects");
                if (u.Scheme != Uri.UriSchemeHttps || !hosts.Contains(u.Host.ToLowerInvariant())) throw new InvalidOperationException("a download went to " + u.Host + ", which isn't allowed");
                var req = Updates.Request(u.AbsoluteUri);
                req.Timeout = 30000;
                req.ReadWriteTimeout = 120000;
                using (var res = (HttpWebResponse)req.GetResponse())
                {
                    int code = (int)res.StatusCode;
                    if (code >= 300 && code < 400) { u = new Uri(u, res.Headers["Location"]); continue; }
                    if (code != 200) throw new InvalidOperationException(u.Host + " answered " + code);
                    using (var s = res.GetResponseStream())
                    using (var ms = new MemoryStream())
                    {
                        var buf = new byte[81920];
                        int n;
                        while ((n = s.Read(buf, 0, buf.Length)) > 0)
                        {
                            ms.Write(buf, 0, n);
                            if (ms.Length > maxBytes) throw new InvalidOperationException("the download is far too big");
                        }
                        return ms.ToArray();
                    }
                }
            }
        }

        static string Sha256(byte[] b) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }

        // keep: which entries to take (entry name with / separators); null = all
        static void Unzip(byte[] zip, string dest, Func<string, bool> keep = null)
        {
            // the folder name alone can be past the limit (GetFullPath/CreateDirectory throw then)
            try { UnzipTo(zip, dest, keep); }
            catch (PathTooLongException) { throw new InvalidOperationException(TooDeep(dest, dest.Length)); }
        }

        static void UnzipTo(byte[] zip, string dest, Func<string, bool> keep)
        {
            using (var z = new ZipArchive(new MemoryStream(zip)))
            {
                var entries = z.Entries.Where(e => keep == null || keep(e.FullName.Replace('\\', '/'))).ToList();
                // Windows' 260-character path limit: say so up front, with what to do, instead of failing halfway
                var longest = entries.Select(e => e.FullName).OrderByDescending(n => n.Length).FirstOrDefault() ?? "";
                var total = dest.Length + 1 + longest.Length;
                if (total >= 259) throw new InvalidOperationException(TooDeep(dest, total));
                if (Directory.Exists(dest)) Directory.Delete(dest, true);
                Directory.CreateDirectory(dest);
                var full = Path.GetFullPath(dest) + Path.DirectorySeparatorChar;
                foreach (var e in entries)
                {
                    // some zips (PowerShell's) use \ in entry names, folders end with \ or /
                    var name = e.FullName.Replace('\\', '/');
                    string target;
                    try
                    {
                        target = Path.GetFullPath(Path.Combine(dest, name.Replace('/', Path.DirectorySeparatorChar)));
                        if (!target.StartsWith(full, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("the zip has a path outside its folder: " + e.FullName);
                        if (name.EndsWith("/")) { Directory.CreateDirectory(target); continue; }
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        e.ExtractToFile(target, true);
                    }
                    catch (PathTooLongException) { throw new InvalidOperationException(TooDeep(dest, full.Length + name.Length)); }
                }
            }
        }

        static string TooDeep(string dest, int total)
        {
            return "the download folder is too deep for Windows' 260-character path limit (" + total + " characters with the files in the zip): " + dest +
                ". Set the FRAMESMITH_DATA environment variable to a short folder (like C:\\Framesmith) and start the companion again.";
        }

        // Node: SHASUMS256.txt names the win-x64 zip and its hash. Returns node.exe.
        public static string DownloadNode(Action<string> say)
        {
            string[] hosts = { "nodejs.org" };
            say("asking nodejs.org for the current Node 22...");
            var sums = Encoding.ASCII.GetString(Get(NodeDist + "SHASUMS256.txt", hosts, 1 << 20));
            var m = Regex.Match(sums, @"^([0-9a-f]{64})\s+(node-v(\d+\.\d+\.\d+)-win-x64\.zip)\s*$", RegexOptions.Multiline);
            if (!m.Success) throw new InvalidOperationException("nodejs.org's list has no Windows zip");
            say("downloading " + m.Groups[2].Value + " (about 30 MB)...");
            var zip = Get(NodeDist + m.Groups[2].Value, hosts, 120L << 20);
            if (Sha256(zip) != m.Groups[1].Value) throw new InvalidOperationException("Node's download doesn't match nodejs.org's SHA-256, not used");
            var dest = Path.Combine(NodeHome, "v" + m.Groups[3].Value);
            // the mock only runs node.exe; npm's deep node_modules paths are left out (they hit the path limit)
            Unzip(zip, dest, n => Regex.IsMatch(n, @"^[^/]+/(node\.exe|LICENSE)$", RegexOptions.IgnoreCase));
            var node = Downloaded(NodeHome, "node.exe");
            if (node == null) throw new InvalidOperationException("node.exe wasn't in Node's zip");
            say("Node " + m.Groups[3].Value + " is in " + Path.GetDirectoryName(node));
            return node;
        }

        // Mockery: the newest GitHub release's AddonMockeryForever-x.y.z.zip. Returns its folder.
        public static string DownloadMockery(Action<string> say)
        {
            string[] apiHosts = { "api.github.com" };
            string[] dlHosts = { "github.com", "objects.githubusercontent.com", "release-assets.githubusercontent.com", "github-releases.githubusercontent.com" };
            say("asking GitHub for the newest Addon Mockery Forever...");
            var json = Encoding.UTF8.GetString(Get("https://api.github.com/repos/" + MockRepo + "/releases/latest", apiHosts, 4 << 20));
            var o = new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            if (o == null) throw new InvalidOperationException("GitHub's answer wasn't a release");
            var tag = o.ContainsKey("tag_name") ? o["tag_name"] as string : "?";
            var asset = (o["assets"] as object[] ?? new object[0]).OfType<Dictionary<string, object>>()
                .FirstOrDefault(a => Regex.IsMatch(a["name"] as string ?? "", @"^AddonMockeryForever-[\d.]+\.zip$"));
            if (asset == null) throw new InvalidOperationException("the release " + tag + " has no AddonMockeryForever zip");
            var url = asset["browser_download_url"] as string ?? "";
            if (!url.StartsWith("https://github.com/" + MockRepo + "/releases/download/", StringComparison.OrdinalIgnoreCase) &&
                !Regex.IsMatch(url, @"^https://github\.com/[A-Za-z0-9-]+/AddonMockeryForever/releases/download/", RegexOptions.IgnoreCase))
                throw new InvalidOperationException("the download link isn't an Addon Mockery release on github.com");
            var digest = asset.ContainsKey("digest") ? asset["digest"] as string : null;
            say("downloading " + asset["name"] + "...");
            var zip = Get(url, dlHosts, 60L << 20);
            if (digest == null || !digest.StartsWith("sha256:")) throw new InvalidOperationException("GitHub gave no SHA-256 for the zip, not used");
            if (Sha256(zip) != digest.Substring(7).ToLowerInvariant()) throw new InvalidOperationException("the zip doesn't match GitHub's SHA-256, not used");
            var dest = Path.Combine(MockHome, tag);
            Unzip(zip, dest);
            // the copy just unpacked (FindMockery would prefer one the user already has)
            var js = Downloaded(MockHome, Path.Combine("src", "addonmock.js"));
            if (js == null) throw new InvalidOperationException("src\\addonmock.js wasn't in the zip");
            var dir = Path.GetDirectoryName(Path.GetDirectoryName(js));
            try { File.WriteAllText(Path.Combine(dir, ".framesmith-version"), Versions.Clean(tag)); } catch { }
            say("Addon Mockery Forever " + tag + " is in " + dir);
            return dir;
        }

        // ------------------------------------------------------------------ running it
        public static string ScenesPage(string addonDir) { return Path.Combine(ScenesDir, Path.GetFileName(addonDir.TrimEnd('\\')) + "-scenes.html"); }

        public static bool IsTestFolder(string dir) { return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "addonmock.json")); }

        // the addon's own test folder (test\ or tests\ with an addonmock.json), else null (Mockery then
        // uses its addons.json, or its generic fake game)
        public static string OwnTestFolder(string addonDir)
        {
            foreach (var t in new[] { "test", "tests", Path.Combine("tools", "test") })
                if (IsTestFolder(Path.Combine(addonDir, t))) return Path.Combine(addonDir, t);
            return null;
        }

        static string TestArg(string test) { return IsTestFolder(test) ? " --test \"" + test.TrimEnd('\\') + "\"" : ""; }

        public static System.Diagnostics.ProcessStartInfo TestRun(string node, string mockery, string addonDir, string test = null)
        {
            Directory.CreateDirectory(ScenesDir);
            return Start(node, mockery, "\"" + addonDir.TrimEnd('\\') + "\"" + TestArg(test) + " --out \"" + ScenesPage(addonDir) + "\"");
        }

        public static System.Diagnostics.ProcessStartInfo LiveRun(string node, string mockery, string addonDir, int parentPid, string test = null, bool open = true)
        {
            return Start(node, mockery, "\"" + addonDir.TrimEnd('\\') + "\"" + TestArg(test) + " --live" + (open ? " --open" : "") + " --parent " + parentPid);
        }

        // Forever's API docs + Blizzard's UI code (about 27 MB the first time, then only what changed)
        public static System.Diagnostics.ProcessStartInfo UpdateDocs(string node, string mockery)
        {
            return Start(node, mockery, "update-docs");
        }

        public static bool HasDocs(string mockery) { return !string.IsNullOrEmpty(mockery) && Directory.Exists(Path.Combine(mockery, "apidocs")); }

        static System.Diagnostics.ProcessStartInfo Start(string node, string mockery, string args)
        {
            return new System.Diagnostics.ProcessStartInfo(node, "\"" + Path.Combine(mockery, "src", "addonmock.js") + "\" " + args)
            {
                WorkingDirectory = mockery, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            };
        }

        // "problems: 3" -> 3; -1 when the run didn't say
        public static int Problems(string output)
        {
            var m = Regex.Match(output ?? "", @"problems:\s*(\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value) : -1;
        }
    }
}
