// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// The window: update check, banner, About tab, self-update and restart.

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
        // ---------------- Updates ----------------
        void SetupUpdates()
        {
            checkUpdatesBox = Find<CheckBox>("CheckUpdatesBox");
            selfUpdateBox = Find<CheckBox>("SelfUpdateBox");
            checkUpdatesBox.IsChecked = Prefs.On("checkUpdates", true);
            checkUpdatesBox.Checked += (s, e) => { Prefs.Set("checkUpdates", true); CheckUpdates(false); };
            checkUpdatesBox.Unchecked += (s, e) => Prefs.Set("checkUpdates", false);
            selfUpdateBox.IsChecked = Prefs.On("selfUpdate", true);
            selfUpdateBox.Checked += (s, e) => { Prefs.Set("selfUpdate", true); MaybeSelfUpdate(); };
            selfUpdateBox.Unchecked += (s, e) => Prefs.Set("selfUpdate", false);
            Find<Button>("CheckNow").Click += (s, e) => CheckUpdates(true);
            Find<Button>("UpdateNow").Click += (s, e) => UpdateCompanion(false);
            Find<Button>("OpenCF").Click += (s, e) => OpenUrl(Updates.CurseForge);
            Find<Button>("OpenGH").Click += (s, e) => OpenUrl(latest != null && !string.IsNullOrEmpty(latest.Page) ? latest.Page : Updates.GitHubPage);
            Find<Button>("BannerCF").Click += (s, e) => OpenUrl(Updates.CurseForge);
            Find<Button>("BannerUpdate").Click += (s, e) => UpdateCompanion(false);
            Find<Button>("BannerRestart").Click += (s, e) => Restart(false);
            Find<Button>("BannerHide").Click += (s, e) => { Prefs.Set("bannerHidden", BannerKey()); RefreshUpdates(); };
            addOnsBox.LostFocus += (s, e) => RefreshUpdates();

            // leftovers from the last update (the old copy may still be closing: try again in a bit)
            try { Updates.Cleanup(Updates.ExePath); } catch { }
            Later("cleanup", 8000, () => { try { Updates.Cleanup(Updates.ExePath); } catch { } });

            RefreshUpdates();
            Later("firstCheck", 2500, () => CheckUpdates(false));
            checkTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
            checkTimer.Tick += (s, e) => CheckUpdates(false);
            checkTimer.Start();
        }

        static void OpenUrl(string url)
        {
            if (url.StartsWith("https://")) try { System.Diagnostics.Process.Start(url); } catch { }
        }

        bool AddonNewer()
        {
            var have = Updates.AddonVersion(addOnsBox.Text);
            return latestAddon != null && have != null && Versions.Compare(latestAddon.Version, have) > 0;
        }

        bool CompanionNewer() { return latest != null && Versions.Compare(latest.Version, Build.Version) > 0; }

        // "Later" hides the banner until either newest version changes
        string BannerKey() { return (latestAddon != null ? latestAddon.Tag : "") + "|" + (latest != null ? latest.Tag : ""); }

        void CheckUpdates(bool manual)
        {
            if (checking) return;
            if (!manual && checkUpdatesBox.IsChecked != true) return;
            checking = true;
            if (manual) Say("Checking GitHub for newer versions...");
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                string why, whyAddon;
                var r = Updates.Fetch(Updates.Repo, out why);
                var a = Updates.Fetch(Updates.AddonRepo, out whyAddon);
                win.Dispatcher.BeginInvoke(new Action(() =>
                {
                    checking = false;
                    lastCheck = DateTime.Now;
                    latestWhy = why;
                    addonWhy = whyAddon;
                    if (r != null) latest = r;
                    if (a != null) latestAddon = a;
                    RefreshUpdates();
                    if (manual)
                    {
                        if (r == null && a == null) Say(why);
                        else if (!CompanionNewer() && !AddonNewer()) Say("You're up to date.");
                        else Say("There's something newer: see the banner.");
                    }
                    MaybeSelfUpdate();
                }));
            });
        }

        static string Describe(Release r, string why, bool companion)
        {
            if (r == null) return why ?? "not checked yet";
            return r.Version + (r.Published != null && r.Published.Length >= 10 ? "   (" + r.Published.Substring(0, 10) + ")" : "")
                + (companion && !r.HasCompanion ? "   (no download on it)" : "");
        }

        void MaybeSelfUpdate()
        {
            if (selfUpdateBox.IsChecked == true && CompanionNewer() && latest.HasCompanion && readyVersion != latest.Version) UpdateCompanion(true);
        }

        void UpdateCompanion(bool auto)
        {
            if (updating) return;
            if (readyVersion != null && latest != null && readyVersion == latest.Version) { Restart(false); return; }
            if (latest == null || !CompanionNewer()) { if (!auto) Say("The companion is up to date."); return; }
            if (!latest.HasCompanion) { if (!auto) { Say("That release has no companion download: opening GitHub."); OpenUrl(Updates.GitHubPage); } return; }
            updating = true;
            var r = latest;
            var exe = Updates.ExePath;
            Say("Downloading companion " + r.Version + " from GitHub...");
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                try { Updates.Install(Updates.Download(r, exe), exe); }
                catch (UnauthorizedAccessException) { err = "Can't write next to the companion (" + Path.GetDirectoryName(exe) + "). Get it from GitHub instead."; }
                catch (Exception ex) { err = "Couldn't update the companion: " + ex.Message; }
                win.Dispatcher.BeginInvoke(new Action(() =>
                {
                    updating = false;
                    if (err != null) { Say(err); RefreshUpdates(); return; }
                    readyVersion = r.Version;
                    if (!win.IsVisible) { Restart(true); return; }
                    Say("Companion " + r.Version + " is ready. It starts the next time you open the companion, or Restart now.");
                    RefreshUpdates();
                }));
            });
        }

        void Restart(bool hidden)
        {
            try
            {
                System.Diagnostics.Process.Start(Updates.ExePath, "--updated " + Build.Version + (hidden ? " --tray" : ""));
                quitting = true;
                win.Close();
            }
            catch (Exception ex) { Say("Couldn't restart: " + ex.Message); }
        }

        void RefreshUpdates()
        {
            var have = Updates.AddonVersion(addOnsBox.Text);
            Find<TextBlock>("VerCompanion").Text = Build.Version + (readyVersion != null ? "   (" + readyVersion + " ready: restart to use it)" : "");
            Find<TextBlock>("VerAddon").Text = have ?? "not found in the AddOns folder";
            Find<TextBlock>("VerLatest").Text = checking && latest == null ? "checking..." : Describe(latest, latestWhy, true);
            Find<TextBlock>("VerLatestAddon").Text = checking && latestAddon == null ? "checking..." : Describe(latestAddon, addonWhy, false);
            Find<TextBlock>("VerChecked").Text = lastCheck == DateTime.MinValue ? "never" : lastCheck.ToString("yyyy-MM-dd HH:mm");
            Find<Button>("UpdateNow").Content = readyVersion != null ? "Restart with " + readyVersion : "Update the companion";
            Find<Button>("UpdateNow").IsEnabled = readyVersion != null || (CompanionNewer() && !updating);

            bool addon = AddonNewer(), companion = CompanionNewer() && readyVersion == null, ready = readyVersion != null;
            var parts = new List<string>();
            if (addon) parts.Add("Framesmith " + latestAddon.Version + " is out (you have " + have + ").");
            if (ready) parts.Add("Companion " + readyVersion + " is downloaded and ready.");
            else if (companion) parts.Add(updating ? "Updating the companion to " + latest.Version + "..." : "Companion " + latest.Version + " is out (this is " + Build.Version + ").");
            bool hidden = Prefs.Get("bannerHidden", "") == BannerKey() && !ready;
            var banner = Find<Border>("Banner");
            banner.Visibility = parts.Count > 0 && !hidden ? Visibility.Visible : Visibility.Collapsed;
            Find<TextBlock>("BannerText").Text = string.Join("  ", parts.ToArray());
            Find<Button>("BannerCF").Visibility = addon ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("BannerUpdate").Visibility = companion && !updating ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("BannerRestart").Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
            if (tray != null && parts.Count > 0) tray.Text = "Framesmith Companion: update available";
        }

        void MakeTray()
        {
            tray = new System.Windows.Forms.NotifyIcon();
            try { tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location); } catch { tray.Icon = System.Drawing.SystemIcons.Application; }
            tray.Text = "Framesmith Companion";
            var menu = new System.Windows.Forms.ContextMenu();
            menu.MenuItems.Add("Open", (s, e) => ShowWindow());
            menu.MenuItems.Add("Quit", (s, e) => { quitting = true; win.Close(); });
            tray.ContextMenu = menu;
            tray.DoubleClick += (s, e) => ShowWindow();
            tray.Visible = true;
        }

        void ShowWindow() { win.Show(); if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal; win.Activate(); }

        void Quit()
        {
            quitting = true;
            if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            Application.Current.Shutdown();
        }

        void Say(string text) { status.Text = text; }

        void BrowseSaved()
        {
            var d = new OpenFileDialog { Filter = "Framesmith.lua|Framesmith.lua|Lua files|*.lua", Title = "WTF\\Account\\<account>\\SavedVariables\\Framesmith.lua" };
            if (d.ShowDialog(win) == true) { savedBox.Text = d.FileName; Prefs.Set("saved", d.FileName); ReloadExports(); WatchSaved(); }
        }

        void BrowseAddOns()
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "The game's Interface\\AddOns folder" })
                if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { addOnsBox.Text = d.SelectedPath; Prefs.Set("addons", d.SelectedPath); ScanDesigns(); WatchDesigns(); }
        }

    }
}
