// Framesmith by generalwrex. Created 2026-12-04.
// Read the LICENSE file before using any of this code.
// Advanced mode's Mock tab: Addon Mockery Forever (Mock.cs) on an addon. Test runs stream their output
// here and end with the problem count; the live page keeps running until Stop (or the companion quits,
// --parent makes it go too). Can run after every build.

using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace Framesmith
{
    public partial class Companion
    {
        ComboBox mockTarget;
        TextBox mockOut;
        string nodeExe, mockeryDir;
        System.Diagnostics.Process mockProc, mockLive;
        bool fetching, docsTried;

        void SetupMock()
        {
            Find<FrameworkElement>("MockTab").Visibility = Visibility.Visible;
            mockTarget = Find<ComboBox>("MockTarget");
            mockOut = Find<TextBox>("MockOut");
            var testBox = Find<TextBox>("MockTest");
            mockTarget.SelectionChanged += (s, e) =>
            {
                var t = mockTarget.SelectedItem as string;
                if (t == null) return;
                Prefs.Set("mockTarget", t);
                testBox.Text = Prefs.Get("mockTest." + t, null) ?? Mock.OwnTestFolder(Path.Combine(addOnsBox.Text, t)) ?? "";
            };
            testBox.LostFocus += (s, e) => { var t = mockTarget.SelectedItem as string; if (t != null) Prefs.Set("mockTest." + t, testBox.Text.Trim()); };
            Find<Button>("MockTestBrowse").Click += (s, e) =>
            {
                using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "The test folder (the one with addonmock.json)" })
                    if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        if (!Mock.IsTestFolder(d.SelectedPath)) { Say("that folder has no addonmock.json"); return; }
                        testBox.Text = d.SelectedPath;
                        var t = mockTarget.SelectedItem as string;
                        if (t != null) Prefs.Set("mockTest." + t, d.SelectedPath);
                    }
            };
            Find<Button>("MockDocs").Click += (s, e) => RunDocs();
            Bind(Find<CheckBox>("MockOnBuild"), "mockOnBuild", false);
            Find<Button>("MockRun").Click += (s, e) => RunMock(MockAddonDir());
            Find<Button>("MockScenes").Click += (s, e) =>
            {
                var dir = MockAddonDir();
                if (dir == null) return;
                var page = Mock.ScenesPage(dir);
                if (File.Exists(page)) { ShowPreview(new Uri(page).AbsoluteUri, Path.GetFileName(dir) + " scenes"); OpenBig(); } else Say("no scenes page for " + Path.GetFileName(dir) + " yet: Run test first");
            };
            Find<Button>("MockLive").Click += (s, e) => ToggleLive();
            Find<Button>("MockGet").Click += (s, e) => GetMockTools(null);
            Find<Button>("MockMine").Click += (s, e) =>
            {
                using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Your Addon Mockery Forever folder (the one with src\\addonmock.js)" })
                    if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        if (!Mock.IsMockery(d.SelectedPath)) { Say("that folder has no src\\addonmock.js"); return; }
                        Prefs.Set("mockeryDir", d.SelectedPath);
                        FindMockTools();
                    }
            };
            win.Closed += (s, e) => { StopProc(mockLive); StopProc(mockProc); };
            SetupPreview();
        }

        void FindMockTools()
        {
            nodeExe = Mock.FindNode();
            mockeryDir = Mock.FindMockery(Prefs.Get("mockeryDir", null));
            var nv = nodeExe != null ? Mock.NodeVersion(nodeExe) : null;
            Find<TextBlock>("MockNode").Text = nodeExe == null ? "not found (Get Node + Mockery downloads it, about 30 MB)" : (nv ?? "?") + "   " + nodeExe;
            var mv = mockeryDir != null ? Mock.MockeryVersion(mockeryDir) : null;
            Find<TextBlock>("MockWhere").Text = mockeryDir == null ? "not found (Get Node + Mockery downloads it from GitHub)" :
                (mv != null ? mv + "   " : "") + mockeryDir + (Mock.HasDocs(mockeryDir) ? "" : "   (no API docs yet: Run test gets them first, or press Update API docs)");
            Find<Button>("MockGet").Visibility = nodeExe == null || mockeryDir == null ? Visibility.Visible : Visibility.Collapsed;
        }

        void LoadMockTargets()
        {
            if (mockTarget == null) return;
            var keep = mockTarget.SelectedItem as string ?? Prefs.Get("mockTarget", null) ?? (toolTarget != null ? toolTarget.SelectedItem as string : null);
            mockTarget.Items.Clear();
            if (toolTarget != null) foreach (var t in toolTarget.Items) mockTarget.Items.Add(t);
            if (keep != null && mockTarget.Items.Contains(keep)) mockTarget.SelectedItem = keep;
            else if (mockTarget.Items.Count > 0) mockTarget.SelectedIndex = 0;
        }

        string MockAddonDir()
        {
            var t = mockTarget == null ? null : mockTarget.SelectedItem as string;
            if (t == null) { Say("pick an addon on the Mock tab first"); return null; }
            return Path.Combine(addOnsBox.Text, t);
        }

        void MockLine(string line)
        {
            win.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (mockOut.Text.Length > 200000) mockOut.Text = mockOut.Text.Substring(100000);
                mockOut.AppendText(line + Environment.NewLine);
                mockOut.ScrollToEnd();
            }));
        }

        // Download what's missing (asks first). then: what to do once both are there.
        void GetMockTools(Action then)
        {
            if (fetching || quiet) return;
            bool needNode = nodeExe == null, needMock = mockeryDir == null;
            if (!needNode && !needMock) { if (then != null) then(); return; }
            var what = (needNode ? "Node (about 30 MB, from nodejs.org)" : "") + (needNode && needMock ? " and " : "") + (needMock ? "Addon Mockery Forever (under 1 MB, from GitHub)" : "");
            if (MessageBox.Show(win, "The mock needs " + what + ".\n\nDownload it into %APPDATA%\\Framesmith Companion? Each download is checked against its published SHA-256.",
                "Framesmith Companion", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            fetching = true;
            var tab = Find<TabItem>("MockTab");
            tab.IsSelected = true;
            Action<string> say = t => win.Dispatcher.BeginInvoke(new Action(() => { Say(t); MockLine(t); }));
            new Thread(() =>
            {
                try
                {
                    if (needNode) Mock.DownloadNode(say);
                    if (needMock) Mock.DownloadMockery(say);
                    // a fresh Mockery has no API docs yet: get them first, then carry on
                    win.Dispatcher.BeginInvoke(new Action(() => { fetching = false; FindMockTools(); if (!Mock.HasDocs(mockeryDir)) RunDocs(then); else if (then != null) then(); }));
                }
                catch (Exception ex) { say("error: couldn't get the mock tools: " + ex.Message); win.Dispatcher.BeginInvoke(new Action(() => { fetching = false; FindMockTools(); })); }
            }) { IsBackground = true }.Start();
        }

        string MockTestFolder() { var t = Find<TextBox>("MockTest").Text.Trim(); return Mock.IsTestFolder(t) ? t : null; }

        // Mockery's update-docs, output in the Mock tab; then: what to do after
        void RunDocs(Action then = null)
        {
            if (quiet) return;
            if (nodeExe == null || mockeryDir == null) { GetMockTools(() => RunDocs(then)); return; }
            if (mockProc != null && !mockProc.HasExited) { Say("the mock is busy, try again when it's done"); return; }
            Find<TabItem>("MockTab").IsSelected = true;
            mockOut.Clear();
            MockLine("> update-docs (Forever's API docs, about 27 MB the first time)");
            Say("mock: getting Forever's API docs...");
            try
            {
                var p = new System.Diagnostics.Process { StartInfo = Mock.UpdateDocs(nodeExe, mockeryDir), EnableRaisingEvents = true };
                p.OutputDataReceived += (s, e) => { if (e.Data != null) MockLine(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) MockLine(e.Data); };
                p.Exited += (s, e) => win.Dispatcher.BeginInvoke(new Action(() =>
                {
                    FindMockTools();
                    if (p.ExitCode == 0) { Say("mock: API docs up to date"); if (then != null) then(); }
                    else Say("mock: error: update-docs stopped (exit " + p.ExitCode + "), see the Mock tab");
                }));
                mockProc = p;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
            }
            catch (Exception ex) { Say("mock: error: " + ex.Message); }
        }

        void RunMock(string addonDir)
        {
            if (addonDir == null || quiet) return;
            if (nodeExe == null || mockeryDir == null) { GetMockTools(() => RunMock(addonDir)); return; }
            if (mockProc != null && !mockProc.HasExited) { Say("a mock test is already running"); return; }
            // a Mockery without API docs checks less: get them once (if that fails, the next run goes without)
            if (!Mock.HasDocs(mockeryDir) && !docsTried) { docsTried = true; RunDocs(() => RunMock(addonDir)); return; }
            var name = Path.GetFileName(addonDir);
            mockOut.Clear();
            MockLine("> mock test " + name);
            Say("mock: running " + name + " in the fake game (about a minute)...");
            var started = DateTime.Now;
            var all = new StringBuilder();
            try
            {
                var p = new System.Diagnostics.Process { StartInfo = Mock.TestRun(nodeExe, mockeryDir, addonDir, MockTestFolder()), EnableRaisingEvents = true };
                p.OutputDataReceived += (s, e) => { if (e.Data != null) { lock (all) all.AppendLine(e.Data); MockLine(e.Data); } };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) { lock (all) all.AppendLine(e.Data); MockLine(e.Data); } };
                p.Exited += (s, e) => win.Dispatcher.BeginInvoke(new Action(() =>
                {
                    string text; lock (all) text = all.ToString();
                    int n = Mock.Problems(text);
                    if (liveUrl == null && File.Exists(Mock.ScenesPage(addonDir))) ShowPreview(new Uri(Mock.ScenesPage(addonDir)).AbsoluteUri, name + " scenes");
                    var secs = (int)(DateTime.Now - started).TotalSeconds;
                    if (n == 0) Say("mock " + name + ": problems: 0 (" + secs + " s) - Open scenes page to look at it");
                    else if (n > 0)
                    {
                        // the problem lines go to the output log too, so they show red there
                        foreach (var l in text.Split('\n').Select(x => x.TrimEnd()).Where(x => x.Length > 0 && !x.StartsWith("wrote ") && x.IndexOf("problem", StringComparison.OrdinalIgnoreCase) >= 0).Take(30))
                            Log(name + ": " + l);
                        Say("mock " + name + ": problems: " + n + " - error: see the Mock tab");
                    }
                    else Say("mock " + name + ": error: the run stopped early (exit " + p.ExitCode + "), see the Mock tab");
                }));
                mockProc = p;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
            }
            catch (Exception ex) { Say("mock: error: " + ex.Message); }
        }

        void ToggleLive()
        {
            var btn = Find<Button>("MockLive");
            if (mockLive != null && !mockLive.HasExited) { StopProc(mockLive); mockLive = null; btn.Content = "Live page"; LiveStopped(); Say("mock: live page stopped"); return; }
            var dir = MockAddonDir();
            if (dir == null || quiet) return;
            if (nodeExe == null || mockeryDir == null) { GetMockTools(ToggleLive); return; }
            try
            {
                // shown in the companion's own windows when WebView2 works, else in the browser as before
                bool inBrowser = WebPreview.RuntimeVersion() == null;
                var p = new System.Diagnostics.Process { StartInfo = Mock.LiveRun(nodeExe, mockeryDir, dir, System.Diagnostics.Process.GetCurrentProcess().Id, MockTestFolder(), inBrowser), EnableRaisingEvents = true };
                p.OutputDataReceived += (s, e) => { if (e.Data != null) { MockLine(e.Data); LiveLine(e.Data); } };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) MockLine(e.Data); };
                p.Exited += (s, e) => win.Dispatcher.BeginInvoke(new Action(() => { btn.Content = "Live page"; LiveStopped(); }));
                mockOut.Clear();
                MockLine("> mock live " + Path.GetFileName(dir));
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                mockLive = p;
                btn.Content = "Stop live page";
                Say("mock: live page for " + Path.GetFileName(dir) + (inBrowser ? " opening in your browser" : " starting (shows in the preview and a big window)"));
            }
            catch (Exception ex) { Say("mock: error: " + ex.Message); }
        }

        static void StopProc(System.Diagnostics.Process p)
        {
            try { if (p != null && !p.HasExited) p.Kill(); } catch { }
        }
    }
}
