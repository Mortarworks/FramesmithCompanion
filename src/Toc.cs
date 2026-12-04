// Framesmith by generalwrex. Created 2026-12-03.
// Read the LICENSE file before using any of this code.
// TOC checks: the game's interface number (from the install's .build.info), files the .toc lists that
// don't exist, .lua files nobody loads, missing fields, forward slashes. Plus bumping ## Version.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Framesmith
{
    public static class Toc
    {
        // "_forever_" -> product wowf; the row's Version 1.60.1.71139 -> interface 16001
        public static string GameInterface(string root)
        {
            try
            {
                if (root == null) return null;
                var info = Path.Combine(Path.GetDirectoryName(root.TrimEnd('\\')), ".build.info");
                if (!File.Exists(info)) return null;
                var lines = File.ReadAllLines(info);
                var head = lines[0].Split('|').Select(h => h.Split('!')[0]).ToList();
                int iv = head.IndexOf("Version"), ip = head.IndexOf("Product");
                var folder = Path.GetFileName(root.TrimEnd('\\')).ToLowerInvariant();
                string want = folder == "_forever_" ? "wowf" : folder == "_retail_" ? "wow" : folder == "_classic_era_" ? "wow_classic_era" : folder == "_anniversary_" ? "wow_anniversary" : null;
                foreach (var l in lines.Skip(1))
                {
                    var c = l.Split('|');
                    if (iv < 0 || iv >= c.Length) continue;
                    if (want != null && ip >= 0 && ip < c.Length && c[ip] != want) continue;
                    return ToInterface(c[iv]);
                }
            }
            catch { }
            return null;
        }

        public static string ToInterface(string version)
        {
            var p = (version ?? "").Split('.');
            int a, b, c;
            if (p.Length < 3 || !int.TryParse(p[0], out a) || !int.TryParse(p[1], out b) || !int.TryParse(p[2], out c)) return null;
            return (a * 10000 + b * 100 + c).ToString(CultureInfo.InvariantCulture);
        }

        public static string TocFile(string addonDir)
        {
            var name = Path.GetFileName(addonDir.TrimEnd('\\'));
            var exact = Path.Combine(addonDir, name + ".toc");
            if (File.Exists(exact)) return exact;
            var any = Directory.Exists(addonDir) ? Directory.GetFiles(addonDir, "*.toc") : new string[0];
            return any.Length > 0 ? any[0] : null;
        }

        public static string Field(string tocPath, string field)
        {
            foreach (var l in File.ReadAllLines(tocPath))
            {
                var m = Regex.Match(l, @"^##\s*" + Regex.Escape(field) + @"\s*:\s*(.*)$", RegexOptions.IgnoreCase);
                if (m.Success) return m.Groups[1].Value.Trim();
            }
            return null;
        }

        // Problems found, one line each ("error: ..." or "warning: ...")
        public static List<string> Check(string addonDir, string gameInterface)
        {
            var issues = new List<string>();
            var name = Path.GetFileName(addonDir.TrimEnd('\\'));
            var toc = TocFile(addonDir);
            if (toc == null) { issues.Add("error: no .toc in " + name + " (the game won't see the addon)"); return issues; }
            if (!string.Equals(Path.GetFileNameWithoutExtension(toc), name, StringComparison.OrdinalIgnoreCase))
                issues.Add("error: " + Path.GetFileName(toc) + " must be named " + name + ".toc");
            var iface = Field(toc, "Interface");
            if (iface == null) issues.Add("error: no ## Interface line");
            else if (gameInterface != null && !iface.Split(',').Select(x => x.Trim()).Contains(gameInterface))
                issues.Add("warning: ## Interface " + iface + " but the game is " + gameInterface + " (shows as out of date)");
            if (Field(toc, "Title") == null) issues.Add("warning: no ## Title");
            if (Field(toc, "Version") == null) issues.Add("warning: no ## Version");

            var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int n = 0;
            foreach (var raw in File.ReadAllLines(toc))
            {
                n++;
                var l = raw.Trim();
                if (l.Length == 0 || l.StartsWith("#")) continue;
                if (l.Contains("/")) issues.Add("warning: line " + n + " uses / (use \\ in .toc paths): " + l);
                var rel = l.Replace('/', '\\');
                listed.Add(rel);
                if (!File.Exists(Path.Combine(addonDir, rel))) issues.Add("error: line " + n + " lists " + l + ", which doesn't exist");
            }
            foreach (var f in Directory.GetFiles(addonDir, "*.lua", SearchOption.AllDirectories))
            {
                var rel = f.Substring(addonDir.TrimEnd('\\').Length + 1);
                if (DevOnly(rel) || rel.ToLowerInvariant().StartsWith("libs\\")) continue;
                if (!listed.Contains(rel) && !XmlLoads(addonDir, rel)) issues.Add("warning: " + rel + " isn't in the .toc (never loads)");
            }
            return issues;
        }

        // dev-only files that never ship: test/tools folders, node_modules, Framesmith's Design/Inbox files
        public static bool DevOnly(string rel)
        {
            var low = "\\" + rel.ToLowerInvariant();
            return low.Contains("\\node_modules\\") || low.StartsWith("\\tests\\") || low.StartsWith("\\test\\") || low.StartsWith("\\tools\\") ||
                   low == "\\design.lua" || low == "\\inbox.lua";
        }

        // a file an .xml the addon loads pulls in (<Script file="..."/> / <Include file="..."/>)
        static bool XmlLoads(string addonDir, string rel)
        {
            foreach (var x in Directory.GetFiles(addonDir, "*.xml", SearchOption.AllDirectories))
            {
                var text = File.ReadAllText(x);
                // relative first: GetDirectoryName on the full path can expand 8.3 short names and change its length
                var relX = x.Substring(addonDir.TrimEnd('\\').Length + 1);
                var baseDir = Path.GetDirectoryName(relX) ?? "";
                foreach (Match m in Regex.Matches(text, "file\\s*=\\s*\"([^\"]+)\""))
                    if (string.Equals(Path.Combine(baseDir, m.Groups[1].Value.Replace('/', '\\')), rel, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // 1.2.3 -> 1.2.4 in ## Version. Returns the new version, or null if there's none to bump.
        public static string BumpVersion(string tocPath)
        {
            var lines = File.ReadAllLines(tocPath).ToList();
            for (int i = 0; i < lines.Count; i++)
            {
                var m = Regex.Match(lines[i], @"^(##\s*Version\s*:\s*)(\d+)\.(\d+)\.(\d+)(.*)$", RegexOptions.IgnoreCase);
                if (!m.Success) continue;
                var v = m.Groups[2].Value + "." + m.Groups[3].Value + "." + (int.Parse(m.Groups[4].Value) + 1);
                lines[i] = m.Groups[1].Value + v + m.Groups[5].Value;
                File.WriteAllText(tocPath, string.Join("\r\n", lines.ToArray()) + "\r\n", Text.Utf8);
                return v;
            }
            return null;
        }
    }

    // Lua block check without a Lua: every function/if/do needs an end, repeat needs until, and
    // ( [ { need their closers. Strings and comments are skipped. Catches the usual "missing end".
    public static class Lint
    {
        public static List<string> Check(string path)
        {
            var issues = new List<string>();
            var s = Text.Read(path);
            var name = Path.GetFileName(path);
            var stack = new Stack<KeyValuePair<string, int>>();
            int line = 1, i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '\n') { line++; i++; continue; }
                if (c == '-' && i + 1 < s.Length && s[i + 1] == '-')
                {
                    i += 2;
                    int lvl = LongOpen(s, i);
                    if (lvl >= 0) { i = SkipLong(s, i, lvl, ref line); continue; }
                    while (i < s.Length && s[i] != '\n') i++;
                    continue;
                }
                if (c == '[') { int lvl = LongOpen(s, i); if (lvl >= 0) { i = SkipLong(s, i, lvl, ref line); continue; } }
                if (c == '"' || c == '\'')
                {
                    i++;
                    while (i < s.Length && s[i] != c) { if (s[i] == '\\') i++; else if (s[i] == '\n') { issues.Add(name + ":" + line + ": unfinished string"); line++; break; } i++; }
                    i++;
                    continue;
                }
                if (char.IsLetter(c) || c == '_')
                {
                    int st = i;
                    while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_')) i++;
                    var w = s.Substring(st, i - st);
                    if (st > 0 && (s[st - 1] == '.' || s[st - 1] == ':')) continue;   // t.end, obj:do -> field names
                    if (w == "function" || w == "if" || w == "do" || w == "repeat") stack.Push(new KeyValuePair<string, int>(w, line));
                    else if (w == "end" || w == "until")
                    {
                        if (stack.Count == 0 || IsBracket(stack.Peek().Key)) { issues.Add(name + ":" + line + ": '" + w + "' with nothing open"); continue; }
                        var top = stack.Pop();
                        if (w == "until" && top.Key != "repeat") issues.Add(name + ":" + line + ": 'until' closes '" + top.Key + "' from line " + top.Value);
                        if (w == "end" && top.Key == "repeat") issues.Add(name + ":" + line + ": 'end' closes 'repeat' from line " + top.Value + " (needs until)");
                    }
                    continue;
                }
                if (c == '(' || c == '[' || c == '{') stack.Push(new KeyValuePair<string, int>(c.ToString(), line));
                else if (c == ')' || c == ']' || c == '}')
                {
                    var want = c == ')' ? "(" : c == ']' ? "[" : "{";
                    if (stack.Count == 0) issues.Add(name + ":" + line + ": '" + c + "' with nothing open");
                    else if (stack.Peek().Key != want) { var t = stack.Pop(); issues.Add(name + ":" + line + ": '" + c + "' but '" + t.Key + "' from line " + t.Value + " is still open"); }
                    else stack.Pop();
                }
                i++;
                if (issues.Count > 20) break;
            }
            foreach (var o in stack.Reverse())
                issues.Add(name + ":" + o.Value + ": '" + o.Key + "' is never closed" + (IsBracket(o.Key) ? "" : " (missing " + (o.Key == "repeat" ? "until" : "end") + ")"));
            return issues;
        }

        static bool IsBracket(string k) { return k == "(" || k == "[" || k == "{"; }

        // [[ or [==[ at i: returns the level, else -1
        static int LongOpen(string s, int i)
        {
            if (i >= s.Length || s[i] != '[') return -1;
            int j = i + 1, lvl = 0;
            while (j < s.Length && s[j] == '=') { lvl++; j++; }
            return j < s.Length && s[j] == '[' ? lvl : -1;
        }

        static int SkipLong(string s, int i, int lvl, ref int line)
        {
            var close = "]" + new string('=', lvl) + "]";
            int end = s.IndexOf(close, i + lvl + 2, StringComparison.Ordinal);
            int stop = end < 0 ? s.Length : end + close.Length;
            for (int k = i; k < stop; k++) if (s[k] == '\n') line++;
            return stop;
        }
    }
}
