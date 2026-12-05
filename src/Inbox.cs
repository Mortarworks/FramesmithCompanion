// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// Sends designs changed outside the game to Framesmith (its Inbox.lua, read at /reload).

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
    // Sending changed designs to Framesmith (its Inbox.lua, read by the game at load)
    // ------------------------------------------------------------------
    public static class Inbox
    {
        public class Entry { public string Folder, File, Text; public long At; }

        public static bool IsDesign(string text) { return text.Contains("Framesmith design") || text.Contains("format = \"Framesmith\""); }

        public static string PathFor(string addOns) { return System.IO.Path.Combine(addOns, "Framesmith", "Inbox.lua"); }

        // Entries already in the inbox (the companion keeps one per addon: the newest)
        public static List<Entry> Load(string addOns)
        {
            var list = new List<Entry>();
            var path = PathFor(addOns);
            if (!System.IO.File.Exists(path)) return list;
            try
            {
                var top = LuaReader.ReadFile(Text.Read(path));
                object o;
                if (!top.TryGetValue("FramesmithInbox", out o)) return list;
                var t = o as Dictionary<object, object>;
                if (t == null) return list;
                foreach (var kv in t.OrderBy(k => k.Key is double ? (double)k.Key : 0))
                {
                    var e = kv.Value as Dictionary<object, object>;
                    if (e == null) continue;
                    object f, fi, tx, at;
                    e.TryGetValue("folder", out f); e.TryGetValue("file", out fi); e.TryGetValue("text", out tx); e.TryGetValue("at", out at);
                    if (f is string && tx is string)
                        list.Add(new Entry { Folder = (string)f, File = fi as string ?? "Design.lua", Text = (string)tx, At = at is double ? (long)(double)at : 0 });
                }
            }
            catch { }
            return list;
        }

        public static string Send(string addOns, string folder)
        {
            var design = System.IO.Path.Combine(addOns, folder, "Design.lua");
            if (!System.IO.File.Exists(design)) throw new InvalidOperationException(folder + " has no Design.lua");
            var text = Text.Read(design);
            if (!IsDesign(text)) throw new InvalidOperationException(folder + "\\Design.lua isn't a Framesmith design");
            if (!Directory.Exists(System.IO.Path.Combine(addOns, "Framesmith"))) throw new InvalidOperationException("Framesmith isn't in that AddOns folder");
            var list = Load(addOns).Where(e => e.Folder != folder).ToList();
            list.Add(new Entry { Folder = folder, File = "Design.lua", Text = text, At = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds });
            Write(addOns, list, Link.Load(addOns));
            return "Sent " + folder + " to Framesmith. /reload in game to load it in.";
        }

        // The whole Inbox.lua: the designs, then the link block (Link.cs)
        public static void Write(string addOns, List<Entry> list, LinkState link)
        {
            var sb = new StringBuilder();
            sb.Append("-- Framesmith by generalwrex. Created 2026-12-02.\n");
            sb.Append("-- Read the LICENSE file before using any of this code.\n");
            sb.Append("-- Written by Framesmith Companion: designs you changed outside the game. Framesmith asks about\n");
            sb.Append("-- each one after /reload. The designs are text here; Framesmith reads them, nothing in them runs.\n");
            sb.Append("FramesmithInbox = {\n");
            foreach (var e in list)
                sb.Append("  { folder = " + Text.Quote(e.Folder) + ", file = " + Text.Quote(e.File) + ", at = " + e.At + ",\n    text = " + Text.Quote(e.Text) + " },\n");
            sb.Append("}\n");
            if (link != null) sb.Append("-- The companion's half of the link (messages for Framesmith, its version). Read as data.\n").Append(Link.Render(link));
            System.IO.File.WriteAllText(PathFor(addOns), sb.ToString(), Text.Utf8);
        }
    }

}
