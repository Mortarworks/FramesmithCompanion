// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// Framesmith Companion (WPF): the Windows side of Framesmith.
//  * Exports: reads Framesmith's saved data (WTF\Account\...\SavedVariables\Framesmith.lua) and
//    writes the addons you saved there ("Save for the Windows companion") into Interface\AddOns.
//  * Watching: watches your exported addons' Design.lua. When one changes (you edited it outside
//    the game), it asks in a corner pop-up and sends it to Framesmith's Inbox.lua; the game reads
//    that at the next /reload and Framesmith asks what to do with it.
// Saved data and designs are read as plain table text: nothing in them runs. Built with Windows'
// own C# compiler (build.ps1), no downloads.
//
//  * Updates: asks GitHub for the newest Framesmith and companion releases (Mortarworks/Framesmith,
//    Mortarworks/FramesmithCompanion; no personal info sent), shows a banner when the addon or the
//    companion is older, and can update the companion by itself (the running
//    exe is renamed to .old, the new one put in its place, and .old is deleted at the next start).
//
// Command line (for scripts and tests):
//   FramesmithCompanion.exe --list <Framesmith.lua> --report <out.txt>
//   FramesmithCompanion.exe --write <Framesmith.lua> <AddOns folder> <export folder> --report <out.txt>
//   FramesmithCompanion.exe --preview-check --report <out.txt>   (WebView2 runtime version, or why the previews can't show)
//   FramesmithCompanion.exe --made-by <addon folder> --report <out.txt>   (all files, subfolders too, made by Framesmith?)
//   FramesmithCompanion.exe --send <AddOns folder> <addon folder> --report <out.txt>
//   FramesmithCompanion.exe --link-send <AddOns folder> <kind> [key=value ...] --report <out.txt>   (a message for Framesmith)
//   FramesmithCompanion.exe --link-sync <AddOns folder> <Framesmith.lua> --report <out.txt>        (read Framesmith's messages, say hello)
//   FramesmithCompanion.exe --editors --report <out.txt>                    (code editors found on this PC)
//   FramesmithCompanion.exe --version --report <out.txt>
//   FramesmithCompanion.exe --compare <a> <b> --report <out.txt>            (-1, 0 or 1)
//   FramesmithCompanion.exe --release <release.json> [--addon <x.y.z>] [--companion <x.y.z>] --report <out.txt>
//   FramesmithCompanion.exe --url-ok <url> --report <out.txt>
//   FramesmithCompanion.exe --send-error <addon folder> <error.txt> [note] --report <out.txt>
//       (what the Errors tab's "Send to Discord" sends; FRAMESMITH_REPORT_URL points it elsewhere for tests)
//   FramesmithCompanion.exe --check --report <out.txt>                      (asks GitHub now, both repositories)
//   FramesmithCompanion.exe --self-update [--target <exe>] --report <out.txt>  (fetch, download, check, swap)
//   FramesmithCompanion.exe --verify <exe> <release.json> --report <out.txt>   (size, SHA-256, --version)
//   FramesmithCompanion.exe --install <new exe> [--target <exe>] --report <out.txt>  (the swap, no restart)
//   FramesmithCompanion.exe --cleanup [--target <exe>] --report <out.txt>   (deletes leftover .old files)
//   FramesmithCompanion.exe --deps [--game <root>] [--mine <mockery folder>] --report <out.txt>  (.NET, game, git, Node...: ok/missing + link)
//     (FRAMESMITH_TEST_NET_RELEASE fakes the .NET Framework release number)
//   Advanced mode's tools:
//   FramesmithCompanion.exe --toc-check <addon folder> [interface] --report <out.txt>
//   FramesmithCompanion.exe --interface <game root> --report <out.txt>       (16001 from .build.info's 1.60.1)
//   FramesmithCompanion.exe --lint <file.lua> --report <out.txt>             (block/bracket balance)
//   FramesmithCompanion.exe --bump <file.toc> --report <out.txt>             (## Version x.y.z -> x.y.z+1)
//   FramesmithCompanion.exe --package <addon folder> <out folder> --report <out.txt>
//   FramesmithCompanion.exe --tga <image> <out.tga> [size] --report <out.txt>
//   FramesmithCompanion.exe --new-addon <AddOns folder> <Name> [interface] --report <out.txt>
//   FramesmithCompanion.exe --errors <game root> <SavedVariables folder> --report <out.txt>
//   FramesmithCompanion.exe --git-commit <addon folder> <message> --report <out.txt>
//   (FRAMESMITH_DATA moves settings, git repos and downloads somewhere else; FRAMESMITH_SHOT=<png> with
//    FRAMESMITH_SHOT_TAB=<tab name> draws the window into a picture and quits, FRAMESMITH_SHOT_SCREEN=1 copies
//    it from the screen instead: tests\make-shots.ps1 makes the README pictures that way)
//   Addon Mockery Forever:
//   FramesmithCompanion.exe --mock-find [--mine <folder>] --report <out.txt>
//   FramesmithCompanion.exe --mock-download node|mockery --report <out.txt>  (checked against SHA-256)
//   FramesmithCompanion.exe --mock-run <addon folder> [--node exe] [--mockery folder] --report <out.txt>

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
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            WebPreview.Hook();
            if (args.Length > 0 && args[0].StartsWith("--") && args[0] != "--updated" && args[0] != "--tray") return Cli(args);
            if (!Deps.NetOk() && !AskOldNet()) return 1;
            try { new Companion().Run(args); }
            catch (Exception e)
            {
                // a missing framework piece shows up as a load error the first time it's needed
                if (!(e is FileNotFoundException || e is FileLoadException || e is TypeLoadException || e is MissingMethodException)) throw;
                NetHelp("Framesmith Companion couldn't load a part of .NET Framework it needs (" + e.Message + ").");
                return 1;
            }
            return 0;
        }

        // .NET Framework older than 4.5: say so, offer the download page; true = try anyway
        static bool AskOldNet()
        {
            if (Environment.GetEnvironmentVariable("FRAMESMITH_SHOT") != null) return true;
            var r = System.Windows.MessageBox.Show(
                "Framesmith Companion needs .NET Framework 4.5 or newer (4.8 recommended). This PC has " + Deps.NetName(Deps.NetRelease()) + ".\n\n" +
                "Yes: open Microsoft's download page (" + Deps.NetUrl + ")\nNo: try to start anyway\nCancel: quit",
                "Framesmith Companion", System.Windows.MessageBoxButton.YesNoCancel, System.Windows.MessageBoxImage.Warning);
            if (r == System.Windows.MessageBoxResult.Yes) { OpenUrl(Deps.NetUrl); return false; }
            return r == System.Windows.MessageBoxResult.No;
        }

        static void NetHelp(string what)
        {
            var r = System.Windows.MessageBox.Show(what + "\n\nInstalling the newest .NET Framework (4.8) fixes this. Open Microsoft's download page?\n" + Deps.NetUrl,
                "Framesmith Companion", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Error);
            if (r == System.Windows.MessageBoxResult.Yes) OpenUrl(Deps.NetUrl);
        }

        static void OpenUrl(string url) { try { System.Diagnostics.Process.Start(url); } catch { } }

        static string Opt(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static int Cli(string[] args)
        {
            var report = new StringBuilder();
            int code = 0;
            string reportPath = null;
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--report") reportPath = args[i + 1];
            try
            {
                if (args[0] == "--list")
                {
                    foreach (var x in Exports.Read(args[1]))
                    {
                        report.AppendLine(x.Folder + "\t" + x.Kind + "\t" + x.Project + "\t" + x.FileList + "\t" + (Exports.Check(x) ?? "ok"));
                        foreach (var f in x.Files) report.AppendLine("  " + f.Key + " " + f.Value.Length + " chars");
                    }
                }
                else if (args[0] == "--write")
                {
                    var x = Exports.Read(args[1]).FirstOrDefault(e => e.Folder == args[3]);
                    if (x == null) throw new InvalidOperationException("No export named " + args[3]);
                    report.AppendLine(Exports.Write(x, args[2]));
                }
                else if (args[0] == "--preview-check")  // can this PC show web pages inside the companion (WebView2)?
                {
                    var v = WebPreview.RuntimeVersion();
                    report.AppendLine(v != null ? "webview2 " + v : "no webview2: " + WebPreview.Why);
                }
                else if (args[0] == "--made-by")        // <addon folder>: are all its files (subfolders too) Framesmith's?
                {
                    report.AppendLine(Exports.MadeByFramesmith(args[1]) ? "framesmith" : "not framesmith");
                }
                else if (args[0] == "--send")
                {
                    report.AppendLine(Inbox.Send(args[1], args[2]));
                }
                else if (args[0] == "--link-send")      // <AddOns folder> <kind> [key=value ...]
                {
                    var data = new Dictionary<string, object>();
                    for (int i = 3; i < args.Length && !args[i].StartsWith("--"); i++)
                    {
                        var kv = args[i].Split(new[] { '=' }, 2);
                        if (kv.Length == 2) data[kv[0]] = kv[1];
                    }
                    report.AppendLine(Link.Send(args[1], args[2], data) ? "sent" : "no Framesmith there");
                }
                else if (args[0] == "--link-sync")      // <AddOns folder> <Framesmith.lua>
                {
                    LinkState st;
                    foreach (var m in Link.Sync(args[1], args[2], out st))
                        report.AppendLine("got " + m.Id + " " + m.Kind + " " + string.Join(" ", m.Data.Select(kv => kv.Key + "=" + Convert.ToString(kv.Value, CultureInfo.InvariantCulture)).ToArray()));
                    report.AppendLine("framesmith " + (st.Framesmith ?? "-") + " proto " + st.GameProto + " ack " + st.Ack + " waiting " + st.Msgs.Count);
                }
                else if (args[0] == "--editors")
                {
                    foreach (var e in Editors.Installed()) report.AppendLine(e.Id + "\t" + e.Name + "\t" + e.Exe + "\t" + (e.Folders ? "folders" : "files"));
                }
                else if (args[0] == "--toc-check")      // <addon folder> [interface]
                {
                    foreach (var i in Toc.Check(args[1], args.Length > 2 && !args[2].StartsWith("--") ? args[2] : null)) report.AppendLine(i);
                    report.AppendLine("done");
                }
                else if (args[0] == "--interface")      // <game root>
                {
                    report.AppendLine(Toc.GameInterface(args[1]) ?? "unknown");
                }
                else if (args[0] == "--lint")           // <file.lua>
                {
                    foreach (var i in Lint.Check(args[1])) report.AppendLine(i);
                    report.AppendLine("done");
                }
                else if (args[0] == "--bump")           // <file.toc>
                {
                    report.AppendLine(Toc.BumpVersion(args[1]) ?? "none");
                }
                else if (args[0] == "--package")        // <addon folder> <out folder>
                {
                    report.AppendLine(Packager.Zip(args[1], args[2]));
                }
                else if (args[0] == "--tga")            // <image> <out.tga> [size]
                {
                    int size = 0;
                    if (args.Length > 3) int.TryParse(args[3], out size);
                    report.AppendLine(Tga.Convert(args[1], args[2], size));
                }
                else if (args[0] == "--new-addon")      // <AddOns folder> <Name> [interface]
                {
                    report.AppendLine(Templates.NewAddon(args[1], args[2], args.Length > 3 && !args[3].StartsWith("--") ? args[3] : null, null));
                }
                else if (args[0] == "--errors")         // <game root> <SavedVariables folder>
                {
                    foreach (var x in Errors.Read(args[1], args[2])) report.AppendLine(x.Count + "\t" + x.Addon + "\t" + (x.File ?? "-") + ":" + x.Line + "\t" + x.Short);
                    report.AppendLine("done");
                }
                else if (args[0] == "--git-commit")     // <addon folder> <message>
                {
                    report.AppendLine(GitTool.Commit(args[1], args[2]));
                }
                else if (args[0] == "--deps")           // [--game <root>] [--mine <mockery folder>]
                {
                    foreach (var d in Deps.All(Opt(args, "--mine"), Opt(args, "--game")))
                        report.AppendLine(d.Id + "\t" + (d.Ok ? "ok" : d.Required ? "MISSING" : "missing") + "\t" + d.Have + "\t" + (d.Url ?? "-"));
                }
                else if (args[0] == "--mock-find")      // [--mine <folder>] [--no-path]
                {
                    report.AppendLine("node " + (Mock.FindNode() ?? "none"));
                    report.AppendLine("mockery " + (Mock.FindMockery(Opt(args, "--mine")) ?? "none"));
                }
                else if (args[0] == "--mock-download")  // node | mockery
                {
                    Action<string> say = t => report.AppendLine(t);
                    var got = args[1] == "node" ? Mock.DownloadNode(say) : Mock.DownloadMockery(say);
                    report.AppendLine("got " + got);
                    // a fresh Mockery has no API docs: get them now (Node needed; --no-docs skips it)
                    var node = Mock.FindNode();
                    if (args[1] != "node" && !args.Contains("--no-docs") && node != null && !Mock.HasDocs(got))
                        using (var p = System.Diagnostics.Process.Start(Mock.UpdateDocs(node, got)))
                        {
                            var err = p.StandardError.ReadToEndAsync();
                            p.StandardOutput.ReadToEnd();
                            p.WaitForExit();
                            report.AppendLine("docs " + (Mock.HasDocs(got) ? "there" : "missing (exit " + p.ExitCode + ") " + err.Result.Trim()));
                        }
                }
                else if (args[0] == "--mock-run" || args[0] == "--mock-docs")  // --mock-run <addon folder> [--test folder]; both [--node exe] [--mockery folder]
                {
                    var node = Opt(args, "--node") ?? Mock.FindNode();
                    var mk = Opt(args, "--mockery") ?? Mock.FindMockery(null);
                    if (node == null || mk == null) throw new InvalidOperationException("no node or mockery");
                    using (var p = System.Diagnostics.Process.Start(args[0] == "--mock-docs" ? Mock.UpdateDocs(node, mk) : Mock.TestRun(node, mk, args[1], Opt(args, "--test") ?? Mock.OwnTestFolder(args[1]))))
                    {
                        var err = p.StandardError.ReadToEndAsync();
                        var o = p.StandardOutput.ReadToEnd();
                        p.WaitForExit();
                        report.Append(o).Append(err.Result);
                        if (args[0] == "--mock-docs") report.AppendLine("exit " + p.ExitCode + ", docs " + (Mock.HasDocs(mk) ? "there" : "missing"));
                        else
                        {
                            report.AppendLine("counted problems: " + Mock.Problems(o));
                            report.AppendLine("page " + (File.Exists(Mock.ScenesPage(args[1])) ? Mock.ScenesPage(args[1]) : "missing"));
                        }
                    }
                }
                else if (args[0] == "--version")
                {
                    report.AppendLine(Build.Version);
                }
                else if (args[0] == "--compare")
                {
                    report.AppendLine(Versions.Compare(args[1], args[2]).ToString(CultureInfo.InvariantCulture));
                }
                else if (args[0] == "--send-error")
                {
                    // --send-error <addon folder> <file with the error text> [note]: what "Send to Discord" sends
                    var e = new GameError { Addon = args[1], Message = File.ReadAllText(args[2]), Count = 1 };
                    if (!BugReport.CanSend(e)) report.AppendLine("refused: not a Mortarworks addon");
                    else
                    {
                        try { report.AppendLine("sent to " + BugReport.Send(e, null, args.Length > 3 ? args[3] : null)); }
                        catch (Exception ex) { report.AppendLine("error: " + ex.Message); }
                    }
                }
                else if (args[0] == "--url-ok")
                {
                    Uri u;
                    report.AppendLine("asset " + (Updates.AssetUrlOk(args[1]) ? "ok" : "no"));
                    report.AppendLine("host " + (Uri.TryCreate(args[1], UriKind.Absolute, out u) && Updates.HostOk(u) ? "ok" : "no"));
                }
                else if (args[0] == "--release" || args[0] == "--check")
                {
                    Release r;
                    if (args[0] == "--release") r = Updates.Parse(Text.Read(args[1]));
                    else
                    {
                        string why, whyAddon;
                        var a = Updates.Fetch(Updates.AddonRepo, out whyAddon);
                        report.AppendLine("addon " + (a != null ? a.Tag : "none " + whyAddon));
                        r = Updates.Fetch(Updates.Repo, out why);
                        if (r == null) report.AppendLine("none " + why);
                    }
                    if (r != null)
                    {
                        var addon = Opt(args, "--addon");
                        var mine = Opt(args, "--companion") ?? Build.Version;
                        report.AppendLine("tag " + r.Tag);
                        report.AppendLine("version " + r.Version);
                        report.AppendLine("page " + r.Page);
                        report.AppendLine("asset " + (r.HasCompanion ? r.AssetName + " " + r.AssetSize + " " + r.AssetUrl : "none"));
                        report.AppendLine("repo " + r.RepoPath);
                        report.AppendLine("asset-url-ok " + (r.HasCompanion && Updates.AssetUrlOk(r.AssetUrl, r.RepoPath) ? "yes" : "no"));
                        report.AppendLine("digest " + (r.AssetDigest ?? "none"));
                        report.AppendLine("companion-newer " + (Versions.Compare(r.Version, mine) > 0 ? "yes" : "no"));
                        if (addon != null) report.AppendLine("addon-newer " + (Versions.Compare(r.Version, addon) > 0 ? "yes" : "no"));
                    }
                }
                else if (args[0] == "--verify")
                {
                    var bad = Updates.Verify(args[1], Updates.Parse(Text.Read(args[2])));
                    report.AppendLine(bad == null ? "verified" : "rejected " + bad);
                }
                else if (args[0] == "--install")
                {
                    var target = Opt(args, "--target") ?? Updates.ExePath;
                    var said = Updates.AskVersion(args[1]);
                    if (said == null) throw new InvalidOperationException(args[1] + " didn't answer --version");
                    report.AppendLine("new copy says " + said);
                    Updates.Install(args[1], target);
                    report.AppendLine("installed into " + target + " (old copy " + target + ".old)");
                }
                else if (args[0] == "--self-update")
                {
                    // the real thing without the window: ask GitHub, download, check, swap into --target
                    var target = Opt(args, "--target") ?? Updates.ExePath;
                    var have = Updates.AskVersion(target);
                    if (have == null) throw new InvalidOperationException(target + " didn't answer --version");
                    string why;
                    var r = Updates.Fetch(Updates.Repo, out why);
                    if (r == null) report.AppendLine("none " + why);
                    else if (Versions.Compare(r.Version, have) <= 0) report.AppendLine("up to date " + have + " (newest " + r.Version + ")");
                    else
                    {
                        Updates.Install(Updates.Download(r, target), target);
                        report.AppendLine("updated " + have + " -> " + Updates.AskVersion(target));
                    }
                }
                else if (args[0] == "--cleanup")
                {
                    report.AppendLine("removed " + Updates.Cleanup(Opt(args, "--target") ?? Updates.ExePath));
                }
                else throw new ArgumentException("Unknown option " + args[0]);
            }
            catch (Exception ex) { report.AppendLine("ERROR " + ex.Message); code = 1; }
            if (reportPath != null) File.WriteAllText(reportPath, report.ToString());
            return code;
        }
    }
}
