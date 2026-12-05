// Framesmith by generalwrex. Created 2026-12-05.
// Read the LICENSE file before using any of this code.
// The Mock tab's preview: the scenes page (after Run test) or the live page (while it runs), small at the
// side of the output. Clicking it (or Open big) shows the same page in a big window; In browser opens it in
// your web browser. Uses WebPreview (WebView2); without it the note says why and In browser still works.

using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Framesmith
{
    public partial class Companion
    {
        FrameworkElement smallView, bigView;   // WebView2 controls (typed loosely so this class never needs WebView2 to load)
        Window bigWin;
        string previewUrl, previewTitle, liveUrl;
        bool previewFailed;

        void SetupPreview()
        {
            Find<Button>("MockPreviewBig").Click += (s, e) => OpenBig();
            Find<Button>("MockPreviewBrowser").Click += (s, e) =>
            {
                if (previewUrl == null) { Say("nothing to show yet: Run test first"); return; }
                if (!quiet) try { System.Diagnostics.Process.Start(previewUrl); } catch (Exception ex) { Say("error: " + ex.Message); }
            };
            win.Closed += (s, e) => { if (bigWin != null) bigWin.Close(); };
            mockTarget.SelectionChanged += (s, e) => { if (liveUrl == null) ShowScenesIfAny(); };
            ShowScenesIfAny();
        }

        // the selected addon's last scenes page, if there is one
        void ShowScenesIfAny()
        {
            var t = mockTarget == null ? null : mockTarget.SelectedItem as string;
            if (t == null) return;
            var page = Mock.ScenesPage(Path.Combine(addOnsBox.Text, t));
            if (File.Exists(page)) ShowPreview(new Uri(page).AbsoluteUri, t + " scenes");
            else ShowPreview(null, "Preview");
        }

        void ShowPreview(string url, string title)
        {
            previewUrl = url;
            previewTitle = title;
            Find<TextBlock>("MockPreviewTitle").Text = title;
            var note = Find<TextBlock>("MockPreviewNote");
            var host = Find<ContentControl>("MockPreviewHost");
            if (url == null)
            {
                host.Content = null;
                if (smallView != null) { WebPreview.Dispose(smallView); smallView = null; }
                note.Text = "Run test to see the scenes here. Click the preview to open it big.";
                note.Visibility = Visibility.Visible;
                return;
            }
            if (bigView != null) WebPreview.Go(bigView, url);
            if ((quiet && !ShotOnScreen) || previewFailed) { note.Text = previewFailed ? NoPreview() : "(preview shows here)"; return; }
            if (smallView == null)
            {
                smallView = WebPreview.Create(url, true, () => win.Dispatcher.BeginInvoke(new Action(OpenBig)));
                if (smallView == null) { previewFailed = true; note.Text = NoPreview(); note.Visibility = Visibility.Visible; return; }
                host.Content = smallView;
            }
            else WebPreview.Go(smallView, url);
            note.Visibility = Visibility.Collapsed;
        }

        static string NoPreview()
        {
            return "Can't show the page here: " + WebPreview.Why + ". In browser opens it in your web browser." +
                (WebPreview.Why.Contains("Runtime") ? "\n\nGet the runtime: " + WebPreview.RuntimeUrl : "");
        }

        void OpenBig()
        {
            if (previewUrl == null) { Say("nothing to show yet: Run test first"); return; }
            if (quiet) return;
            if (previewFailed || (smallView == null && WebPreview.RuntimeVersion() == null))
            {
                try { System.Diagnostics.Process.Start(previewUrl); } catch { }
                return;
            }
            if (bigWin != null)
            {
                WebPreview.Go(bigView, previewUrl);
                bigWin.Title = previewTitle + " - Framesmith Companion";
                if (bigWin.WindowState == WindowState.Minimized) bigWin.WindowState = WindowState.Normal;
                bigWin.Activate();
                return;
            }
            bigView = WebPreview.Create(previewUrl, false, null);
            if (bigView == null) { Say("can't show it here: " + WebPreview.Why); try { System.Diagnostics.Process.Start(previewUrl); } catch { } return; }
            var area = SystemParameters.WorkArea;
            bigWin = new Window
            {
                Title = previewTitle + " - Framesmith Companion",
                Width = Math.Min(1400, area.Width * 0.9),
                Height = Math.Min(920, area.Height * 0.9),
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Icon = win.Icon,
                Background = win.Background,
                Content = bigView,
            };
            bigWin.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape) bigWin.Close(); };
            bigWin.Closed += (s, e) => { WebPreview.Dispose(bigView); bigView = null; bigWin = null; };
            bigWin.Show();
        }

        // live output lines: the server's address goes into the preview (and the big window)
        static readonly Regex LiveAddress = new Regex(@"is running: (http://127\.0\.0\.1:\d+/)");

        void LiveLine(string line)
        {
            var m = LiveAddress.Match(line);
            if (!m.Success) return;
            win.Dispatcher.BeginInvoke(new Action(() =>
            {
                liveUrl = m.Groups[1].Value;
                var t = mockTarget.SelectedItem as string ?? "addon";
                ShowPreview(liveUrl, "Live: " + t);
                OpenBig();
            }));
        }

        void LiveStopped()
        {
            if (liveUrl == null) return;
            liveUrl = null;
            if (bigWin != null) bigWin.Close();
            ShowScenesIfAny();
        }
    }
}
