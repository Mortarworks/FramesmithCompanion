// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// Exports saved in game (FramesmithDB.exports) and writing them into Interface\AddOns.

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
    // Exports saved in game
    // ------------------------------------------------------------------
    public class Export
    {
        public string Folder { get; set; }
        public string Kind { get; set; }
        public string Project { get; set; }
        public string Version { get; set; }
        public DateTime At { get; set; }
        public SortedDictionary<string, string> Files = new SortedDictionary<string, string>();
        public static bool Dev;   // Advanced mode's names
        public string What { get { return Kind == "addon" ? (Dev ? "addon" : "Whole addon") : (Dev ? "lua" : ".lua file"); } }
        public string Saved { get { return At == DateTime.MinValue ? "" : At.ToString("yyyy-MM-dd HH:mm"); } }
        public string FileList { get { return string.Join(", ", Files.Keys.ToArray()); } }
    }

    public static class Exports
    {
        static readonly Regex SafeFolder = new Regex(@"^[A-Za-z][A-Za-z0-9_]{0,59}$");
        static readonly Regex SafeFile = new Regex(@"^[A-Za-z][A-Za-z0-9_]{0,59}\.(lua|toc)$");
        // a file in a subfolder: "UI\Showcase.lua", "Core\Init.lua" (each folder a plain name, at most 60 letters)
        static readonly Regex SafeSubFile = new Regex(@"^([A-Za-z_][A-Za-z0-9_]{0,59}\\){1,8}[A-Za-z_][A-Za-z0-9_]{0,59}\.(lua|toc)$");

        public static bool SafePath(string f) { return f != null && (SafeFile.IsMatch(f) || SafeSubFile.IsMatch(f)); }

        // full path of one export file, or null when it would land outside the addon folder
        public static string Inside(string dir, string file)
        {
            if (!SafePath(file)) return null;
            string root, full;
            try { root = Path.GetFullPath(dir).TrimEnd('\\') + "\\"; full = Path.GetFullPath(Path.Combine(dir, file)); }
            catch (Exception) { return null; }
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
        }

        // every file under a folder, as paths relative to it ("UI\Showcase.lua")
        public static List<string> FilesUnder(string dir)
        {
            var root = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
            return Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Select(f => Path.GetFullPath(f).Substring(root.Length)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        }

        // copies a folder with its subfolders; returns how many files
        public static int CopyTree(string from, string to)
        {
            int n = 0;
            foreach (var rel in FilesUnder(from))
            {
                var dest = Path.Combine(to, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.Copy(Path.Combine(from, rel), dest, true);
                n++;
            }
            return n;
        }

        static bool HasFiles(string dir) { return Directory.Exists(dir) && Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length > 0; }

        public static List<Export> Read(string svPath)
        {
            var list = new List<Export>();
            var top = LuaReader.ReadFile(Text.Read(svPath));
            object dbObj;
            if (!top.TryGetValue("FramesmithDB", out dbObj)) return list;
            var db = dbObj as Dictionary<object, object>;
            object exObj;
            if (db == null || !db.TryGetValue("exports", out exObj)) return list;
            var ex = exObj as Dictionary<object, object>;
            if (ex == null) return list;
            foreach (var kv in ex)
            {
                var e = kv.Value as Dictionary<object, object>;
                if (e == null) continue;
                var x = new Export();
                x.Folder = Get(e, "folder") as string ?? kv.Key as string ?? "";
                x.Kind = Get(e, "kind") as string ?? "lua";
                x.Project = Get(e, "project") as string ?? x.Folder;
                x.Version = Get(e, "version") as string ?? "";
                var at = Get(e, "at");
                x.At = at is double ? new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds((double)at).ToLocalTime() : DateTime.MinValue;
                var files = Get(e, "files") as Dictionary<object, object>;
                if (files != null)
                    foreach (var f in files)
                        if (f.Key is string && f.Value is string) x.Files[(string)f.Key] = (string)f.Value;
                list.Add(x);
            }
            list.Sort((a, b) => b.At.CompareTo(a.At));
            return list;
        }

        static object Get(Dictionary<object, object> t, string k) { object v; return t.TryGetValue(k, out v) ? v : null; }

        public static string Check(Export e)
        {
            if (!SafeFolder.IsMatch(e.Folder ?? "")) return "the folder name \"" + e.Folder + "\" isn't a plain name";
            if (e.Files.Count == 0) return "it has no files";
            foreach (var f in e.Files.Keys) if (!SafePath(f)) return "the file name \"" + f + "\" isn't allowed";
            return null;
        }

        public static bool MadeByFramesmith(string folder)
        {
            if (!Directory.Exists(folder)) return true;
            var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
            if (files.Length == 0) return true;
            foreach (var f in files)
            {
                if (!(f.EndsWith(".lua", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".toc", StringComparison.OrdinalIgnoreCase))) return false;
                if (!Text.Read(f).Contains("Made with Framesmith") && !Text.Read(f).Contains("Framesmith design")) return false;
            }
            return true;
        }

        // Writes the files (old ones kept in a backup folder). Returns what it did.
        public static string Write(Export e, string addOns)
        {
            var bad = Check(e);
            if (bad != null) throw new InvalidOperationException("Not written: " + bad + ".");
            if (string.Equals(e.Folder, "Framesmith", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Not written: that's Framesmith's own folder.");
            var dir = Path.Combine(addOns, e.Folder);
            string backup = null;
            var targets = new Dictionary<string, string>();
            foreach (var f in e.Files.Keys)
            {
                var full = Inside(dir, f);
                if (full == null) throw new InvalidOperationException("Not written: \"" + f + "\" would land outside " + dir + ".");
                targets[f] = full;
            }
            if (HasFiles(dir))
            {
                backup = Path.Combine(Path.GetTempPath(), "Framesmith backups", e.Folder + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                Directory.CreateDirectory(backup);
                CopyTree(dir, backup);
            }
            Directory.CreateDirectory(dir);
            foreach (var f in e.Files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(targets[f.Key]));
                File.WriteAllText(targets[f.Key], f.Value.Replace("\r\n", "\n").Replace("\n", "\r\n"), Text.Utf8);
            }
            return "Wrote " + e.Files.Count + " file(s) to " + dir + (backup != null ? " (old files kept in " + backup + ")" : "");
        }
    }

}
