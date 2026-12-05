// Framesmith by generalwrex. Created 2026-12-03.
// Read the LICENSE file before using any of this code.
// Advanced mode's tabs: Errors (game errors opened at the line), Tools (TOC + Lua checks, git, release
// zips, new addon, textures) and Data (SavedVariables viewer, backups). Plus what runs after a build.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

namespace Framesmith
{
    public partial class Companion
    {
        int errorCount;
        List<GameError> allErrors = new List<GameError>();
        ListView errList, backupList;
        ComboBox toolTarget, dataFile;
        TreeView dataTree;
        FileSystemWatcher errWatcher;
        Dictionary<string, object> dataTop;

        string GameRoot()
        {
            try { return Path.GetFullPath(Path.Combine(addOnsBox.Text, "..", "..")); } catch { return null; }
        }

        void SetupAdvanced()
        {
            foreach (var n in new[] { "ErrorsTab", "ToolsTab", "DataTab" }) Find<FrameworkElement>(n).Visibility = Visibility.Visible;

            // ---- Errors
            errList = Find<ListView>("ErrList");
            var filter = Find<TextBox>("ErrFilter");
            filter.TextChanged += (s, e) => ShowErrors();
            errList.SelectionChanged += (s, e) => ErrorDetail();
            errList.MouseDoubleClick += (s, e) => OpenError();
            errList.KeyDown += (s, e) => { if (e.Key == Key.Enter) OpenError(); };
            Find<Button>("ErrOpen").Click += (s, e) => OpenError();
            Find<Button>("ErrReload").Click += (s, e) => LoadErrors();
            Find<Button>("ErrCopy").Click += (s, e) => { var t = Find<TextBox>("ErrDetail").Text; if (t.Length > 0) try { Clipboard.SetText(t); } catch { } };
            Find<Button>("ErrSend").Click += (s, e) => SendError();

            // ---- Tools
            toolTarget = Find<ComboBox>("ToolTarget");
            toolTarget.SelectionChanged += (s, e) => { var t = toolTarget.SelectedItem as string; if (t != null) Prefs.Set("toolTarget", t); };
            Find<Button>("ToolRefresh").Click += (s, e) => { LoadTargets(); LoadMockTargets(); };
            Find<Button>("ToolCheck").Click += (s, e) => RunChecks(SelectedTarget());
            Bind(Find<CheckBox>("CheckOnBuild"), "checkOnBuild", true);
            Bind(Find<CheckBox>("GitOnBuild"), "gitOnBuild", false);
            Bind(Find<CheckBox>("PackBump"), "packBump", false);
            Find<Button>("GitCommit").Click += (s, e) => Try(() => { var t = SelectedTarget(); if (t != null) Say(GitTool.Commit(t, "Commit from Framesmith Companion")); });
            var packDir = Find<TextBox>("PackDir");
            packDir.Text = Prefs.Get("packDir", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Framesmith Packages"));
            packDir.LostFocus += (s, e) => Prefs.Set("packDir", packDir.Text);
            Find<Button>("PackBrowse").Click += (s, e) =>
            {
                using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Where release zips go" })
                    if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { packDir.Text = d.SelectedPath; Prefs.Set("packDir", d.SelectedPath); }
            };
            Find<Button>("PackOpen").Click += (s, e) => { Directory.CreateDirectory(packDir.Text); System.Diagnostics.Process.Start("explorer.exe", "\"" + packDir.Text + "\""); };
            Find<Button>("PackZip").Click += (s, e) => Try(() =>
            {
                var t = SelectedTarget();
                if (t == null) return;
                if (Find<CheckBox>("PackBump").IsChecked == true)
                {
                    var toc = Toc.TocFile(t);
                    var v = toc != null ? Toc.BumpVersion(toc) : null;
                    Say(v != null ? "version bumped to " + v : "warning: no ## Version x.y.z to bump");
                }
                Say("packaged " + Packager.Zip(t, packDir.Text));
            });
            Find<Button>("NewCreate").Click += (s, e) => Try(() =>
            {
                var name = Find<TextBox>("NewName").Text.Trim();
                var dir = Templates.NewAddon(addOnsBox.Text, name, Toc.GameInterface(GameRoot()), null);
                Say("created " + dir + " (restart the game once so it sees a new addon)");
                LoadTargets();
                toolTarget.SelectedItem = name;
                if (openCodeBox.IsChecked == true) Editors.Open(editorBox.SelectedItem as Editor, dir);
            });
            var texSize = Find<ComboBox>("TexSize");
            foreach (var z in new[] { "Auto", "16", "32", "64", "128", "256", "512" }) texSize.Items.Add(z);
            texSize.SelectedIndex = 0;
            Find<Button>("TexPick").Click += (s, e) => Try(() =>
            {
                var t = SelectedTarget();
                if (t == null) return;
                var d = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif", Title = "Image to turn into a game texture" };
                if (d.ShowDialog(win) != true) return;
                var outPath = Path.Combine(t, "Media", Path.GetFileNameWithoutExtension(d.FileName) + ".tga");
                for (int i = 2; File.Exists(outPath); i++) outPath = Path.Combine(t, "Media", Path.GetFileNameWithoutExtension(d.FileName) + i + ".tga");
                int size; int.TryParse(texSize.SelectedItem as string, out size);
                Say("texture " + Tga.Convert(d.FileName, outPath, size) + "  ->  \"Interface\\AddOns\\" + Path.GetFileName(t) + "\\Media\\" + Path.GetFileNameWithoutExtension(outPath) + "\"");
            });

            // ---- Data
            dataFile = Find<ComboBox>("DataFile");
            dataTree = Find<TreeView>("DataTree");
            dataFile.SelectionChanged += (s, e) => LoadData();
            Find<Button>("DataReload").Click += (s, e) => LoadData();
            var find = Find<TextBox>("DataFind");
            find.TextChanged += (s, e) => Later("dataFind", 300, ShowData);
            Find<Button>("DataCopy").Click += (s, e) =>
            {
                var it = dataTree.SelectedItem as TreeViewItem;
                if (it != null) try { Clipboard.SetText(LuaText(it.Tag, 0)); Say("copied"); } catch { }
            };
            backupList = Find<ListView>("BackupList");
            Find<Button>("BackupRestore").Click += (s, e) => Try(() =>
            {
                var b = backupList.SelectedItem as Backup;
                if (b == null) return;
                if (MessageBox.Show(win, "Put " + b.Folder + " back the way it was at " + b.When + "?\n\nWhat's there now gets its own backup first.", "Framesmith Companion", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                Say(Backups.Restore(b, addOnsBox.Text));
                LoadBackups();
            });
            Find<Button>("BackupOpen").Click += (s, e) => { var b = backupList.SelectedItem as Backup; if (b != null) System.Diagnostics.Process.Start("explorer.exe", "\"" + b.Path + "\""); };
            Find<Button>("BackupDelete").Click += (s, e) => Try(() =>
            {
                var b = backupList.SelectedItem as Backup;
                if (b == null) return;
                if (MessageBox.Show(win, "Delete the backup of " + b.Folder + " from " + b.When + "? This can't be undone.", "Framesmith Companion", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
                Directory.Delete(b.Path, true);
                Say("deleted backup " + Path.GetFileName(b.Path));
                LoadBackups();
            });
            SetupMock();
            // RefreshAdvanced runs from Run() once the game paths are filled in
        }

        void RefreshAdvanced()
        {
            LoadErrors();
            WatchErrors();
            LoadTargets();
            LoadMockTargets();
            FindMockTools();
            LoadDataFiles();
            LoadBackups();
        }

        void Bind(CheckBox box, string pref, bool def)
        {
            box.IsChecked = Prefs.On(pref, def);
            box.Checked += (s, e) => Prefs.Set(pref, true);
            box.Unchecked += (s, e) => Prefs.Set(pref, false);
        }

        void Try(Action fn) { try { fn(); } catch (Exception ex) { Say("error: " + ex.Message); } }

        // ------------------------------------------------------------------ Errors
        string SavedFolder() { try { return Path.GetDirectoryName(savedBox.Text); } catch { return null; } }

        void LoadErrors()
        {
            try { allErrors = Errors.Read(GameRoot(), SavedFolder()); }
            catch (Exception ex) { allErrors = new List<GameError>(); Say("couldn't read errors: " + ex.Message); }
            errorCount = allErrors.Count;
            ShowErrors();
        }

        void ShowErrors()
        {
            if (errList == null) return;
            var q = Find<TextBox>("ErrFilter").Text.Trim();
            var shown = allErrors.Where(x => q.Length == 0 ||
                (x.Addon ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (x.Where ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (x.Message ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            errList.ItemsSource = shown;
            Find<TextBlock>("ErrCount").Text = shown.Count + " of " + allErrors.Count + (allErrors.Count == 0 ? "  (none saved: errors show up here after the game saves them on /reload or logout)" : "");
            Find<TabItem>("ErrorsTab").Header = allErrors.Count > 0 ? "Errors (" + allErrors.Count + ")" : "Errors";
        }

        void ErrorDetail()
        {
            var x = errList.SelectedItem as GameError;
            var box = Find<TextBox>("ErrDetail");
            var sendBtn = Find<Button>("ErrSend");
            sendBtn.IsEnabled = BugReport.CanSend(x);
            sendBtn.ToolTip = x != null && !BugReport.CanSend(x)
                ? "Only errors from Mortarworks addons (Scrollkeeper, Tradekeeper, Bag Painter, WoWSims Gear Sync, Framesmith) go to the Mortarworks Discord. For other addons, ask their authors."
                : "Send this error to the Mortarworks Discord (that addon's #bugs channel). You see exactly what goes first.";
            if (x == null) { box.Text = ""; return; }
            var sb = new StringBuilder();
            sb.AppendLine(x.Message);
            sb.AppendLine();
            sb.AppendLine("from " + x.Source + (x.Count > 1 ? ", " + x.Count + " times" : "") + (x.When.Length > 0 ? ", last " + x.When : ""));
            if (x.File != null) sb.AppendLine(x.File + ":" + x.Line);
            if (!string.IsNullOrEmpty(x.Stack)) { sb.AppendLine(); sb.AppendLine(x.Stack); }
            box.Text = sb.ToString();
        }

        void OpenError()
        {
            var x = errList.SelectedItem as GameError;
            if (x == null) return;
            if (x.File == null) { Say("this error doesn't name a file in your AddOns folder"); return; }
            if (!Editors.OpenAt(editorBox.SelectedItem as Editor, x.File, x.Line)) Say("couldn't open " + x.File + " (pick an IDE on the Build tab)");
            else Say("opened " + Path.GetFileName(x.File) + ":" + x.Line);
        }

        // "Send to Discord": show exactly what goes, take an optional note, send it in the background.
        void SendError()
        {
            var x = errList.SelectedItem as GameError;
            if (!BugReport.CanSend(x)) return;
            var version = BugReport.AddonVersion(addOnsBox.Text, x.Addon);

            var dlg = new Window
            {
                Title = "Send to the Mortarworks Discord", Owner = win, Width = 620, Height = 460,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.CanResizeWithGrip,
                Background = win.Background, Foreground = win.Foreground,
            };
            var root = new DockPanel { Margin = new Thickness(14) };
            var head = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
                Text = "This goes to #bugs for " + x.Addon + (version != null ? " " + version : "") +
                       " on the Mortarworks Discord, where the addon's author and helpers see it. Only the text below is sent, plus how often it happened. Nothing about you or your PC.",
            };
            DockPanel.SetDock(head, Dock.Top);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            DockPanel.SetDock(buttons, Dock.Bottom);
            var send = new Button { Content = "Send", IsDefault = true, MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 90 };
            buttons.Children.Add(send); buttons.Children.Add(cancel);
            var noteLabel = new TextBlock { Text = "What were you doing when it happened? (optional)", Margin = new Thickness(0, 10, 0, 4) };
            var note = new TextBox { Height = 60, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MaxLength = 800 };
            var bottom = new StackPanel();
            bottom.Children.Add(noteLabel); bottom.Children.Add(note);
            DockPanel.SetDock(bottom, Dock.Bottom);
            var preview = new TextBox
            {
                Text = BugReport.Text(x), IsReadOnly = true, TextWrapping = TextWrapping.Wrap, FontFamily = new System.Windows.Media.FontFamily("Consolas"),
                FontSize = 12, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
            root.Children.Add(head); root.Children.Add(buttons); root.Children.Add(bottom); root.Children.Add(preview);
            dlg.Content = root;
            send.Click += (s, e) => { dlg.DialogResult = true; };
            if (dlg.ShowDialog() != true) return;

            var noteText = note.Text;
            Say("sending the error to the Mortarworks Discord...");
            System.Threading.Tasks.Task.Run(() =>
            {
                string msg;
                try { msg = "sent to " + BugReport.Send(x, version, noteText) + " on the Mortarworks Discord. Thanks!"; }
                catch (Exception ex) { msg = "error: couldn't send it: " + ex.Message; }
                win.Dispatcher.BeginInvoke(new Action(() => Say(msg)));
            });
        }

        void WatchErrors()
        {
            if (errWatcher != null) { errWatcher.Dispose(); errWatcher = null; }
            var dir = SavedFolder();
            if (dir == null || !Directory.Exists(dir)) return;
            errWatcher = new FileSystemWatcher(dir, "*.lua") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size };
            errWatcher.Changed += (s, e) => Later("errors", 1500, () => { int before = errorCount; LoadErrors(); if (errorCount > before) Say((errorCount - before) + " new error(s) saved by the game"); LoadDataFiles(); });
            errWatcher.EnableRaisingEvents = true;
        }

        // ------------------------------------------------------------------ Tools
        void LoadTargets()
        {
            if (toolTarget == null) return;
            var keep = toolTarget.SelectedItem as string ?? Prefs.Get("toolTarget", null);
            toolTarget.Items.Clear();
            if (!Directory.Exists(addOnsBox.Text)) return;
            foreach (var d in Directory.GetDirectories(addOnsBox.Text).Select(Path.GetFileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
                if (!d.StartsWith("Blizzard_", StringComparison.OrdinalIgnoreCase)) toolTarget.Items.Add(d);
            var sel = exportList.SelectedItem as Export;
            if (keep != null && toolTarget.Items.Contains(keep)) toolTarget.SelectedItem = keep;
            else if (sel != null && toolTarget.Items.Contains(sel.Folder)) toolTarget.SelectedItem = sel.Folder;
            else
            {
                // newest built export that's a folder here, else the first addon
                var built = exportList.Items.OfType<Export>().Where(x => x.Kind == "addon" && toolTarget.Items.Contains(x.Folder)).Select(x => x.Folder).FirstOrDefault();
                if (built != null) toolTarget.SelectedItem = built;
                else if (toolTarget.Items.Count > 0) toolTarget.SelectedIndex = 0;
            }
        }

        string SelectedTarget()
        {
            var t = toolTarget == null ? null : toolTarget.SelectedItem as string;
            if (t == null) { Say("pick an addon on the Tools tab first"); return null; }
            return Path.Combine(addOnsBox.Text, t);
        }

        // TOC + Lua checks; every problem goes to the output log. Returns the error count.
        int RunChecks(string addonDir)
        {
            if (addonDir == null || !Directory.Exists(addonDir)) return 0;
            var name = Path.GetFileName(addonDir);
            var issues = new List<string>();
            try
            {
                issues.AddRange(Toc.Check(addonDir, Toc.GameInterface(GameRoot())));
                foreach (var f in Directory.GetFiles(addonDir, "*.lua", SearchOption.AllDirectories))
                {
                    var rel = f.Substring(addonDir.Length + 1);
                    if (rel.StartsWith("Libs\\", StringComparison.OrdinalIgnoreCase) || Toc.DevOnly(rel)) continue;
                    foreach (var p in Lint.Check(f)) issues.Add("error: " + Path.GetDirectoryName(rel).Replace("\\", "/") + (rel.Contains("\\") ? "/" : "") + p);
                }
            }
            catch (Exception ex) { issues.Add("error: check stopped: " + ex.Message); }
            foreach (var i in issues) Log(name + ": " + i);
            int errs = issues.Count(i => i.StartsWith("error"));
            int warns = issues.Count - errs;
            Say("check " + name + ": " + (issues.Count == 0 ? "clean" : errs + " error(s), " + warns + " warning(s)"));
            return errs;
        }

        // Advanced mode, after a build: checks, then git
        void AfterBuild(string folder)
        {
            if (!advanced) return;
            var dir = Path.Combine(addOnsBox.Text, folder);
            if (Prefs.On("checkOnBuild", true)) RunChecks(dir);
            if (Prefs.On("gitOnBuild", false)) Try(() => Say(GitTool.Commit(dir, "Build " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"))));
            if (Prefs.On("mockOnBuild", false)) RunMock(dir);
            LoadBackups();
        }

        // ------------------------------------------------------------------ Data
        class SvFile
        {
            public string Path, Label;
            public override string ToString() { return Label; }
        }

        void LoadDataFiles()
        {
            if (dataFile == null) return;
            var keep = dataFile.SelectedItem as SvFile;
            var keepPath = keep != null ? keep.Path : Prefs.Get("dataFile", null);
            var list = new List<SvFile>();
            var sv = SavedFolder();
            if (sv != null && Directory.Exists(sv))
            {
                var account = Directory.GetParent(sv).FullName;
                foreach (var f in Directory.GetFiles(sv, "*.lua"))
                    list.Add(new SvFile { Path = f, Label = "account: " + System.IO.Path.GetFileNameWithoutExtension(f) });
                foreach (var realm in Directory.GetDirectories(account))
                    foreach (var ch in Directory.GetDirectories(realm))
                    {
                        var csv = System.IO.Path.Combine(ch, "SavedVariables");
                        if (!Directory.Exists(csv)) continue;
                        foreach (var f in Directory.GetFiles(csv, "*.lua"))
                            list.Add(new SvFile { Path = f, Label = System.IO.Path.GetFileName(ch) + "-" + System.IO.Path.GetFileName(realm) + ": " + System.IO.Path.GetFileNameWithoutExtension(f) });
                    }
            }
            dataFile.ItemsSource = list;
            var again = list.FirstOrDefault(x => string.Equals(x.Path, keepPath, StringComparison.OrdinalIgnoreCase)) ??
                        list.FirstOrDefault(x => string.Equals(x.Path, savedBox.Text, StringComparison.OrdinalIgnoreCase)) ?? list.FirstOrDefault();
            if (again != null) dataFile.SelectedItem = again;
        }

        void LoadData()
        {
            var f = dataFile.SelectedItem as SvFile;
            dataTop = null;
            if (f == null) { dataTree.Items.Clear(); return; }
            Prefs.Set("dataFile", f.Path);
            try { dataTop = LuaReader.ReadFile(Text.Read(f.Path)); }
            catch (Exception ex) { Say("couldn't read " + System.IO.Path.GetFileName(f.Path) + ": " + ex.Message); }
            ShowData();
        }

        void ShowData()
        {
            dataTree.Items.Clear();
            if (dataTop == null) return;
            var q = Find<TextBox>("DataFind").Text.Trim();
            if (q.Length < 2)
            {
                foreach (var kv in dataTop.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase)) dataTree.Items.Add(Node(kv.Key, kv.Value));
                return;
            }
            // search: a flat list of matching paths
            var hits = new List<KeyValuePair<string, object>>();
            foreach (var kv in dataTop) Search(kv.Key, kv.Value, q, hits, 0);
            foreach (var h in hits) dataTree.Items.Add(Node(h.Key, h.Value));
            if (hits.Count >= 300) dataTree.Items.Add(new TreeViewItem { Header = "... more (first 300 shown)" });
            if (hits.Count == 0) dataTree.Items.Add(new TreeViewItem { Header = "no matches" });
        }

        static void Search(string path, object v, string q, List<KeyValuePair<string, object>> hits, int depth)
        {
            if (hits.Count >= 300 || depth > 12) return;
            var t = v as Dictionary<object, object>;
            var last = path.Substring(path.LastIndexOf('.') + 1);
            if (last.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || (t == null && v != null && Scalar(v).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0))
                hits.Add(new KeyValuePair<string, object>(path, v));
            if (t != null) foreach (var kv in t) Search(path + "." + KeyText(kv.Key), kv.Value, q, hits, depth + 1);
        }

        TreeViewItem Node(string key, object v)
        {
            var t = v as Dictionary<object, object>;
            var item = new TreeViewItem { Tag = v, Foreground = (System.Windows.Media.Brush)win.FindResource("TextBrush") };
            if (t == null) { item.Header = key + " = " + Scalar(v); return item; }
            item.Header = key + "  {" + t.Count + "}";
            if (t.Count > 0)
            {
                item.Items.Add("...");
                item.Expanded += (s, e) =>
                {
                    if (!(item.Items.Count == 1 && item.Items[0] is string)) return;
                    item.Items.Clear();
                    int n = 0;
                    foreach (var kv in t.OrderBy(k => k.Key is double ? 0 : 1).ThenBy(k => k.Key is double ? (double)k.Key : 0).ThenBy(k => KeyText(k.Key), StringComparer.OrdinalIgnoreCase))
                    {
                        if (n++ >= 2000) { item.Items.Add(new TreeViewItem { Header = "... " + (t.Count - 2000) + " more" }); break; }
                        item.Items.Add(Node(KeyText(kv.Key), kv.Value));
                    }
                };
            }
            return item;
        }

        static string KeyText(object k) { return k is double ? ((double)k).ToString(CultureInfo.InvariantCulture) : (k ?? "").ToString(); }

        static string Scalar(object v)
        {
            if (v == null) return "nil";
            if (v is string) { var s = (string)v; return Text.Quote(s.Length > 200 ? s.Substring(0, 200) + "..." : s); }
            if (v is bool) return (bool)v ? "true" : "false";
            if (v is double) return ((double)v).ToString(CultureInfo.InvariantCulture);
            return v.ToString();
        }

        // a value as Lua text (Copy value)
        static string LuaText(object v, int depth)
        {
            var t = v as Dictionary<object, object>;
            if (t == null) return v is string ? Text.Quote((string)v) : Scalar(v);
            if (depth > 20) return "{ ... }";
            var pad = new string(' ', (depth + 1) * 2);
            var sb = new StringBuilder("{\n");
            foreach (var kv in t)
                sb.Append(pad).Append(kv.Key is double ? "[" + KeyText(kv.Key) + "]" : "[" + Text.Quote(KeyText(kv.Key)) + "]").Append(" = ").Append(LuaText(kv.Value, depth + 1)).Append(",\n");
            return sb.Append(new string(' ', depth * 2)).Append("}").ToString();
        }

        // ------------------------------------------------------------------ Backups
        void LoadBackups()
        {
            if (backupList == null) return;
            try { backupList.ItemsSource = Backups.All(); } catch { }
        }
    }
}
