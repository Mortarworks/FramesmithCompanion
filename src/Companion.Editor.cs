// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// The window: picking a code editor and opening addons in it.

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
        // ---------------- Code editor ----------------
        bool HasVsCode() { return editorBox.Items.OfType<Editor>().Any(e => e.Id == "vscode"); }

        void LoadEditors()
        {
            var list = Editors.Installed();
            var custom = Prefs.Get("editorPath", "");
            if (custom != "" && File.Exists(custom)) list.Add(Editors.Custom(custom));
            editorBox.ItemsSource = list;
            var want = Prefs.Get("editor", "");
            editorBox.SelectedItem = list.FirstOrDefault(e => e.Id == want) ?? list.FirstOrDefault();
            Find<Button>("GetCode").Visibility = HasVsCode() ? Visibility.Collapsed : Visibility.Visible;
        }

        void BrowseEditor()
        {
            var d = new OpenFileDialog { Filter = "Programs|*.exe", Title = "Your code editor" };
            if (d.ShowDialog(win) != true) return;
            Prefs.Set("editorPath", d.FileName);
            Prefs.Set("editor", "custom");
            LoadEditors();
        }

        // Opens an addon in the picked editor; says once that VS Code is worth getting when it's missing
        bool OpenIn(string folder)
        {
            var ed = editorBox.SelectedItem as Editor;
            if (!Editors.Open(ed, folder)) { Say("Couldn't open it in " + (ed != null ? ed.Name : "an editor") + ". Pick one under Code editor."); return false; }
            if (!HasVsCode() && !toldAboutCode)
            {
                toldAboutCode = true;
                Say("Opened in " + ed.Name + ". Tip: VS Code is free and a beast for addon work (Get VS Code, next to Code editor).");
            }
            return true;
        }

        // Opens the picked export's folder (the AddOns folder when it isn't written yet)
        void OpenInEditor()
        {
            var x = exportList.SelectedItem as Export;
            var dir = x != null ? Path.Combine(addOnsBox.Text, x.Folder) : addOnsBox.Text;
            if (!Directory.Exists(dir)) dir = addOnsBox.Text;
            if (!Directory.Exists(dir)) { Say("Pick the AddOns folder first."); return; }
            OpenIn(dir);
        }

        void SaveAs()
        {
            var x = exportList.SelectedItem as Export;
            if (x == null) return;
            var lua = x.Files.Keys.FirstOrDefault(k => k.EndsWith(".lua") && k != "Design.lua");
            if (lua == null) return;
            var d = new SaveFileDialog { FileName = Path.GetFileName(lua), Filter = "Lua|*.lua" };
            if (d.ShowDialog(win) == true)
            {
                File.WriteAllText(d.FileName, x.Files[lua].Replace("\r\n", "\n").Replace("\n", "\r\n"), Text.Utf8);
                Say("Saved " + d.FileName);
            }
        }

    }
}
