// Framesmith by generalwrex. Created 2026-12-04.
// Read the LICENSE file before using any of this code.
// Everything the companion uses from outside itself, whether this PC has it, and where to get it.
// .NET Framework 4.5+ is the only hard need (zips, TLS 1.2 for GitHub); the rest are per feature.
// Only .NET 4.0 APIs in this file: it runs before anything that would need 4.5.

using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace Framesmith
{
    public class Dep
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool Ok { get; set; }
        public bool Required { get; set; }
        public string Have { get; set; }      // what was found (version or path), or why not
        public string Need { get; set; }      // what it's for / what version
        public string Url { get; set; }       // where to get it
        public string UrlText { get; set; }
    }

    public static class Deps
    {
        public const int NeedRelease = 378389;   // .NET Framework 4.5
        public const int GoodRelease = 528040;   // 4.8 (Windows 10 May 2019 and newer ship it)
        public const string NetUrl = "https://dotnet.microsoft.com/download/dotnet-framework";
        public const string GitUrl = "https://git-scm.com/downloads/win";
        public const string NodeUrl = "https://nodejs.org/en/download";
        public const string MockeryUrl = "https://github.com/generalwrex/AddonMockeryForever/releases";
        public const string EditorUrl = "https://code.visualstudio.com/";
        public const string FramesmithUrl = "https://www.curseforge.com/wow/addons/framesmith";

        // the "Release" number of the installed .NET Framework 4.x; 0 = not found.
        // FRAMESMITH_TEST_NET_RELEASE fakes it (tests).
        public static int NetRelease()
        {
            var fake = Environment.GetEnvironmentVariable("FRAMESMITH_TEST_NET_RELEASE");
            int f;
            if (!string.IsNullOrEmpty(fake) && int.TryParse(fake, out f)) return f;
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using (var hk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                    using (var k = hk.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                    {
                        var v = k == null ? null : k.GetValue("Release");
                        if (v is int && (int)v > 0) return (int)v;
                    }
                }
                catch { }
            }
            return 0;
        }

        // Microsoft's table: the smallest Release number of each version
        public static string NetName(int release)
        {
            if (release <= 0) return "4.0 or not found";
            var table = new[] { 533320, 528040, 461808, 461308, 460798, 394802, 394254, 393295, 379893, 378675, 378389 };
            var names = new[] { "4.8.1", "4.8", "4.7.2", "4.7.1", "4.7", "4.6.2", "4.6.1", "4.6", "4.5.2", "4.5.1", "4.5" };
            for (int i = 0; i < names.Length; i++) if (release >= table[i]) return names[i];
            return "4.0";
        }

        public static bool NetOk() { return NetRelease() >= NeedRelease; }

        public static Dep Net()
        {
            var r = NetRelease();
            var d = new Dep { Id = "net", Name = ".NET Framework", Required = true, Url = NetUrl, UrlText = "Get .NET Framework",
                Need = "4.5 or newer needed, 4.8 recommended (Windows 10 and 11 already have it)" };
            d.Ok = r >= NeedRelease;
            d.Have = NetName(r) + (r > 0 ? " (release " + r + ")" : "");
            if (d.Ok && r < GoodRelease) d.Have += ", works, 4.8 is better";
            return d;
        }

        public static string GitVersion(string git)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(git, "--version") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                using (var p = System.Diagnostics.Process.Start(psi)) { var v = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(5000); return v.Replace("git version ", ""); }
            }
            catch { return null; }
        }

        // everything; mockeryMine = the Mock tab's own folder setting, gameRoot = the WoW Forever folder in use
        public static List<Dep> All(string mockeryMine, string gameRoot)
        {
            var list = new List<Dep> { Net() };

            var game = !string.IsNullOrEmpty(gameRoot) && Directory.Exists(gameRoot) ? gameRoot : Game.FindRoot();
            list.Add(new Dep { Id = "wow", Name = "WoW Forever", Required = true, Ok = game != null,
                Have = game ?? "not found (point Exports at your SavedVariables and AddOns folders)",
                Need = "the game, for exports, errors and saved data" });

            var addon = game != null ? Path.Combine(game, "Interface", "AddOns", "Framesmith", "Framesmith.toc") : null;
            var addonOk = addon != null && File.Exists(addon);
            list.Add(new Dep { Id = "framesmith", Name = "Framesmith addon", Required = true, Ok = addonOk,
                Have = addonOk ? (Toc.Field(addon, "Version") ?? "installed") : "not in your AddOns folder",
                Need = "the in-game designer this is the companion of", Url = FramesmithUrl, UrlText = "Get Framesmith" });

            var git = GitTool.Exe();
            var gv = git != null ? GitVersion(git) : null;
            list.Add(new Dep { Id = "git", Name = "Git", Ok = git != null, Have = git != null ? (gv ?? "found") + "  " + git : "not found",
                Need = "only for Tools > Git (Advanced)", Url = GitUrl, UrlText = "Get Git" });

            var node = Mock.FindNode();
            var nv = node != null ? Mock.NodeVersion(node) : null;
            list.Add(new Dep { Id = "node", Name = "Node.js", Ok = node != null, Have = node != null ? (nv ?? "found") + "  " + node : "not found (the Mock tab can download it)",
                Need = "only for the Mock tab (Advanced)", Url = NodeUrl, UrlText = "Get Node.js" });

            var mk = Mock.FindMockery(mockeryMine);
            list.Add(new Dep { Id = "mockery", Name = "Addon Mockery Forever", Ok = mk != null,
                Have = mk != null ? (Mock.MockeryVersion(mk) ?? "found") + "  " + mk : "not found (the Mock tab can download it)",
                Need = "only for the Mock tab (Advanced)", Url = MockeryUrl, UrlText = "Get Mockery" });

            var eds = Editors.Installed();
            var best = eds.Count > 0 ? eds[0] : null;
            list.Add(new Dep { Id = "editor", Name = "Code editor", Ok = best != null && best.Id != "notepad",
                Have = best != null ? string.Join(", ", eds.ConvertAll(e => e.Name).ToArray()) : "none found",
                Need = "to open your addons (Notepad works, a real editor is nicer)", Url = EditorUrl, UrlText = "Get VS Code" });
            return list;
        }
    }
}
