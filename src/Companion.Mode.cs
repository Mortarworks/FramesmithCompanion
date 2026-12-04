// Framesmith by generalwrex. Created 2026-12-03.
// Read the LICENSE file before using any of this code.
// Simple and Advanced mode. Simple is the friendly window (MainWindow.xaml's own texts). Advanced loads
// StylesIde.xaml on top of the normal styles before the window is made, renames things to developer
// terms, hides the explanation lines (they become tooltips), and shows the output log and status bar.
// Switching saves the choice and restarts the window. Keyboard shortcuts work in both modes.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Framesmith
{
    public partial class Companion
    {
        bool advanced;
        ListBox outputList;
        TextBlock statusRight;
        readonly List<string> outputLines = new List<string>();

        // FRAMESMITH_MODE (tests and pictures) wins over the saved choice
        static bool ModeIsAdvanced()
        {
            var env = Environment.GetEnvironmentVariable("FRAMESMITH_MODE");
            if (!string.IsNullOrEmpty(env)) return env == "advanced";
            return Prefs.Get("mode", "simple") == "advanced";
        }

        // Advanced names, by element name
        static readonly Dictionary<string, string> DevNames = new Dictionary<string, string>
        {
            { "ExportsTab", "Build" }, { "WatchingTab", "Sync" }, { "AboutTab", "Updates" },
            { "SavedLabel", "SavedVariables" }, { "AddOnsLabel", "Output dir" }, { "EditorLabel", "IDE" },
            { "BrowseSaved", "..." }, { "BrowseAddOns", "..." }, { "EditorBrowse", "Other exe..." }, { "GetCode", "Get VS Code" },
            { "WriteBtn", "Build" }, { "SaveAsBtn", "Export .lua..." }, { "CodeBtn", "Open in IDE" },
            { "OpenBtn", "Reveal output" }, { "RefreshBtn", "Reload" },
            { "AutoWrite", "Auto-build on SavedVariables change" }, { "OpenCodeBox", "Open in IDE after build" },
            { "WatchBox", "Watch Design.lua (file watcher)" }, { "TrayBox", "Run in tray on close" },
            { "SendBtn", "Push to inbox" }, { "AlwaysBtn", "Auto-push / Prompt" }, { "OpenFileBtn", "Open Design.lua" }, { "RescanBtn", "Rescan" },
            { "LblCompanion", "companion" }, { "LblLatest", "companion latest" }, { "LblAddon", "addon installed" },
            { "LblLatestAddon", "addon latest" }, { "LblChecked", "last poll" },
            { "CheckNow", "Check for updates" }, { "UpdateNow", "Install update" }, { "OpenCF", "CurseForge" }, { "OpenGH", "GitHub releases" },
            { "CheckUpdatesBox", "Poll GitHub releases (startup + every 6h)" }, { "SelfUpdateBox", "Auto-install updates" },
            { "BannerCF", "CurseForge" }, { "BannerUpdate", "Install update" }, { "BannerRestart", "Restart" }, { "BannerHide", "Dismiss" },
            { "ModeBtn", "Simple mode" },
        };

        // Shortcuts shown as tooltips in Advanced
        static readonly Dictionary<string, string> Keys = new Dictionary<string, string>
        {
            { "WriteBtn", "Build the selected export into the output dir (Ctrl+B, or double-click)" },
            { "CodeBtn", "Open the built addon in your IDE (Ctrl+E)" },
            { "RefreshBtn", "Re-read SavedVariables and rescan Design.lua files (F5)" },
            { "SendBtn", "Write the selected Design.lua to Framesmith's Inbox.lua; /reload to load it (Ctrl+P)" },
            { "CheckNow", "Ask GitHub now (Ctrl+U)" },
        };

        void SetupMode()
        {
            outputList = Find<ListBox>("OutputList");
            statusRight = Find<TextBlock>("StatusRight");
            Find<Button>("ModeBtn").Click += (s, e) => SwitchMode(!advanced);
            Find<Button>("OutputClear").Click += (s, e) => { outputLines.Clear(); outputList.Items.Clear(); };
            Find<Button>("OutputCopy").Click += (s, e) => { try { Clipboard.SetText(string.Join(Environment.NewLine, outputLines.ToArray())); } catch { } };
            win.PreviewKeyDown += OnKey;
            if (!advanced) return;

            foreach (var kv in DevNames)
            {
                var o = win.FindName(kv.Key);
                if (o is HeaderedContentControl) ((HeaderedContentControl)o).Header = kv.Value;
                else if (o is ContentControl) ((ContentControl)o).Content = kv.Value;
                else if (o is TextBlock) ((TextBlock)o).Text = kv.Value;
            }
            foreach (var kv in Keys) { var b = win.FindName(kv.Key) as FrameworkElement; if (b != null) b.ToolTip = kv.Value; }
            Find<Button>("ModeBtn").ToolTip = "Switch to Simple: friendly names and explanations.";
            SetColumns(exportList, "Target", "Project", "Type", "Timestamp", "Files");
            SetColumns(watchList, "Target", "Modified", "Pushed", "On change");
            Export.Dev = true;
            Watched.Dev = true;

            // explanations move from the page into the tab tooltips
            MoveHint("HintExports", "ExportsTab");
            MoveHint("HintWatching", "WatchingTab");
            MoveHint("HintAbout", "AboutTab");
            Find<FrameworkElement>("Subtitle").Visibility = Visibility.Collapsed;

            // compact IDE layout: small title row, square tabs, output log, colored status bar
            var logo = Find<Image>("Logo"); logo.Width = logo.Height = 20; logo.Margin = new Thickness(0, 0, 8, 0);
            var title = Find<TextBlock>("TitleText"); title.FontSize = 14; title.FontWeight = FontWeights.Normal; title.Foreground = new SolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC));
            title.Text = "Framesmith Companion  ·  v" + Build.Version;
            Find<FrameworkElement>("Header").Margin = new Thickness(12, 8, 12, 6);
            Find<FrameworkElement>("Tabs").Margin = new Thickness(12, 0, 12, 0);
            var pane = Find<FrameworkElement>("OutputPane"); pane.Visibility = Visibility.Visible; pane.Margin = new Thickness(12, 6, 12, 6);
            var bar = Find<Border>("StatusBar");
            bar.Margin = new Thickness(0); bar.CornerRadius = new CornerRadius(0); bar.Padding = new Thickness(10, 3, 10, 3);
            bar.Background = new SolidColorBrush(Color.FromRgb(0x00, 0x7A, 0xCC));
            status.Foreground = Brushes.White; status.FontSize = 12;
            statusRight.Foreground = Brushes.White; statusRight.FontSize = 12; statusRight.Visibility = Visibility.Visible;
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            t.Tick += (s, e) => UpdateStatusRight();
            t.Start();
            UpdateStatusRight();
            foreach (var line in outputLines) AddOutputRow(line);
        }

        void MoveHint(string hint, string tab)
        {
            var h = Find<TextBlock>(hint);
            var t = Find<FrameworkElement>(tab);
            if (h == null || t == null) return;
            t.ToolTip = new TextBlock { Text = h.Text, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 };
            h.Visibility = Visibility.Collapsed;
        }

        static void SetColumns(ListView list, params string[] names)
        {
            var g = list.View as GridView;
            if (g == null) return;
            for (int i = 0; i < names.Length && i < g.Columns.Count; i++) g.Columns[i].Header = names[i];
        }

        void UpdateStatusRight()
        {
            if (statusRight == null || !advanced) return;
            int n = watched.Count;
            statusRight.Text = (watchBox.IsChecked == true ? "◉ watching " + n : "○ watch off") + "    auto-build " + (autoWrite.IsChecked == true ? "on" : "off") +
                "    " + (exportList.Items.Count) + " target(s)";
        }

        // Every status line also goes to the output log with a timestamp (shown in Advanced)
        void Log(string text)
        {
            var line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + text;
            outputLines.Add(line);
            if (outputLines.Count > 500) outputLines.RemoveAt(0);
            if (advanced && outputList != null) AddOutputRow(line);
        }

        void AddOutputRow(string line)
        {
            var lower = line.ToLowerInvariant();
            bool bad = lower.Contains("couldn't") || lower.Contains("error") || lower.Contains("failed") || lower.Contains("refused") || lower.Contains("can't");
            var tb = new TextBlock { Text = line, Foreground = new SolidColorBrush(bad ? Color.FromRgb(0xF4, 0x87, 0x71) : Color.FromRgb(0xCC, 0xCC, 0xCC)) };
            outputList.Items.Add(tb);
            while (outputList.Items.Count > 500) outputList.Items.RemoveAt(0);
            outputList.ScrollIntoView(tb);
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            var tabs = Find<TabControl>("Tabs");
            if (e.Key == Key.F5) { ReloadExports(); ScanDesigns(); e.Handled = true; }
            else if (ctrl && e.Key == Key.B) { tabs.SelectedIndex = 0; WriteSelected(); e.Handled = true; }
            else if (ctrl && e.Key == Key.E) { OpenInEditor(); e.Handled = true; }
            else if (ctrl && e.Key == Key.P) { var w = watchList.SelectedItem as Watched; if (w != null) SendDesign(w.Folder); e.Handled = true; }
            else if (ctrl && e.Key == Key.U) { CheckUpdates(true); e.Handled = true; }
            else if (ctrl && e.Key >= Key.D1 && e.Key <= Key.D3) { tabs.SelectedIndex = e.Key - Key.D1; e.Handled = true; }
        }

        void SwitchMode(bool toAdvanced)
        {
            Prefs.Set("mode", toAdvanced ? "advanced" : "simple");
            if (quiet) return;
            try
            {
                System.Diagnostics.Process.Start(Updates.ExePath);
                quitting = true;
                win.Close();
            }
            catch (Exception ex) { Say("Couldn't restart: " + ex.Message); }
        }

        // First start: pick a mode (closing the question = Simple)
        void MaybeAskMode()
        {
            if (quiet || Prefs.Get("mode", null) != null) return;
            var d = new Window
            {
                Title = "Framesmith Companion", Owner = win, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
                Background = (Brush)win.FindResource("Bg"), Foreground = (Brush)win.FindResource("TextBrush"), FontFamily = win.FontFamily, FontSize = 13,
            };
            var root = new StackPanel { Margin = new Thickness(20), Width = 520 };
            root.Children.Add(new TextBlock { Text = "How do you want it?", FontSize = 18, Foreground = (Brush)win.FindResource("Gold"), Margin = new Thickness(0, 0, 0, 4) });
            root.Children.Add(new TextBlock { Text = "Both do exactly the same things. You can switch any time with the button at the top right.", Foreground = (Brush)win.FindResource("Dim"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) });
            var row = new UniformGrid2();
            string picked = "simple";
            Func<string, string, string, Button> card = (key, head, body) =>
            {
                var sp = new StackPanel { Margin = new Thickness(4) };
                sp.Children.Add(new TextBlock { Text = head, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
                sp.Children.Add(new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)win.FindResource("Dim") });
                var b = new Button { Content = sp, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(12), Margin = new Thickness(0, 0, 8, 0), Width = 252 };
                b.Click += (s, e) => { picked = key; d.Close(); };
                return b;
            };
            row.Children.Add(card("simple", "Simple", "Friendly names and a line of help on every page. Good if you're new to making addons."));
            row.Children.Add(card("advanced", "Advanced", "Developer names, a compact IDE-style window, an output log, a status bar and keyboard shortcuts."));
            root.Children.Add(row);
            d.Content = root;
            d.ShowDialog();
            if (picked == "advanced") SwitchMode(true);
            else Prefs.Set("mode", "simple");
        }

        // two cards side by side
        class UniformGrid2 : System.Windows.Controls.Primitives.UniformGrid { public UniformGrid2() { Columns = 2; } }
    }
}
