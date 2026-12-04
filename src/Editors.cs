// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// Code editors found on this PC, for opening a written addon.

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
    // ------------------------------------------------------------------
    // Code editors (opening a written addon in your favorite one)
    // ------------------------------------------------------------------
    public class Editor
    {
        public string Id, Name, Exe;
        public bool Folders = true;      // opens a folder (else the addon's main .lua file)
        public string Args = "\"{0}\"";
        public override string ToString() { return Name; }
    }

    public static class Editors
    {
        public const string GetVsCode = "https://code.visualstudio.com/";

        // id, name, exe, places under %LOCALAPPDATA%\Programs / Program Files, command on PATH, opens folders, args
        static readonly string[][] Known =
        {
            new[] { "vscode", "Visual Studio Code", "Code.exe", @"Microsoft VS Code", "code.cmd", "1", "\"{0}\"" },
            new[] { "cursor", "Cursor", "Cursor.exe", @"cursor", "cursor.cmd", "1", "\"{0}\"" },
            new[] { "windsurf", "Windsurf", "Windsurf.exe", @"Windsurf", "windsurf.cmd", "1", "\"{0}\"" },
            new[] { "vscodium", "VSCodium", "VSCodium.exe", @"VSCodium", "codium.cmd", "1", "\"{0}\"" },
            new[] { "insiders", "VS Code Insiders", "Code - Insiders.exe", @"Microsoft VS Code Insiders", "code-insiders.cmd", "1", "\"{0}\"" },
            new[] { "zed", "Zed", "Zed.exe", @"Zed", "zed.exe", "1", "\"{0}\"" },
            new[] { "sublime", "Sublime Text", "sublime_text.exe", @"Sublime Text|Sublime Text 3|Sublime Text 4", "subl.exe", "1", "\"{0}\"" },
            new[] { "notepadpp", "Notepad++", "notepad++.exe", @"Notepad++", "notepad++.exe", "1", "-openFoldersAsWorkspace \"{0}\"" },
        };

        // Every known editor on this PC (Notepad always), in the order above
        public static List<Editor> Installed()
        {
            var list = new List<Editor>();
            var bases = new List<string>();
            var local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
            if (!string.IsNullOrEmpty(local)) bases.Add(Path.Combine(local, "Programs"));
            foreach (var env in new[] { "ProgramFiles", "ProgramW6432", "ProgramFiles(x86)" })
            {
                var b = Environment.GetEnvironmentVariable(env);
                if (!string.IsNullOrEmpty(b) && !bases.Contains(b)) bases.Add(b);
            }
            var path = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var k in Known)
            {
                string exe = null;
                foreach (var b in bases)
                    foreach (var dir in k[3].Split('|'))
                    {
                        var f = Path.Combine(b, dir, k[2]);
                        if (exe == null && File.Exists(f)) exe = f;
                    }
                // on PATH: the command sits in the install folder or a bin folder under it
                foreach (var p in path)
                {
                    if (exe != null) break;
                    try
                    {
                        if (!File.Exists(Path.Combine(p, k[4]))) continue;
                        for (var d = new DirectoryInfo(p); d != null && exe == null; d = d.Parent)
                        {
                            var f = Path.Combine(d.FullName, k[2]);
                            if (File.Exists(f)) exe = f;
                            if (d.FullName.Length <= 3) break;
                        }
                    }
                    catch { }
                }
                if (exe != null) list.Add(new Editor { Id = k[0], Name = k[1], Exe = exe, Folders = k[5] == "1", Args = k[6] });
            }
            var np = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe");
            if (File.Exists(np)) list.Add(new Editor { Id = "notepad", Name = "Notepad", Exe = np, Folders = false });
            return list;
        }

        public static Editor Custom(string exe)
        {
            return new Editor { Id = "custom", Name = Path.GetFileNameWithoutExtension(exe) + " (yours)", Exe = exe };
        }

        // Opens an addon folder (or its main .lua for editors that only take files)
        public static bool Open(Editor e, string folder)
        {
            if (e == null || !File.Exists(e.Exe)) return false;
            folder = folder.TrimEnd('\\');
            var target = folder;
            if (!e.Folders)
            {
                var main = Path.Combine(folder, Path.GetFileName(folder) + ".lua");
                if (!File.Exists(main)) main = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.lua").FirstOrDefault() : null;
                if (main == null) return false;
                target = main;
            }
            try { System.Diagnostics.Process.Start(e.Exe, string.Format(e.Args, target)); return true; }
            catch { return false; }
        }

        // Opens one file at a line (the Errors tab). Each editor has its own way to say the line.
        public static bool OpenAt(Editor e, string file, int line)
        {
            if (e == null || !File.Exists(e.Exe) || !File.Exists(file)) return false;
            if (line < 1) line = 1;
            string args;
            switch (e.Id)
            {
                case "vscode": case "cursor": case "windsurf": case "vscodium": case "insiders":
                    // the addon folder too, so the file opens inside its workspace
                    args = "\"" + Path.GetDirectoryName(file) + "\" -g \"" + file + ":" + line + "\""; break;
                case "zed": case "sublime": args = "\"" + file + ":" + line + "\""; break;
                case "notepadpp": args = "-n" + line + " \"" + file + "\""; break;
                default: args = "\"" + file + "\""; break;
            }
            try { System.Diagnostics.Process.Start(e.Exe, args); return true; }
            catch { return false; }
        }
    }

}
