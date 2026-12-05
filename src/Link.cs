// Framesmith by generalwrex. Created 2026-12-04.
// Read the LICENSE file before using any of this code.
// The companion's half of the little link with Framesmith in game. The game can't talk to programs,
// so each side leaves numbered messages in a file the other one reads:
//   companion -> game: Framesmith's Inbox.lua (the toc loads it), table FramesmithLink =
//     { app, version, proto, at, framesmith (the version the game said), ack (last game id read),
//       seq, msgs = { { id, kind, at, data = { flat strings/numbers/booleans } }, ... } }
//   game -> companion: its saved data, FramesmithDB.link = { proto, seq, ack, out = { messages } }
// Each side remembers the last id it handled (ack) and drops what the other side acked. A side only
// reads messages from a proto it knows; a newer proto on the other side means "update me".
//   Link.Send(addOns, kind, data)    queue a message for the game (arrives at the next /reload)
//   Link.Sync(addOns, savedPath)     read the game's new messages, ack them, say hello; returns them

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Framesmith
{
    public class LinkMsg
    {
        public long Id, At;
        public string Kind;
        public Dictionary<string, object> Data = new Dictionary<string, object>();
        public string Get(string k) { object v; return Data.TryGetValue(k, out v) && v != null ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) : null; }
    }

    public class LinkState
    {
        public string Version, Framesmith;
        public long At, Ack, Seq;
        public int Proto = Link.Proto, GameProto;
        public List<LinkMsg> Msgs = new List<LinkMsg>();
    }

    public static class Link
    {
        public const int Proto = 1;
        const int MaxOut = 50;

        static long Now() { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds; }
        static object Get(Dictionary<object, object> t, string k) { object v; return t != null && t.TryGetValue(k, out v) ? v : null; }
        static long Num(object o) { return o is double ? (long)(double)o : 0; }

        static List<LinkMsg> Msgs(object list)
        {
            var r = new List<LinkMsg>();
            var t = list as Dictionary<object, object>;
            if (t == null) return r;
            foreach (var kv in t)
            {
                var m = kv.Value as Dictionary<object, object>;
                var kind = Get(m, "kind") as string;
                if (m == null || kind == null) continue;
                var msg = new LinkMsg { Id = Num(Get(m, "id")), At = Num(Get(m, "at")), Kind = kind };
                var d = Get(m, "data") as Dictionary<object, object>;
                if (d != null)
                    foreach (var f in d)
                        if (f.Key is string && (f.Value is string || f.Value is double || f.Value is bool)) msg.Data[(string)f.Key] = f.Value;
                r.Add(msg);
            }
            r.Sort((a, b) => a.Id.CompareTo(b.Id));
            return r;
        }

        // What the companion last wrote (Inbox.lua's FramesmithLink); empty state if none
        public static LinkState Load(string addOns)
        {
            var s = new LinkState();
            var path = Inbox.PathFor(addOns);
            if (!File.Exists(path)) return s;
            try
            {
                object o;
                if (!LuaReader.ReadFile(Text.Read(path)).TryGetValue("FramesmithLink", out o)) return s;
                var t = o as Dictionary<object, object>;
                s.Version = Get(t, "version") as string;
                s.Framesmith = Get(t, "framesmith") as string;
                s.At = Num(Get(t, "at")); s.Ack = Num(Get(t, "ack")); s.Seq = Num(Get(t, "seq"));
                s.Msgs = Msgs(Get(t, "msgs"));
            }
            catch { }
            return s;
        }

        static string Value(object v)
        {
            if (v is bool) return (bool)v ? "true" : "false";
            if (v is double || v is long || v is int) return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
            return Text.Quote(Convert.ToString(v));
        }

        static bool PlainKey(string k) { return System.Text.RegularExpressions.Regex.IsMatch(k, "^[A-Za-z_][A-Za-z0-9_]*$"); }

        // The FramesmithLink block of Inbox.lua
        public static string Render(LinkState s)
        {
            var sb = new StringBuilder();
            sb.Append("FramesmithLink = {\n");
            sb.Append("  app = \"Framesmith Companion\", version = " + Text.Quote(s.Version ?? Build.Version) + ", proto = " + Proto + ",\n");
            sb.Append("  at = " + s.At + ", ack = " + s.Ack + ", seq = " + s.Seq + (s.Framesmith != null ? ", framesmith = " + Text.Quote(s.Framesmith) : "") + ",\n");
            sb.Append("  msgs = {\n");
            foreach (var m in s.Msgs)
            {
                sb.Append("    { id = " + m.Id + ", kind = " + Text.Quote(m.Kind) + ", at = " + m.At + ", data = {");
                sb.Append(string.Join(",", m.Data.Where(kv => PlainKey(kv.Key)).Select(kv => " " + kv.Key + " = " + Value(kv.Value)).ToArray()));
                sb.Append(" } },\n");
            }
            sb.Append("  },\n}\n");
            return sb.ToString();
        }

        static bool HasFramesmith(string addOns) { return !string.IsNullOrEmpty(addOns) && Directory.Exists(Path.Combine(addOns, "Framesmith")); }

        static void Save(string addOns, LinkState s)
        {
            s.Version = Build.Version;
            s.At = Now();
            Inbox.Write(addOns, Inbox.Load(addOns), s);
        }

        // Queue a message for the game (it reads it at the next /reload). False if Framesmith isn't there.
        public static bool Send(string addOns, string kind, Dictionary<string, object> data)
        {
            if (!HasFramesmith(addOns)) return false;
            var s = Load(addOns);
            s.Seq++;
            s.Msgs.Add(new LinkMsg { Id = s.Seq, At = Now(), Kind = kind, Data = data ?? new Dictionary<string, object>() });
            while (s.Msgs.Count > MaxOut) s.Msgs.RemoveAt(0);
            Save(addOns, s);
            return true;
        }

        // What the game left in its saved data (FramesmithDB.link + FramesmithDB.version)
        public static void ReadGame(string savedPath, out int proto, out long ack, out List<LinkMsg> msgs, out string version, out long seq)
        {
            proto = 0; ack = 0; msgs = new List<LinkMsg>(); version = null; seq = 0;
            if (string.IsNullOrEmpty(savedPath) || !File.Exists(savedPath)) return;
            object o;
            if (!LuaReader.ReadFile(Text.Read(savedPath)).TryGetValue("FramesmithDB", out o)) return;
            var db = o as Dictionary<object, object>;
            version = Get(db, "version") as string;
            var l = Get(db, "link") as Dictionary<object, object>;
            if (l == null) return;
            proto = (int)Num(Get(l, "proto"));
            ack = Num(Get(l, "ack"));
            seq = Num(Get(l, "seq"));
            msgs = Msgs(Get(l, "out"));
        }

        // Read the game's side: drop our messages it has read, take its new ones (acked so they're
        // handled once), and say hello (version, time). Returns the new messages; state = what was saved.
        public static List<LinkMsg> Sync(string addOns, string savedPath, out LinkState state)
        {
            state = Load(addOns);
            var fresh = new List<LinkMsg>();
            if (!HasFramesmith(addOns)) return fresh;
            int proto; long ack, seq; List<LinkMsg> msgs; string version;
            try { ReadGame(savedPath, out proto, out ack, out msgs, out version, out seq); }
            catch { proto = 0; ack = 0; seq = 0; msgs = new List<LinkMsg>(); version = null; }
            // the game's saved data started over (wiped): its numbers start at 1 again
            if (seq < state.Ack) state.Ack = 0;
            state.GameProto = proto;
            if (version != null) state.Framesmith = version;
            state.Msgs.RemoveAll(m => m.Id <= ack);
            if (proto <= Proto)
                foreach (var m in msgs)
                    if (m.Id > state.Ack) { fresh.Add(m); state.Ack = m.Id; }
            foreach (var m in fresh) { var v = m.Get("version"); if (m.Kind == "hello" && v != null) state.Framesmith = v; }
            Save(addOns, state);
            return fresh;
        }
    }
}
