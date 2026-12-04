// Framesmith by generalwrex. Created 2026-12-03.
// Read the LICENSE file before using any of this code.
// Game errors for the Errors tab: BugGrabber/BugSack's saved list, plus any addon that keeps its own
// errors in its saved data (a top-level table with an "errors" list, like Framesmith's FramesmithDB.errors).
// Each error's "Interface/AddOns/X/file.lua:123" becomes a real path and line for the editor.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Framesmith
{
    public class GameError
    {
        public string Source { get; set; }     // which saved data it came from
        public string Addon { get; set; }
        public string Message { get; set; }
        public string Stack { get; set; }
        public int Count { get; set; }
        public DateTime At { get; set; }
        public string File { get; set; }      // full path, if found
        public int Line { get; set; }
        public string Rel { get; set; }       // file inside the addon, as the error says it
        public string Where { get { return Rel == null ? "" : Rel + ":" + Line + (File == null ? " (gone)" : ""); } }
        public string When { get { return At == DateTime.MinValue ? "" : At.ToString("MM-dd HH:mm"); } }
        public string Short { get { var m = (Message ?? "").Replace("\r", " ").Replace("\n", " "); return m.Length > 160 ? m.Substring(0, 160) + "..." : m; } }
    }

    public static class Errors
    {
        static readonly Regex Spot = new Regex(@"Interface[\\/]+AddOns[\\/]+([A-Za-z0-9_!\-\.]+)[\\/]+([^:\]""'\s]+?\.(?:lua|xml))\""?\]?:(\d+)", RegexOptions.IgnoreCase);

        // SavedVariables folders under WTF\Account (account-wide ones)
        public static List<string> SavedFolders(string root)
        {
            var list = new List<string>();
            var acc = Path.Combine(root ?? "", "WTF", "Account");
            if (!Directory.Exists(acc)) return list;
            foreach (var a in Directory.GetDirectories(acc))
            {
                var sv = Path.Combine(a, "SavedVariables");
                if (Directory.Exists(sv)) list.Add(sv);
            }
            return list;
        }

        public static List<GameError> Read(string root, string svFolder)
        {
            var list = new List<GameError>();
            if (svFolder == null || !Directory.Exists(svFolder)) return list;
            foreach (var f in Directory.GetFiles(svFolder, "*.lua"))
            {
                if (f.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)) continue;
                var text = Text.Read(f);
                if (text.IndexOf("errors", StringComparison.Ordinal) < 0) continue;   // most files: skip without parsing
                Dictionary<string, object> top;
                try { top = LuaReader.ReadFile(text); } catch { continue; }
                var source = Path.GetFileNameWithoutExtension(f);
                foreach (var g in top)
                {
                    var t = g.Value as Dictionary<object, object>;
                    if (t == null) continue;
                    object errs;
                    if (!t.TryGetValue("errors", out errs)) continue;
                    var e = errs as Dictionary<object, object>;
                    if (e == null) continue;
                    foreach (var kv in e) { var x = One(kv.Value, source, root); if (x != null) list.Add(x); }
                }
            }
            // the same error from many places/sessions counts once, newest first
            return list.GroupBy(x => x.Message + "|" + x.Source).Select(gr =>
            {
                var a = gr.OrderByDescending(x => x.At).First();
                a.Count = gr.Sum(x => Math.Max(1, x.Count));
                return a;
            }).OrderByDescending(x => x.At).ToList();
        }

        static GameError One(object v, string source, string root)
        {
            var x = new GameError { Source = source, Count = 1 };
            if (v is string) x.Message = (string)v;
            else
            {
                var t = v as Dictionary<object, object>;
                if (t == null) return null;
                x.Message = Str(t, "message", "error", "msg", "err", "text");
                if (x.Message == null) return null;
                var where = Str(t, "where", "label");
                if (where != null) x.Message = "[" + where + "] " + x.Message;
                x.Stack = Str(t, "stack", "trace");
                object c;
                if (t.TryGetValue("counter", out c) || t.TryGetValue("count", out c)) if (c is double) x.Count = (int)(double)c;
                object at;
                if (t.TryGetValue("at", out at) && at is double) x.At = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds((double)at).ToLocalTime();
                else if (t.TryGetValue("time", out at) && at is string) { DateTime d; if (DateTime.TryParse((string)at, out d)) x.At = d; }
            }
            var m = Spot.Match(x.Message + "\n" + (x.Stack ?? ""));
            if (m.Success)
            {
                x.Addon = m.Groups[1].Value;
                int line; int.TryParse(m.Groups[3].Value, out line);
                x.Line = line;
                x.Rel = m.Groups[2].Value.Replace('\\', '/');
                if (root != null)
                {
                    var p = Path.Combine(root, "Interface", "AddOns", m.Groups[1].Value, m.Groups[2].Value.Replace('/', '\\'));
                    x.File = System.IO.File.Exists(p) ? p : null;
                }
            }
            if (x.Addon == null) x.Addon = source == "BugGrabber" || source == "!BugGrabber" ? "?" : source;
            return x;
        }

        static string Str(Dictionary<object, object> t, params string[] keys)
        {
            foreach (var k in keys) { object v; if (t.TryGetValue(k, out v) && v is string) return (string)v; }
            return null;
        }
    }
}
