// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// Settings (a small text file in %APPDATA%\Framesmith Companion) and the Watching list row.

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
    // Settings (a small text file in %APPDATA%\Framesmith Companion)
    // ------------------------------------------------------------------
    public static class Prefs
    {
        // FRAMESMITH_DATA (tests, screenshots) puts the settings somewhere else
        public static readonly string Dir = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FRAMESMITH_DATA")) ? Environment.GetEnvironmentVariable("FRAMESMITH_DATA") :
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Framesmith Companion");
        static readonly string FilePath = Path.Combine(Dir, "settings.txt");
        static Dictionary<string, string> values;

        static Dictionary<string, string> All()
        {
            if (values != null) return values;
            values = new Dictionary<string, string>();
            try
            {
                if (File.Exists(FilePath))
                    foreach (var line in File.ReadAllLines(FilePath))
                    {
                        int i = line.IndexOf('=');
                        if (i > 0) values[line.Substring(0, i)] = line.Substring(i + 1);
                    }
            }
            catch { }
            return values;
        }

        public static string Get(string k, string d) { string v; return All().TryGetValue(k, out v) ? v : d; }
        public static bool On(string k, bool d) { return Get(k, d ? "1" : "0") == "1"; }
        public static void Set(string k, string v)
        {
            All()[k] = v;
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllLines(FilePath, values.Select(kv => kv.Key + "=" + kv.Value).ToArray());
            }
            catch { }
        }
        public static void Set(string k, bool v) { Set(k, v ? "1" : "0"); }
        public static HashSet<string> Set(string k) { return new HashSet<string>(Get(k, "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)); }
        public static void SetSet(string k, HashSet<string> s) { Set(k, string.Join(";", s.ToArray())); }
    }

    // A watched addon (a row on the Watching tab)
    public class Watched : INotifyPropertyChanged
    {
        string changed = "", sent = "";
        bool always;
        public string Folder { get; set; }
        public string Changed { get { return changed; } set { changed = value; Notify("Changed"); } }
        public string Sent { get { return sent; } set { sent = value; Notify("Sent"); } }
        public bool Always { get { return always; } set { always = value; Notify("Always"); Notify("AlwaysText"); } }
        public static bool Dev;   // Advanced mode's names
        public string AlwaysText { get { return always ? (Dev ? "auto-push" : "Always send") : (Dev ? "prompt" : "Ask"); } }
        public event PropertyChangedEventHandler PropertyChanged;
        void Notify(string p) { var h = PropertyChanged; if (h != null) h(this, new PropertyChangedEventArgs(p)); }
    }

}
