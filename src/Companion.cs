// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// The window: start-up, tray, and the test picture mode. The tabs live in Companion.*.cs.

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
        Window win;
        TextBlock status;
        TextBox savedBox, addOnsBox;
        ListView exportList, watchList;
        CheckBox autoWrite, watchBox, trayBox;
        readonly ObservableCollection<Watched> watched = new ObservableCollection<Watched>();
        FileSystemWatcher savedWatcher, designWatcher;
        readonly Dictionary<string, DispatcherTimer> pending = new Dictionary<string, DispatcherTimer>();
        readonly Dictionary<string, string> lastHash = new Dictionary<string, string>();
        readonly HashSet<string> autoWritten = Prefs.Set("autoWritten");
        bool quiet;   // the test picture mode: show the window, never write, open, send or update anything
        System.Windows.Forms.NotifyIcon tray;
        bool quitting;
        // updates
        Release latest, latestAddon;   // the companion's newest release, Framesmith's newest release
        string latestWhy, addonWhy, readyVersion;
        DateTime lastCheck;
        bool checking, updating;
        DispatcherTimer checkTimer;
        CheckBox checkUpdatesBox, selfUpdateBox, openCodeBox;
        ComboBox editorBox;
        bool toldAboutCode;

        T Find<T>(string name) where T : class { return win.FindName(name) as T; }

        public void Run(string[] args)
        {
            bool startHidden = args.Contains("--tray");
            int u = Array.IndexOf(args, "--updated");
            string updatedFrom = u >= 0 && u + 1 < args.Length ? args[u + 1] : null;
            quiet = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FRAMESMITH_SHOT"));
            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Resources.MergedDictionaries.Add((ResourceDictionary)Ui.Load("Styles"));
            advanced = ModeIsAdvanced();
            ideTheme = ThemeIsIde();
            if (ideTheme) app.Resources.MergedDictionaries.Add((ResourceDictionary)Ui.Load("StylesIde"));
            win = (Window)Ui.Load("MainWindow");
            Find<Image>("Logo").Source = Ui.Logo();
            status = Find<TextBlock>("Status");
            savedBox = Find<TextBox>("SavedBox");
            addOnsBox = Find<TextBox>("AddOnsBox");
            exportList = Find<ListView>("ExportList");
            watchList = Find<ListView>("WatchList");
            autoWrite = Find<CheckBox>("AutoWrite");
            watchBox = Find<CheckBox>("WatchBox");
            trayBox = Find<CheckBox>("TrayBox");
            watchList.ItemsSource = watched;

            Find<Button>("BrowseSaved").Click += (s, e) => BrowseSaved();
            Find<Button>("BrowseAddOns").Click += (s, e) => BrowseAddOns();
            Find<Button>("WriteBtn").Click += (s, e) => WriteSelected();
            Find<Button>("CodeBtn").Click += (s, e) => OpenInEditor();
            editorBox = Find<ComboBox>("EditorBox");
            LoadEditors();
            editorBox.SelectionChanged += (s, e) => { var ed = editorBox.SelectedItem as Editor; if (ed != null) Prefs.Set("editor", ed.Id); };
            Find<Button>("EditorBrowse").Click += (s, e) => BrowseEditor();
            Find<Button>("GetCode").Click += (s, e) => OpenUrl(Editors.GetVsCode);
            openCodeBox = Find<CheckBox>("OpenCodeBox");
            openCodeBox.IsChecked = Prefs.On("openCode", false);
            openCodeBox.Checked += (s, e) => Prefs.Set("openCode", true);
            openCodeBox.Unchecked += (s, e) => Prefs.Set("openCode", false);
            Find<Button>("SaveAsBtn").Click += (s, e) => SaveAs();
            Find<Button>("OpenBtn").Click += (s, e) => { if (Directory.Exists(addOnsBox.Text)) System.Diagnostics.Process.Start("explorer.exe", "\"" + addOnsBox.Text + "\""); };
            Find<Button>("RefreshBtn").Click += (s, e) => ReloadExports();
            Find<Button>("SendBtn").Click += (s, e) => { var w = watchList.SelectedItem as Watched; if (w != null) SendDesign(w.Folder); };
            Find<Button>("AlwaysBtn").Click += (s, e) => { var w = watchList.SelectedItem as Watched; if (w != null) SetAlways(w.Folder, !w.Always); };
            Find<Button>("OpenFileBtn").Click += (s, e) => { var w = watchList.SelectedItem as Watched; if (w != null) OpenDesign(w.Folder); };
            Find<Button>("RescanBtn").Click += (s, e) => ScanDesigns();
            exportList.MouseDoubleClick += (s, e) => WriteSelected();
            savedBox.LostFocus += (s, e) => { Prefs.Set("saved", savedBox.Text); ReloadExports(); WatchSaved(); };
            addOnsBox.LostFocus += (s, e) => { Prefs.Set("addons", addOnsBox.Text); ScanDesigns(); WatchDesigns(); };
            autoWrite.IsChecked = Prefs.On("autoWrite", false);
            autoWrite.Checked += (s, e) =>
            {
                Prefs.Set("autoWrite", true);
                var shown = exportList.Items.OfType<Export>().ToList();
                foreach (var x in shown) autoWritten.Add(WrittenKey(x));
                RememberWritten(shown);
            };
            autoWrite.Unchecked += (s, e) => Prefs.Set("autoWrite", false);
            watchBox.IsChecked = Prefs.On("watch", true);
            watchBox.Checked += (s, e) => { Prefs.Set("watch", true); WatchDesigns(); };
            watchBox.Unchecked += (s, e) => { Prefs.Set("watch", false); WatchDesigns(); };
            trayBox.IsChecked = Prefs.On("tray", true);
            trayBox.Checked += (s, e) => Prefs.Set("tray", true);
            trayBox.Unchecked += (s, e) => Prefs.Set("tray", false);
            SetupMode();

            var root = Game.FindRoot();
            var saved = Game.SavedFiles(root);
            savedBox.Text = Prefs.Get("saved", saved.Count > 0 ? saved[0] : "");
            if (!File.Exists(savedBox.Text) && saved.Count > 0) savedBox.Text = saved[0];
            addOnsBox.Text = Prefs.Get("addons", root != null ? Path.Combine(root, "Interface", "AddOns") : "");
            if (!Directory.Exists(addOnsBox.Text) && root != null) addOnsBox.Text = Path.Combine(root, "Interface", "AddOns");
            if (root == null) Say("Couldn't find World of Warcraft Forever: pick the files with Browse.");
            ReloadExports();
            ScanDesigns();
            WatchSaved();
            WatchDesigns();
            if (advanced) RefreshAdvanced();
            MakeTray();
            SetupUpdates();
            SetupDeps();
            if (updatedFrom != null) Say("Updated the companion from " + updatedFrom + " to " + Build.Version + ".");

            win.Closing += (s, e) =>
            {
                if (!quitting && trayBox.IsChecked == true && watchBox.IsChecked == true)
                {
                    e.Cancel = true;
                    win.Hide();
                    tray.ShowBalloonTip(3000, "Framesmith Companion", "Still watching your designs. Right-click the tray icon to quit.", System.Windows.Forms.ToolTipIcon.Info);
                }
            };
            win.Closed += (s, e) => Quit();
            var shot = Environment.GetEnvironmentVariable("FRAMESMITH_SHOT");
            if (!string.IsNullOrEmpty(shot)) Shot(shot, Environment.GetEnvironmentVariable("FRAMESMITH_SHOT_TAB"));
            else if (!startHidden) { win.Show(); win.Dispatcher.BeginInvoke(new Action(MaybeAskMode), DispatcherPriority.ApplicationIdle); }
            app.Run();
        }

        // tests: FRAMESMITH_SHOT = a .png path. The window opens off-screen without taking focus, is
        // drawn into that picture once the update check has run, and the companion quits.
        // FRAMESMITH_SHOT_SCREEN=1 shows it on screen for a few seconds and copies the screen instead
        // (the Mock tab's web preview is its own window and never shows up in a drawn picture).
        static bool ShotOnScreen { get { return Environment.GetEnvironmentVariable("FRAMESMITH_SHOT_SCREEN") == "1"; } }

        void Shot(string png, string tab)
        {
            if (tray != null) tray.Visible = false;
            win.ShowActivated = false;
            win.ShowInTaskbar = false;
            win.WindowStartupLocation = WindowStartupLocation.Manual;
            if (ShotOnScreen) { win.Left = SystemParameters.WorkArea.Left + 40; win.Top = SystemParameters.WorkArea.Top + 40; win.Topmost = true; win.ShowActivated = true; }
            else { win.Left = -20000; win.Top = -20000; }
            if (!string.IsNullOrEmpty(tab))
                foreach (var t in FindAll<TabItem>(win)) if ((t.Header as string) == tab || t.Name == tab) t.IsSelected = true;
            win.Show();
            if (ShotOnScreen) { Later("shot", 7000, () => { ScreenShot(png); quitting = true; win.Close(); }); return; }
            Later("shot", 4000, () =>
            {
                var root = (FrameworkElement)win.Content;
                var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(win);
                var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(win.ActualWidth * dpi.DpiScaleX), (int)(win.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, System.Windows.Media.PixelFormats.Pbgra32);
                var dv = new System.Windows.Media.DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(win.Background, null, new Rect(0, 0, win.ActualWidth, win.ActualHeight));
                    // Viewbox = the whole element, so its outer margins aren't trimmed off
                    var vb = new System.Windows.Media.VisualBrush(root) { ViewboxUnits = System.Windows.Media.BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, root.ActualWidth, root.ActualHeight) };
                    dc.DrawRectangle(vb, null, new Rect(root.TranslatePoint(new Point(0, 0), win), new Size(root.ActualWidth, root.ActualHeight)));
                }
                rtb.Render(dv);
                var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                using (var f = File.Create(png)) enc.Save(f);
                quitting = true;
                win.Close();
            });
        }

        void ScreenShot(string png)
        {
            // the window's inside (same part the drawn pictures show), in screen pixels
            win.Activate();
            var root = (FrameworkElement)win.Content;
            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(win);
            var at = root.PointToScreen(new Point(0, 0));
            int x = (int)at.X, y = (int)at.Y;
            int w = (int)(root.ActualWidth * dpi.DpiScaleX), h = (int)(root.ActualHeight * dpi.DpiScaleY);
            using (var bmp = new System.Drawing.Bitmap(w, h))
            {
                using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(x, y, 0, 0, bmp.Size);
                bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        static IEnumerable<T> FindAll<T>(DependencyObject o) where T : DependencyObject
        {
            foreach (var c in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>())
            {
                if (c is T) yield return (T)c;
                foreach (var d in FindAll<T>(c)) yield return d;
            }
        }
    }
}
