// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// The window: Watching tab and the corner pop-up.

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
    public partial class Companion
    {
        // ---------------- Watching ----------------
        void ScanDesigns()
        {
            var always = Prefs.Set("always");
            var have = new HashSet<string>();
            if (Directory.Exists(addOnsBox.Text))
            {
                foreach (var dir in Directory.GetDirectories(addOnsBox.Text))
                {
                    var folder = Path.GetFileName(dir);
                    if (string.Equals(folder, "Framesmith", StringComparison.OrdinalIgnoreCase)) continue;
                    var design = Path.Combine(dir, "Design.lua");
                    if (!File.Exists(design)) continue;
                    string text;
                    try { text = Text.Read(design); } catch { continue; }
                    if (!Inbox.IsDesign(text)) continue;
                    have.Add(folder);
                    var w = watched.FirstOrDefault(x => x.Folder == folder);
                    if (w == null) { w = new Watched { Folder = folder }; watched.Add(w); }
                    w.Changed = File.GetLastWriteTime(design).ToString("yyyy-MM-dd HH:mm");
                    w.Always = always.Contains(folder);
                    if (!lastHash.ContainsKey(folder)) lastHash[folder] = Text.Hash(text);
                }
            }
            foreach (var w in watched.Where(x => !have.Contains(x.Folder)).ToList()) watched.Remove(w);
            foreach (var e in Inbox.Load(addOnsBox.Text))
            {
                var w = watched.FirstOrDefault(x => x.Folder == e.Folder);
                if (w != null) w.Sent = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(e.At).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            }
        }

        void WatchDesigns()
        {
            if (designWatcher != null) { designWatcher.Dispose(); designWatcher = null; }
            if (watchBox.IsChecked != true || !Directory.Exists(addOnsBox.Text)) { Say(watchBox.IsChecked == true ? "Pick the AddOns folder to watch." : "Not watching."); return; }
            designWatcher = new FileSystemWatcher(addOnsBox.Text, "Design.lua");
            designWatcher.IncludeSubdirectories = true;
            designWatcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName;
            FileSystemEventHandler h = (s, e) =>
            {
                var folder = Path.GetFileName(Path.GetDirectoryName(e.FullPath));
                if (string.IsNullOrEmpty(folder) || string.Equals(folder, "Framesmith", StringComparison.OrdinalIgnoreCase)) return;
                if (!string.Equals(Path.GetDirectoryName(Path.GetDirectoryName(e.FullPath)), addOnsBox.Text.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
                win.Dispatcher.BeginInvoke(new Action(() => Later("design:" + folder, 600, () => DesignChanged(folder))));
            };
            designWatcher.Changed += h;
            designWatcher.Created += h;
            designWatcher.Renamed += (s, e) => h(s, e);
            designWatcher.EnableRaisingEvents = true;
        }

        void Later(string key, int ms, Action fn)
        {
            if (!win.Dispatcher.CheckAccess()) { win.Dispatcher.BeginInvoke(new Action(() => Later(key, ms, fn))); return; }
            DispatcherTimer t;
            if (pending.TryGetValue(key, out t)) t.Stop();
            t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (s, e) => { ((DispatcherTimer)s).Stop(); pending.Remove(key); try { fn(); } catch (Exception ex) { Say(ex.Message); } };
            pending[key] = t;
            t.Start();
        }

        void DesignChanged(string folder)
        {
            if (quiet) return;
            var path = Path.Combine(addOnsBox.Text, folder, "Design.lua");
            if (!File.Exists(path)) return;
            string text;
            try { text = Text.Read(path); } catch { return; }
            if (!Inbox.IsDesign(text)) return;
            var hash = Text.Hash(text);
            string old;
            if (lastHash.TryGetValue(folder, out old) && old == hash) return; // the same (or written by us)
            lastHash[folder] = hash;
            ScanDesigns();
            if (Prefs.Set("always").Contains(folder)) { SendDesign(folder); return; }
            ShowToast(folder);
        }

        void SendDesign(string folder)
        {
            try
            {
                Say(Inbox.Send(addOnsBox.Text, folder));
                ScanDesigns();
                if (tray != null && !win.IsVisible) tray.ShowBalloonTip(3000, "Framesmith Companion", "Sent " + folder + ". /reload in game to load it in.", System.Windows.Forms.ToolTipIcon.Info);
            }
            catch (Exception ex) { Say(ex.Message); }
        }

        void SetAlways(string folder, bool on)
        {
            var set = Prefs.Set("always");
            if (on) set.Add(folder); else set.Remove(folder);
            Prefs.SetSet("always", set);
            ScanDesigns();
            Say(on ? folder + ": changes are sent to Framesmith by themselves." : folder + ": asks first when it changes.");
        }

        void OpenDesign(string folder)
        {
            var path = Path.Combine(addOnsBox.Text, folder, "Design.lua");
            if (File.Exists(path)) System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"");
        }

        void ShowToast(string folder)
        {
            var t = (Window)Ui.Load("Toast");
            ((Image)t.FindName("Logo")).Source = Ui.Logo();
            ((TextBlock)t.FindName("Msg")).Text = folder + "'s design changed (Design.lua). Send it to Framesmith? It loads in after /reload, and Framesmith asks what to do with it.";
            ((Button)t.FindName("Send")).Click += (s, e) => { t.Close(); SendDesign(folder); };
            ((Button)t.FindName("Always")).Click += (s, e) => { t.Close(); SetAlways(folder, true); SendDesign(folder); };
            ((Button)t.FindName("Look")).Click += (s, e) => OpenDesign(folder);
            ((Button)t.FindName("Ignore")).Click += (s, e) => { t.Close(); Say("Ignored the change to " + folder + "."); };
            t.Loaded += (s, e) =>
            {
                var area = SystemParameters.WorkArea;
                t.Left = area.Right - t.ActualWidth - 12;
                t.Top = area.Bottom - t.ActualHeight - 12;
            };
            t.Show();
        }
    }
}
