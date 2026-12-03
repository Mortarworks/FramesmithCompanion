// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// Loads the .xaml files built into the exe (build.ps1 embeds them).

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
