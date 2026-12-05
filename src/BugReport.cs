// Framesmith by generalwrex. Created 2026-12-05.
// Read the LICENSE file before using any of this code.
// "Send to Discord" on the Errors tab: posts one saved game error to the Mortarworks Discord,
// in that addon's #bugs channel (Mortimer, the Mortarworks bot, receives it). Only Mortarworks
// addons, only when the player clicks, and only what the confirm box shows: addon, version,
// the error text, how often it happened and an optional note. Nothing about the player.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace Framesmith
{
    public static class BugReport
    {
        public const string Url = "https://mortarworks-bot.vercel.app/api/report";

        // Addon folders the Mortarworks Discord takes reports for (the bot maps them to a #bugs channel).
        static readonly HashSet<string> Ours = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Scrollkeeper", "Tradekeeper", "Bagpainter", "BagPainter", "WowSimsGearSync", "Framesmith" };

        public static bool CanSend(GameError e) { return e != null && !string.IsNullOrEmpty(e.Addon) && Ours.Contains(e.Addon); }

        // The version from the addon's .toc, if it's installed.
        public static string AddonVersion(string addOnsDir, string addon)
        {
            try
            {
                var toc = Toc.TocFile(Path.Combine(addOnsDir ?? "", addon ?? ""));
                return toc == null ? null : Toc.Field(toc, "Version");
            }
            catch { return null; }
        }

        // Exactly the text that gets sent (the confirm box shows it too).
        public static string Text(GameError e)
        {
            var t = (e.Message ?? "").Trim();
            if (!string.IsNullOrEmpty(e.Stack)) t += "\n" + e.Stack.Trim();
            return t.Length > 3000 ? t.Substring(0, 3000) : t;
        }

        public static string Body(GameError e, string version, string note)
        {
            var d = new Dictionary<string, object>
            {
                { "addon", e.Addon },
                { "error", Text(e) },
                { "count", Math.Max(e.Count, 1) },
                { "client", "Framesmith Companion " + Build.Version },
            };
            if (!string.IsNullOrEmpty(version)) d["version"] = version;
            if (!string.IsNullOrEmpty(note)) d["note"] = note.Trim();
            return new JavaScriptSerializer().Serialize(d);
        }

        // Returns where it went ("#bugs in Framesmith"), or throws with the server's reason.
        public static string Send(GameError e, string version, string note)
        {
            var url = Environment.GetEnvironmentVariable("FRAMESMITH_REPORT_URL");
            if (string.IsNullOrEmpty(url)) url = Url;
            var req = Updates.Request(url);
            req.Method = "POST";
            req.ContentType = "application/json";
            var bytes = Encoding.UTF8.GetBytes(Body(e, version, note));
            req.ContentLength = bytes.Length;
            using (var s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
            string text;
            try
            {
                using (var res = (HttpWebResponse)req.GetResponse())
                using (var r = new StreamReader(res.GetResponseStream())) text = r.ReadToEnd();
            }
            catch (WebException wex)
            {
                if (wex.Response == null) throw new Exception("couldn't reach the Mortarworks Discord (" + wex.Message + ")");
                using (var r = new StreamReader(wex.Response.GetResponseStream())) text = r.ReadToEnd();
            }
            var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(text);
            object ok, err, ch;
            if (j.TryGetValue("ok", out ok) && ok is bool && (bool)ok) return j.TryGetValue("channel", out ch) ? Convert.ToString(ch) : "the Discord";
            throw new Exception(j.TryGetValue("error", out err) ? Convert.ToString(err) : "the Discord said no");
        }
    }
}
