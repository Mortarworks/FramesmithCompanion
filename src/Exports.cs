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
            foreach (var f in e.Files.Keys) if (!SafeFile.IsMatch(f)) return "the file name \"" + f + "\" isn't allowed";
            return null;
        }

        public static bool MadeByFramesmith(string folder)
        {
            if (!Directory.Exists(folder)) return true;
            var files = Directory.GetFiles(folder);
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
            if (Directory.Exists(dir) && Directory.GetFiles(dir).Length > 0)
            {
                backup = Path.Combine(Path.GetTempPath(), "Framesmith backups", e.Folder + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                Directory.CreateDirectory(backup);
                foreach (var f in Directory.GetFiles(dir)) File.Copy(f, Path.Combine(backup, Path.GetFileName(f)), true);
            }
            Directory.CreateDirectory(dir);
            foreach (var f in e.Files) File.WriteAllText(Path.Combine(dir, f.Key), f.Value.Replace("\r\n", "\n").Replace("\n", "\r\n"), Text.Utf8);
            return "Wrote " + e.Files.Count + " file(s) to " + dir + (backup != null ? " (old files kept in " + backup + ")" : "");
        }
    }

}
