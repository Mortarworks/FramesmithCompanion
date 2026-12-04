// Framesmith by generalwrex. Created 2026-12-04.
// Read the LICENSE file before using any of this code.
// About's "What it uses" list: each thing the companion needs or can use, found or not, with a link to
// get it. Missing must-haves also go to the status line / output log once at start. Tools' Get Git note.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Framesmith
{
    public partial class Companion
    {
        bool depsLooking;

        void SetupDeps()
        {
            Find<Button>("DepsRecheck").Click += (s, e) => LookForDeps(false);
            Find<Button>("GitGet").Click += (s, e) => OpenLink(Deps.GitUrl);
            LookForDeps(true);
        }

        static void OpenLink(string url) { try { System.Diagnostics.Process.Start(url); } catch { } }

        // finding versions runs node/git --version, so it's done off the window's thread (not for pictures)
        void LookForDeps(bool atStart)
        {
            if (depsLooking) return;
            depsLooking = true;
            var mine = Prefs.Get("mockeryDir", null);
            var game = GameRoot();
            Action<List<Dep>> show = list =>
            {
                depsLooking = false;
                ShowDeps(list);
                if (!atStart) return;
                foreach (var d in list)
                    if (!d.Ok && d.Required) Log("warning: " + d.Name + ": " + d.Have + (d.Url != null ? " (" + d.Url + ")" : ""));
            };
            if (Environment.GetEnvironmentVariable("FRAMESMITH_SHOT") != null) { show(Deps.All(mine, game)); return; }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                List<Dep> list;
                try { list = Deps.All(mine, game); }
                catch (Exception ex) { list = new List<Dep> { new Dep { Name = "Couldn't look", Have = ex.Message } }; }
                win.Dispatcher.BeginInvoke(new Action(() => show(list)));
            });
        }

        void ShowDeps(List<Dep> list)
        {
            var panel = Find<StackPanel>("DepsPanel");
            panel.Children.Clear();
            var good = new SolidColorBrush(Color.FromRgb(0x6F, 0xBF, 0x73));
            var bad = new SolidColorBrush(Color.FromRgb(0xE0, 0x6C, 0x6C));
            var meh = new SolidColorBrush(Color.FromRgb(0xE0, 0xA0, 0x50));
            var dim = win.TryFindResource("Dim") as Brush ?? Brushes.Gray;
            foreach (var d in list)
            {
                var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var mark = new TextBlock { Text = d.Ok ? "\u2713" : d.Required ? "\u2717" : "\u2013", FontWeight = FontWeights.Bold,
                    Foreground = d.Ok ? good : d.Required ? bad : meh, VerticalAlignment = VerticalAlignment.Top };
                var name = new TextBlock { Text = d.Name, VerticalAlignment = VerticalAlignment.Top };
                Grid.SetColumn(name, 1);
                var info = new StackPanel();
                info.Children.Add(new TextBlock { Text = d.Have ?? "", TextWrapping = TextWrapping.Wrap });
                if (!string.IsNullOrEmpty(d.Need)) info.Children.Add(new TextBlock { Text = d.Need, Foreground = dim, FontSize = 11, TextWrapping = TextWrapping.Wrap });
                Grid.SetColumn(info, 2);
                row.Children.Add(mark);
                row.Children.Add(name);
                row.Children.Add(info);
                if (d.Url != null)
                {
                    var url = d.Url;
                    var b = new Button { Content = d.Ok ? "Website" : d.UrlText ?? "Get it", Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top, ToolTip = url };
                    b.Click += (s, e) => OpenLink(url);
                    Grid.SetColumn(b, 3);
                    row.Children.Add(b);
                }
                panel.Children.Add(row);
                if (d.Id == "git") Find<FrameworkElement>("GitMissing").Visibility = d.Ok ? Visibility.Collapsed : Visibility.Visible;
            }
        }
    }
}
