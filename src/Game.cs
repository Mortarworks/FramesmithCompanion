// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// Finds World of Warcraft Forever and its saved data.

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
    // Finding the game
    // ------------------------------------------------------------------
    public static class Game
    {
        public static string FindRoot()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            for (var d = dir; d != null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "WTF")) && Directory.Exists(Path.Combine(d.FullName, "Interface"))) return d.FullName;
            var tries = new List<string>();
            foreach (var key in new[] { @"SOFTWARE\WOW6432Node\Blizzard Entertainment\World of Warcraft", @"SOFTWARE\Blizzard Entertainment\World of Warcraft" })
            {
                try
                {
                    using (var k = Registry.LocalMachine.OpenSubKey(key))
                    {
                        var path = k == null ? null : k.GetValue("InstallPath") as string;
                        if (!string.IsNullOrEmpty(path))
                        {
                            var parent = Directory.GetParent(path.TrimEnd('\\'));
                            if (parent != null) tries.Add(Path.Combine(parent.FullName, "_forever_"));
                            tries.Add(path);
                        }
                    }
                }
                catch { }
            }
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.DriveType != DriveType.Fixed) continue;
                tries.Add(Path.Combine(drive.Name, @"Program Files (x86)\World of Warcraft\_forever_"));
                tries.Add(Path.Combine(drive.Name, @"Program Files\World of Warcraft\_forever_"));
                tries.Add(Path.Combine(drive.Name, @"World of Warcraft\_forever_"));
                tries.Add(Path.Combine(drive.Name, @"Games\World of Warcraft\_forever_"));
            }
            foreach (var t in tries) if (Directory.Exists(Path.Combine(t, "WTF"))) return t;
            return null;
        }

        public static List<string> SavedFiles(string root)
        {
            var list = new List<string>();
            var acc = Path.Combine(root ?? "", "WTF", "Account");
            if (!Directory.Exists(acc)) return list;
            foreach (var a in Directory.GetDirectories(acc))
            {
                var f = Path.Combine(a, "SavedVariables", "Framesmith.lua");
                if (File.Exists(f)) list.Add(f);
            }
            list.Sort((x, y) => File.GetLastWriteTime(y).CompareTo(File.GetLastWriteTime(x)));
            return list;
        }
    }

}
