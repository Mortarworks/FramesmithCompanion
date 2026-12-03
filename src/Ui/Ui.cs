// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// Loads the .xaml files and pictures built into the exe (build.ps1 embeds them).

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
    public static class Ui
    {
        // Pictures built into the exe from assets\ (build.ps1 embeds them as Framesmith.Assets.<file>)
        static Stream Asset(string file) { return typeof(Ui).Assembly.GetManifestResourceStream("Framesmith.Assets." + file); }

        // The Framesmith icon at tray size (falls back to the exe's own icon)
        public static System.Drawing.Icon TrayIcon()
        {
            try
            {
                using (var s = Asset("framesmith.ico"))
                    if (s != null) return new System.Drawing.Icon(s, System.Windows.Forms.SystemInformation.SmallIconSize);
            }
            catch { }
            try { return System.Drawing.Icon.ExtractAssociatedIcon(Updates.ExePath); } catch { return System.Drawing.SystemIcons.Application; }
        }

        // The Framesmith icon as a picture for the windows (header logo)
        public static System.Windows.Media.ImageSource Logo()
        {
            using (var s = Asset("framesmith-128.png"))
            {
                if (s == null) return null;
                var b = new System.Windows.Media.Imaging.BitmapImage();
                b.BeginInit();
                b.StreamSource = s;
                b.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                b.EndInit();
                b.Freeze();
                return b;
            }
        }

        public static object Load(string name)
        {
            using (var s = typeof(Ui).Assembly.GetManifestResourceStream("Framesmith.Ui." + name + ".xaml"))
            {
                if (s == null) throw new InvalidOperationException("Missing " + name + ".xaml in the exe");
                return XamlReader.Load(s);
            }
        }
    }
}
