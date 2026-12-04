// Framesmith by generalwrex. Created 2026-12-03.
// Read the LICENSE file before using any of this code.
// Advanced mode's tools: release zips, PNG -> TGA textures, new addon from a template, git commits on
// build (repo kept outside the game folder), and the backups the companion makes before writing.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace Framesmith
{
    // ------------------------------------------------------------------
    // Release zip: <Folder>\... inside, dev files left out (.git, tests, .pkgmeta "ignore:" entries)
    // ------------------------------------------------------------------
    public static class Packager
    {
        static readonly string[] AlwaysSkip = { ".git", ".github", ".gitignore", ".gitattributes", ".pkgmeta", ".vscode", ".idea", "tests", "test", "Design.lua", "Inbox.lua" };

        public static string Zip(string addonDir, string outDir)
        {
            var name = Path.GetFileName(addonDir.TrimEnd('\\'));
            var toc = Toc.TocFile(addonDir);
            var version = toc != null ? Toc.Field(toc, "Version") : null;
            var skip = new List<string>(AlwaysSkip);
            var pkg = Path.Combine(addonDir, ".pkgmeta");
            if (File.Exists(pkg))
            {
                bool inIgnore = false;
                foreach (var l in File.ReadAllLines(pkg))
                {
                    if (Regex.IsMatch(l, @"^ignore\s*:")) { inIgnore = true; continue; }
                    if (inIgnore && Regex.IsMatch(l, @"^\S")) inIgnore = false;
                    var m = Regex.Match(l, @"^\s+-\s*(.+?)\s*$");
                    if (inIgnore && m.Success) skip.Add(m.Groups[1].Value.Trim('"', '\'').Replace('/', '\\').TrimEnd('\\'));
                }
            }
            Directory.CreateDirectory(outDir);
            var zip = Path.Combine(outDir, name + (string.IsNullOrEmpty(version) ? "" : "-" + version) + ".zip");
            if (File.Exists(zip)) File.Delete(zip);
            int n = 0;
            using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
                foreach (var f in Directory.GetFiles(addonDir, "*", SearchOption.AllDirectories))
                {
                    var rel = f.Substring(addonDir.TrimEnd('\\').Length + 1);
                    if (Skipped(rel, skip) || f.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)) continue;
                    z.CreateEntryFromFile(f, name + "/" + rel.Replace('\\', '/'), CompressionLevel.Optimal);
                    n++;
                }
            return zip + " (" + n + " files)";
        }

        static bool Skipped(string rel, List<string> skip)
        {
            foreach (var s in skip)
                if (string.Equals(rel, s, StringComparison.OrdinalIgnoreCase) || rel.StartsWith(s + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }

    // ------------------------------------------------------------------
    // PNG/JPG -> 32-bit TGA (what the game loads), power-of-two size
    // ------------------------------------------------------------------
    public static class Tga
    {
        public static int PowerOfTwo(int n) { int p = 1; while (p < n && p < 1024) p <<= 1; return p; }

        public static string Convert(string image, string outPath, int size)
        {
            using (var src = new Bitmap(image))
            {
                int w = size > 0 ? size : PowerOfTwo(src.Width), h = size > 0 ? size : PowerOfTwo(src.Height);
                using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.Clear(Color.Transparent);
                        g.DrawImage(src, 0, 0, w, h);
                    }
                    var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    var px = new byte[w * h * 4];
                    System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
                    bmp.UnlockBits(data);
                    Directory.CreateDirectory(Path.GetDirectoryName(outPath));
                    using (var f = new BinaryWriter(File.Create(outPath)))
                    {
                        f.Write(new byte[] { 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
                        f.Write((short)w); f.Write((short)h);
                        f.Write((byte)32); f.Write((byte)0x28);   // 32 bits, 8 alpha bits, top-left origin
                        f.Write(px);                              // BGRA already
                    }
                    return outPath + " (" + w + "x" + h + ")";
                }
            }
        }
    }

    // ------------------------------------------------------------------
    // New addon from a template
    // ------------------------------------------------------------------
    public static class Templates
    {
        static readonly Regex SafeName = new Regex(@"^[A-Za-z][A-Za-z0-9_]{1,40}$");

        public static string NewAddon(string addOns, string name, string iface, string author)
        {
            if (!SafeName.IsMatch(name ?? "")) throw new InvalidOperationException("Use a plain name: letters, digits and _, starting with a letter.");
            var dir = Path.Combine(addOns, name);
            if (Directory.Exists(dir)) throw new InvalidOperationException(name + " already exists.");
            Directory.CreateDirectory(dir);
            var day = DateTime.Now.ToString("yyyy-MM-dd");
            File.WriteAllText(Path.Combine(dir, name + ".toc"),
                "## Interface: " + (iface ?? "16001") + "\r\n## Title: " + name + "\r\n## Notes: \r\n## Author: " + (author ?? "") + "\r\n## Version: 0.1.0\r\n## SavedVariables: " + name + "DB\r\n\r\n" + name + ".lua\r\n", Text.Utf8);
            File.WriteAllText(Path.Combine(dir, name + ".lua"),
                "-- " + name + ". Created " + day + ".\r\n" +
                "local ADDON, ns = ...\r\n\r\n" +
                "local f = CreateFrame(\"Frame\")\r\n" +
                "f:RegisterEvent(\"ADDON_LOADED\")\r\n" +
                "f:SetScript(\"OnEvent\", function(self, event, name)\r\n" +
                "  if name ~= ADDON then return end\r\n" +
                "  " + name + "DB = " + name + "DB or {}\r\n" +
                "  ns.db = " + name + "DB\r\n" +
                "  self:UnregisterEvent(\"ADDON_LOADED\")\r\n" +
                "end)\r\n\r\n" +
                "SLASH_" + name.ToUpperInvariant() + "1 = \"/" + name.ToLowerInvariant() + "\"\r\n" +
                "SlashCmdList." + name.ToUpperInvariant() + " = function(msg)\r\n" +
                "  print(\"|cffffd100" + name + "|r: hello! (\" .. (msg or \"\") .. \")\")\r\n" +
                "end\r\n", Text.Utf8);
            return dir;
        }
    }

    // ------------------------------------------------------------------
    // Git: commit an addon on build. The repo data lives outside the game folder
    // (%APPDATA%\Framesmith Companion\repos\<Folder>.git): the Battle.net app trips over git's read-only files.
    // ------------------------------------------------------------------
    public static class GitTool
    {
        public static string Exe()
        {
            foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
                try { var p = Path.Combine(d.Trim(), "git.exe"); if (File.Exists(p)) return p; } catch { }
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (var p in new[] { @"C:\Program Files\Git\cmd\git.exe", @"C:\Program Files (x86)\Git\cmd\git.exe", Path.Combine(local, @"Programs\Git\cmd\git.exe") })
                if (File.Exists(p)) return p;
            return null;
        }

        static string Run(string git, string dir, string args)
        {
            var psi = new System.Diagnostics.ProcessStartInfo(git, args)
            { WorkingDirectory = dir, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            using (var p = System.Diagnostics.Process.Start(psi))
            {
                var o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit(30000);
                if (p.ExitCode != 0 && !o.Contains("nothing to commit")) throw new InvalidOperationException("git " + args.Split(' ')[0] + ": " + o.Trim());
                return o;
            }
        }

        public static string Commit(string addonDir, string message)
        {
            var git = Exe();
            if (git == null) throw new InvalidOperationException("git isn't installed: get it from " + Deps.GitUrl + " (About lists everything the companion uses)");
            var name = Path.GetFileName(addonDir.TrimEnd('\\'));
            if (!File.Exists(Path.Combine(addonDir, ".git")) && !Directory.Exists(Path.Combine(addonDir, ".git")))
            {
                var repos = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Framesmith Companion", "repos");
                Directory.CreateDirectory(repos);
                Run(git, addonDir, "init --separate-git-dir \"" + Path.Combine(repos, name + ".git") + "\"");
            }
            Run(git, addonDir, "add -A");
            // a PC where git has no name yet: commit as the companion instead of failing
            string who = "";
            try { if (Run(git, addonDir, "config user.email").Trim().Length == 0) who = "-c user.name=\"Framesmith Companion\" -c user.email=companion@localhost "; }
            catch { who = "-c user.name=\"Framesmith Companion\" -c user.email=companion@localhost "; }
            var o = Run(git, addonDir, who + "commit -m \"" + message.Replace("\"", "'") + "\"");
            if (o.Contains("nothing to commit")) return "git: nothing changed";
            var m = Regex.Match(o, @"\[[^\]]* ([0-9a-f]{7,})\]");
            return "git: committed " + (m.Success ? m.Groups[1].Value : "") + " in " + name;
        }
    }

    // ------------------------------------------------------------------
    // Backups (made by Exports.Write in %TEMP%\Framesmith backups\<Folder>-yyyyMMdd-HHmmss)
    // ------------------------------------------------------------------
    public class Backup
    {
        public string Path { get; set; }
        public string Folder { get; set; }
        public DateTime At { get; set; }
        public string When { get { return At.ToString("yyyy-MM-dd HH:mm:ss"); } }
        public string FileList { get { try { return string.Join(", ", Directory.GetFiles(Path).Select(System.IO.Path.GetFileName).ToArray()); } catch { return ""; } } }
    }

    public static class Backups
    {
        public static readonly string Root = Path.Combine(Path.GetTempPath(), "Framesmith backups");

        public static List<Backup> All()
        {
            var list = new List<Backup>();
            if (!Directory.Exists(Root)) return list;
            foreach (var d in Directory.GetDirectories(Root))
            {
                var m = Regex.Match(Path.GetFileName(d), @"^(.+)-(\d{8}-\d{6})$");
                if (!m.Success) continue;
                DateTime at;
                DateTime.TryParseExact(m.Groups[2].Value, "yyyyMMdd-HHmmss", null, System.Globalization.DateTimeStyles.None, out at);
                list.Add(new Backup { Path = d, Folder = m.Groups[1].Value, At = at });
            }
            list.Sort((a, b) => b.At.CompareTo(a.At));
            return list;
        }

        // puts a backup's files back (what's there now gets its own backup first)
        public static string Restore(Backup b, string addOns)
        {
            var dir = Path.Combine(addOns, b.Folder);
            if (Directory.Exists(dir) && Directory.GetFiles(dir).Length > 0)
            {
                var now = Path.Combine(Root, b.Folder + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                Directory.CreateDirectory(now);
                foreach (var f in Directory.GetFiles(dir)) File.Copy(f, Path.Combine(now, Path.GetFileName(f)), true);
            }
            Directory.CreateDirectory(dir);
            int n = 0;
            foreach (var f in Directory.GetFiles(b.Path)) { File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), true); n++; }
            return "Restored " + n + " file(s) to " + dir + " from " + b.When;
        }
    }
}
