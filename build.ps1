# Framesmith by generalwrex. Created 2026-12-02.
# Read the LICENSE file before using any of this code.
# Builds Framesmith Companion.exe (into bin) from src\*.cs and src\Ui\*.xaml with Windows' own
# C# compiler and WPF (.NET Framework 4, part of Windows), plus Microsoft's WebView2 libraries kept in
# lib\webview2. No downloads. Rerun after changing anything in src.
# The companion's version comes from -Version (the release workflow passes the tag) or else from
# the VERSION file; it is written into a file in obj (deleted after) and compiled in.
# -Out builds somewhere else (tests use it to make a "newer" copy).
param([string]$Version, [string]$Out)
$ErrorActionPreference = "Stop"
$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
if (-not (Test-Path "$fw\csc.exe")) { $fw = "C:\Windows\Microsoft.NET\Framework\v4.0.30319" }
$csc = "$fw\csc.exe"
$wpf = "$fw\WPF"
$here = $PSScriptRoot
$bin = Join-Path $here "bin"
$obj = Join-Path $here "obj"
New-Item -ItemType Directory -Force $bin, $obj | Out-Null
$out = if ($Out) { $Out } else { Join-Path $bin "Framesmith Companion.exe" }

if (-not $Version) {
  $Version = [IO.File]::ReadAllText((Join-Path $here "VERSION")).Trim()
}
$Version = $Version.Trim() -replace '^[vV]', ''
if ($Version -notmatch '^\d+(\.\d+)*([-+][0-9A-Za-z.\-]+)?$') { throw "odd version '$Version'" }
$nums = @(($Version -split '[-+]')[0].Split('.') | Select-Object -First 4)
while ($nums.Count -lt 4) { $nums += '0' }
$numeric = $nums -join '.'
$verFile = Join-Path $obj ("BuildVersion-" + [guid]::NewGuid().ToString("N") + ".cs")
$verText = @"
// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// Made by build.ps1: the companion's version.
using System.Reflection;
[assembly: AssemblyTitle("Framesmith Companion")]
[assembly: AssemblyProduct("Framesmith")]
[assembly: AssemblyInformationalVersion("$Version")]
[assembly: AssemblyVersion("$numeric")]
[assembly: AssemblyFileVersion("$numeric")]
namespace Framesmith { public static class Build { public const string Version = "$Version"; } }
"@
[IO.File]::WriteAllText($verFile, $verText)

$icon = Join-Path $here "assets\framesmith.ico"
$iconArg = if (Test-Path $icon) { "/win32icon:$icon" } else { "" }
$refs = @("/r:$wpf\PresentationFramework.dll", "/r:$wpf\PresentationCore.dll", "/r:$wpf\WindowsBase.dll", "/r:$fw\System.Xaml.dll",
  "/r:System.Windows.Forms.dll", "/r:System.Drawing.dll", "/r:System.Core.dll", "/r:System.Web.Extensions.dll",
  "/r:$fw\System.IO.Compression.dll", "/r:$fw\System.IO.Compression.FileSystem.dll")
# Microsoft's WebView2 libraries (lib\webview2, from their NuGet package) for the web previews: referenced,
# and carried inside the exe as Framesmith.WebView2.<file> (WebPreview loads them), so it stays one file
$wv2 = Join-Path $here "lib\webview2"
$refs += @("/r:$wv2\Microsoft.Web.WebView2.Core.dll", "/r:$wv2\Microsoft.Web.WebView2.Wpf.dll")
$wv2res = @(Get-ChildItem $wv2 -Recurse -Filter *.dll | ForEach-Object {
  $rel = $_.FullName.Substring($wv2.Length + 1).Replace('\', '.')
  "/resource:$($_.FullName),Framesmith.WebView2.$rel" })
$sources = @(Get-ChildItem (Join-Path $here "src") -Recurse -Filter *.cs | ForEach-Object { $_.FullName })
# the windows' .xaml files go into the exe as Framesmith.Ui.<name>.xaml (loaded by Ui.Load)
$xaml = @(Get-ChildItem (Join-Path $here "src\Ui") -Filter *.xaml | ForEach-Object { "/resource:$($_.FullName),Framesmith.Ui.$($_.Name)" })
# pictures in assets\ go in as Framesmith.Assets.<file> (the icon, the header logo)
$assets = @(Get-ChildItem (Join-Path $here "assets") -File | ForEach-Object { "/resource:$($_.FullName),Framesmith.Assets.$($_.Name)" })
& $csc /nologo /target:winexe /optimize+ "/out:$out" $iconArg @refs @xaml @assets @wv2res @sources $verFile
$code = $LASTEXITCODE
Remove-Item $verFile -ErrorAction SilentlyContinue
if ($code -ne 0) { throw "csc failed ($code)" }
"built $out ($Version)"
