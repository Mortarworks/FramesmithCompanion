// Framesmith by generalwrex. Created 2026-12-05.
// Read the LICENSE file before using any of this code.
// Web pages inside the companion (the mock's scenes page and live page) with Microsoft Edge WebView2.
// The Edge engine is part of Windows 10/11 (the "WebView2 Runtime"); Microsoft's two small .NET libraries
// and the native loader ride inside the exe as resources (lib\webview2, from Microsoft's NuGet package,
// license in lib\webview2\LICENSE.txt). The libraries are loaded on first use; the loader is written to
// %APPDATA%\Framesmith Companion\webview2\<arch>. Nothing here touches WebView2 types outside this file,
// so a PC without the runtime just gets "open it in your browser" instead.

using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Framesmith
{
    public static class WebPreview
    {
        public const string RuntimeUrl = "https://developer.microsoft.com/microsoft-edge/webview2/";
        static bool hooked;

        // Call first thing in Main: lets .NET find Microsoft.Web.WebView2.*.dll inside the exe.
        public static void Hook()
        {
            if (hooked) return;
            hooked = true;
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                var name = new AssemblyName(e.Name).Name;
                if (!name.StartsWith("Microsoft.Web.WebView2.", StringComparison.OrdinalIgnoreCase)) return null;
                using (var st = typeof(WebPreview).Assembly.GetManifestResourceStream("Framesmith.WebView2." + name + ".dll"))
                {
                    if (st == null) return null;
                    var bytes = new byte[st.Length];
                    st.Read(bytes, 0, bytes.Length);
                    return Assembly.Load(bytes);
                }
            };
        }

        static string Home
        {
            get
            {
                var data = Environment.GetEnvironmentVariable("FRAMESMITH_DATA");
                return Path.Combine(!string.IsNullOrEmpty(data) ? data : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Framesmith Companion"), "webview2");
            }
        }

        static string Arch()
        {
            var a = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? "";
            if (a.Equals("ARM64", StringComparison.OrdinalIgnoreCase)) return "arm64";
            return Environment.Is64BitProcess ? "x64" : "x86";
        }

        // writes WebView2Loader.dll for this process's architecture (once per version of the exe); returns its folder
        static string LoaderFolder()
        {
            var arch = Arch();
            var dir = Path.Combine(Home, arch);
            var dll = Path.Combine(dir, "WebView2Loader.dll");
            using (var st = typeof(WebPreview).Assembly.GetManifestResourceStream("Framesmith.WebView2." + arch + ".WebView2Loader.dll"))
            {
                if (st == null) throw new InvalidOperationException("the exe has no WebView2 loader for " + arch);
                if (!File.Exists(dll) || new FileInfo(dll).Length != st.Length)
                {
                    Directory.CreateDirectory(dir);
                    using (var f = File.Create(dll)) st.CopyTo(f);
                }
            }
            return dir;
        }

        static bool loaderSet;
        static string why;

        // The Edge runtime's version, or null (Why says what's missing).
        public static string RuntimeVersion()
        {
            try { return Runtime(); }
            catch (Exception ex) { why = Reason(ex); return null; }
        }

        public static string Why { get { return why ?? "WebView2 isn't available"; } }

        static string Reason(Exception ex)
        {
            while (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
            if (ex.GetType().Name == "WebView2RuntimeNotFoundException") return "the Microsoft Edge WebView2 Runtime isn't installed";
            if (ex is FileNotFoundException || ex is FileLoadException || ex is BadImageFormatException || ex is TypeLoadException)
                return "this .NET Framework can't load WebView2 (needs 4.6.2 or newer)";
            if (ex is DllNotFoundException || ex is COMException) return "WebView2 couldn't start: " + ex.Message;
            return ex.Message;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static string Runtime()
        {
            SetLoader();
            return Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString();
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void SetLoader()
        {
            if (loaderSet) return;
            Microsoft.Web.WebView2.Core.CoreWebView2Environment.SetLoaderDllFolderPath(LoaderFolder());
            loaderSet = true;
        }

        // A web view showing url (null = blank). small: zoomed out, and any click calls onClick instead of
        // reaching the page. Returns null when WebView2 can't run (Why says why).
        public static FrameworkElement Create(string url, bool small, Action onClick)
        {
            try { return Make(url, small, onClick); }
            catch (Exception ex) { why = Reason(ex); return null; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static FrameworkElement Make(string url, bool small, Action onClick)
        {
            SetLoader();
            Runtime();
            var wv = new Microsoft.Web.WebView2.Wpf.WebView2();
            wv.CreationProperties = new Microsoft.Web.WebView2.Wpf.CoreWebView2CreationProperties { UserDataFolder = Path.Combine(Home, "profile") };
            wv.DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, 24, 24, 27);
            if (small) wv.ZoomFactor = 0.5;
            wv.CoreWebView2InitializationCompleted += (s, e) =>
            {
                if (!e.IsSuccess || wv.CoreWebView2 == null) return;
                var core = wv.CoreWebView2;
                core.Settings.AreDevToolsEnabled = !small;
                core.Settings.IsStatusBarEnabled = false;
                // links that open a new window go to the real browser
                core.NewWindowRequested += (s2, e2) => { e2.Handled = true; try { System.Diagnostics.Process.Start(e2.Uri); } catch { } };
                if (small && onClick != null)
                {
                    core.AddScriptToExecuteOnDocumentCreatedAsync(
                        "addEventListener('mousedown',function(e){e.preventDefault();e.stopPropagation();" +
                        "window.chrome.webview.postMessage('open');},true);" +
                        "addEventListener('click',function(e){e.preventDefault();e.stopPropagation();},true);");
                    core.WebMessageReceived += (s2, e2) => { if (e2.TryGetWebMessageAsString() == "open") onClick(); };
                }
                if (small) wv.ZoomFactor = 0.5;
            };
            if (url != null) wv.Source = new Uri(url);
            else wv.EnsureCoreWebView2Async();
            return wv;
        }

        // points an existing view (from Create) at url
        public static void Go(FrameworkElement view, string url)
        {
            try { Nav(view, url); } catch { }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Nav(FrameworkElement view, string url)
        {
            var wv = view as Microsoft.Web.WebView2.Wpf.WebView2;
            if (wv == null) return;
            var u = new Uri(url);
            if (wv.Source != null && wv.Source == u && wv.CoreWebView2 != null) wv.CoreWebView2.Reload();
            else wv.Source = u;
        }

        public static void Dispose(FrameworkElement view)
        {
            try { var d = view as IDisposable; if (d != null) d.Dispose(); } catch { }
        }
    }
}
