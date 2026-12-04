// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// The window: Exports tab.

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
        // ---------------- Exports ----------------
        void ReloadExports()
        {
            exportList.ItemsSource = null;
            if (!File.Exists(savedBox.Text)) { Say("No Framesmith saved data yet: save an export in game and /reload."); return; }
            List<Export> list;
            try { list = Exports.Read(savedBox.Text); }
            catch (Exception ex) { Say("Couldn't read the saved data: " + ex.Message); return; }
            exportList.ItemsSource = list;
            if (list.Count > 0) exportList.SelectedIndex = 0;
            Say(list.Count + " export(s) in " + savedBox.Text);
            if (autoWrite.IsChecked != true || quiet) return;
            // only exports saved since the last time: what was written is remembered across starts
            // (the first time, everything already there counts as written)
            bool first = Prefs.Get("autoWritten", null) == null;
            foreach (var x in list)
                if (x.Kind == "addon" && autoWritten.Add(WrittenKey(x)) && !first)
                {
                    try { Say(WriteExport(x)); } catch (Exception ex) { Say(ex.Message); }
                }
            RememberWritten(list);
        }

        static string WrittenKey(Export x) { return x.Folder + "|" + x.At.Ticks; }

        // Saves what was written, keeping only exports still in the saved data
        void RememberWritten(IEnumerable<Export> list)
        {
            var now = new HashSet<string>(list.Select(WrittenKey));
            autoWritten.IntersectWith(now);
            Prefs.SetSet("autoWritten", autoWritten);
        }

        string WriteExport(Export x)
        {
            var r = Exports.Write(x, addOnsBox.Text);
            string design;
            if (x.Files.TryGetValue("Design.lua", out design)) lastHash[x.Folder] = Text.Hash(design.Replace("\r\n", "\n").Replace("\n", "\r\n"));
            ScanDesigns();
            AfterBuild(x.Folder);
            if (openCodeBox.IsChecked == true)
            {
                var ed = editorBox.SelectedItem as Editor;
                if (!Editors.Open(ed, Path.Combine(addOnsBox.Text, x.Folder))) r += " (couldn't open it in your editor)";
                else if (ed != null) r += ", opened in " + ed.Name;
            }
            return r;
        }

        void WatchSaved()
        {
            if (savedWatcher != null) { savedWatcher.Dispose(); savedWatcher = null; }
            if (!File.Exists(savedBox.Text)) return;
            savedWatcher = new FileSystemWatcher(Path.GetDirectoryName(savedBox.Text), "Framesmith.lua");
            savedWatcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size;
            savedWatcher.Changed += (s, e) => Later("saved", 700, ReloadExports);
            savedWatcher.EnableRaisingEvents = true;
        }

        void WriteSelected()
        {
            var x = exportList.SelectedItem as Export;
            if (x == null) return;
            if (!Directory.Exists(addOnsBox.Text)) { Say("Pick the AddOns folder first."); return; }
            if (x.Kind != "addon") { SaveAs(); return; }
            var dir = Path.Combine(addOnsBox.Text, x.Folder);
            if (!Exports.MadeByFramesmith(dir) &&
                MessageBox.Show(win, dir + " already has files Framesmith didn't make. Write over them? (The old files are kept in a backup folder.)",
                    "Framesmith Companion", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try { Say(WriteExport(x) + ". /reload in game."); }
            catch (Exception ex) { Say(ex.Message); }
        }

    }
}
