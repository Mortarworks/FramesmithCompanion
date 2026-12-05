# Framesmith by generalwrex. Created 2026-12-03.
# Read the LICENSE file before using any of this code.
# Tests Advanced mode's tools without the window, on a fake game folder in %TEMP%:
#  the interface number from .build.info, TOC checks, the Lua block check, version bump, release zip
#  (what's left out), PNG -> TGA, new addon from the template (and that it checks clean), game errors
#  (BugGrabber's list and an addon's own errors list, file:line found), and git on build (repo data
#  outside the addon folder). Prints "problems: N" at the end (0 = all good).
param([string]$Exe)
$ErrorActionPreference = "Stop"
$companion = Split-Path $PSScriptRoot -Parent
if (-not $Exe) { $Exe = Join-Path $companion "bin\Framesmith Companion.exe" }
$work = Join-Path $env:TEMP "framesmith-tools-test"
if (Test-Path $work) { Remove-Item -Recurse -Force $work }
$script:problems = 0
$script:n = 0
function Run-Exe($argList) {
  $script:n++
  $rep = Join-Path $work "r$($script:n).txt"
  $p = Start-Process -FilePath $Exe -ArgumentList ($argList + @("--report", "`"$rep`"")) -Wait -PassThru
  $text = if (Test-Path $rep) { (Get-Content $rep) -join "`n" } else { "" }
  return @{ code = $p.ExitCode; text = $text }
}
function Expect($what, $got, $want) {
  if ($got -match $want) { "ok    $what" } else { "PROBLEM $what`n   got: $got`n  want: $want"; $script:problems++ }
}
function NotExpect($what, $got, $bad) {
  if ($got -notmatch $bad) { "ok    $what" } else { "PROBLEM $what`n   got: $got`n  not: $bad"; $script:problems++ }
}
function Put($path, $text) { New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null; [IO.File]::WriteAllText($path, $text) }
function Q($p) { "`"$p`"" }

# fake install: <wow>\.build.info + <wow>\_forever_\{Interface\AddOns, WTF\Account\TEST\SavedVariables}
$wow = Join-Path $work "World of Warcraft"
$root = Join-Path $wow "_forever_"
$addOns = Join-Path $root "Interface\AddOns"
$sv = Join-Path $root "WTF\Account\TEST\SavedVariables"
New-Item -ItemType Directory -Force $addOns, $sv | Out-Null
Put (Join-Path $wow ".build.info") ("Branch!STRING:0|Version!STRING:0|Product!STRING:0`n" + "us|2.5.6.70577|wow_anniversary`n" + "us|1.60.1.71139|wowf`n")

# 1. interface number
Expect "interface from .build.info (wowf row)" (Run-Exe @("--interface", (Q $root))).text.Trim() '^16001$'

# 2. TOC checks
$a = Join-Path $addOns "Good"
Put "$a\Good.toc" "## Interface: 16001`r`n## Title: Good`r`n## Version: 1.2.3`r`n`r`nCore\Main.lua`r`nUI.xml`r`n"
Put "$a\Core\Main.lua" "local x = 1`r`nif x then print(x) end`r`n"
Put "$a\UI.xml" "<Ui><Script file=`"UI.lua`"/></Ui>"
Put "$a\UI.lua" "local f = function() return {1, 2} end`r`n"
$r = (Run-Exe @("--toc-check", (Q $a), "16001")).text
Expect "clean addon: no issues" $r '^done$'

$b = Join-Path $addOns "Bad"
Put "$b\Bad.toc" "## Interface: 11507`r`n## Title: Bad`r`n`r`nMissing.lua`r`nCore/Ok.lua`r`n"
Put "$b\Core\Ok.lua" "print(1)`r`n"
Put "$b\Stray.lua" "print(2)`r`n"
$r = (Run-Exe @("--toc-check", (Q $b), "16001")).text
Expect "old interface flagged" $r 'warning: ## Interface 11507 but the game is 16001'
Expect "missing file flagged" $r 'error: line 4 lists Missing.lua'
Expect "forward slash flagged" $r 'line 5 uses /'
Expect "no version flagged" $r 'no ## Version'
Expect "unloaded .lua flagged" $r 'Stray.lua isn''t in the .toc'
$c = Join-Path $addOns "Wrong"
Put "$c\Other.toc" "## Interface: 16001`r`n"
Expect "toc named wrong" (Run-Exe @("--toc-check", (Q $c))).text 'must be named Wrong.toc'

# 3. Lua block check
$l = Join-Path $work "lint"
Put "$l\ok.lua" @'
-- a comment with if and function words
local t = { ["end"] = 1, s = "do it [[ not ]] end", obj = {} }
function t.go(a)
  for i = 1, 3 do
    if a then repeat a = a - 1 until a < 0 elseif b then x() else y() end
  end
  local s = [==[ function if ( ]==]
  --[[ if
  function ]]
  return t.end_ or obj:do_it()
end
while true do break end
'@
Expect "valid Lua: nothing found" (Run-Exe @("--lint", (Q "$l\ok.lua"))).text '^done$'
Put "$l\noend.lua" "local function f()`r`n  if x then`r`n    print(1)`r`n  end`r`n"
Expect "missing end found at the opener" (Run-Exe @("--lint", (Q "$l\noend.lua"))).text 'noend.lua:1: ''function'' is never closed \(missing end\)'
Put "$l\extra.lua" "print(1)`r`nend`r`n"
Expect "stray end found" (Run-Exe @("--lint", (Q "$l\extra.lua"))).text 'extra.lua:2: ''end'' with nothing open'
Put "$l\brace.lua" "local t = { a = (1 + 2 }`r`n"
Expect "bracket mismatch found" (Run-Exe @("--lint", (Q "$l\brace.lua"))).text 'brace.lua:1: ''}'' but ''\('''
Put "$l\until.lua" "repeat`r`n  x()`r`nend`r`n"
Expect "repeat closed by end found" (Run-Exe @("--lint", (Q "$l\until.lua"))).text 'needs until'

# 4. version bump
Expect "bump 1.2.3 -> 1.2.4" (Run-Exe @("--bump", (Q "$a\Good.toc"))).text.Trim() '^1\.2\.4$'
Expect "toc now says 1.2.4" (Get-Content "$a\Good.toc" -Raw) '## Version: 1\.2\.4'

# 5. release zip
Put "$a\.pkgmeta" "package-as: Good`r`nignore:`r`n  - Notes`r`n  - docs/old.txt`r`n"
Put "$a\Notes\todo.txt" "x"
Put "$a\docs\old.txt" "x"
Put "$a\docs\keep.txt" "x"
Put "$a\tests\t.lua" "x"
Put "$a\Design.lua" "return {}"
$out = Join-Path $work "zips"
$r = (Run-Exe @("--package", (Q $a), (Q $out))).text
Expect "zip named with version" $r 'Good-1\.2\.4\.zip'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$z = [IO.Compression.ZipFile]::OpenRead((Join-Path $out "Good-1.2.4.zip"))
$names = ($z.Entries | ForEach-Object FullName) -join ","
$z.Dispose()
Expect "zip has Good/Core/Main.lua" $names 'Good/Core/Main\.lua'
Expect "zip keeps docs/keep.txt" $names 'Good/docs/keep\.txt'
NotExpect "zip leaves out .pkgmeta ignores" $names 'Notes/|old\.txt'
NotExpect "zip leaves out tests, Design.lua, .pkgmeta" $names 'tests/|Design\.lua|\.pkgmeta'

# 6. PNG -> TGA
Add-Type -AssemblyName System.Drawing
$png = Join-Path $work "art.png"
$bmp = New-Object System.Drawing.Bitmap 50, 20
$g = [System.Drawing.Graphics]::FromImage($bmp); $g.Clear([System.Drawing.Color]::FromArgb(128, 255, 0, 0)); $g.Dispose()
$bmp.Save($png, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
$tga = Join-Path $a "Media\art.tga"
Expect "tga auto size 64x32" (Run-Exe @("--tga", (Q $png), (Q $tga))).text '64x32'
$bytes = [IO.File]::ReadAllBytes($tga)
Expect "tga header: type 2, 32 bit, top-left" "$($bytes[2]) $($bytes[16]) $($bytes[17])" '^2 32 40$'
Expect "tga size = header + pixels" $bytes.Length "^$(18 + 64*32*4)$"
Expect "tga pixel is red (BGRA)" "$($bytes[18]) $($bytes[19]) $($bytes[20])" '^0 0 25[0-5]$'
Expect "tga fixed size 128" (Run-Exe @("--tga", (Q $png), (Q "$a\Media\art2.tga"), "128")).text '128x128'

# 7. new addon from the template, then it checks clean
$r = (Run-Exe @("--new-addon", (Q $addOns), "MyTool", "16001")).text
Expect "new addon made" $r 'MyTool$'
Expect "template toc checks clean" (Run-Exe @("--toc-check", (Q "$addOns\MyTool"), "16001")).text '^done$'
Expect "template lua lints clean" (Run-Exe @("--lint", (Q "$addOns\MyTool\MyTool.lua"))).text '^done$'
Expect "refuses an existing name" "$((Run-Exe @("--new-addon", (Q $addOns), "MyTool")).text) $((Run-Exe @("--new-addon", (Q $addOns), "MyTool")).code)" 'already exists'
Expect "refuses a bad name" (Run-Exe @("--new-addon", (Q $addOns), "../evil")).text 'plain name'

# 8. game errors: BugGrabber + an addon's own list
Put "$sv\!BugGrabber.lua" @'
BugGrabberDB = {
["errors"] = {
{
["message"] = "Interface/AddOns/Good/Core/Main.lua:2: attempt to call a nil value",
["stack"] = "[string \"@Interface/AddOns/Good/Core/Main.lua\"]:2: in main chunk",
["counter"] = 3,
["time"] = "2026/12/03 20:00:00",
},
{
["message"] = "Interface/AddOns/Nope/x.lua:9: gone",
},
},
}
'@
Put "$sv\Good.lua" @'
GoodDB = {
["errors"] = {
{ ["at"] = 1764800000, ["where"] = "OnClick", ["error"] = "Interface\\AddOns\\Good\\UI.lua:1: bad thing" },
"plain string error",
},
}
'@
Put "$sv\Quiet.lua" "QuietDB = { [`"x`"] = 1 }`n"
$r = (Run-Exe @("--errors", (Q $root), (Q $sv))).text
Expect "BugGrabber error found with its count" $r "(?m)^3\tGood\t.*Core\\Main\.lua:2\t"
Expect "addon's own error found, line 1" $r "(?m)^1\tGood\t.*\\UI\.lua:1\t\[OnClick\] "
Expect "plain string errors kept" $r 'plain string error'
Expect "missing file has no path" $r "(?m)^1\tNope\t-:9"
Expect "4 errors in all" ($r -split "`n" | Where-Object { $_ -match "^\d+\t" }).Count '^4$'

# 9. git on build (repo data outside the addon folder)
$git = Get-Command git -ErrorAction SilentlyContinue
if ($git) {
  $appRepos = Join-Path $env:APPDATA "Framesmith Companion\repos\Good.git"
  if (Test-Path $appRepos) { Remove-Item -Recurse -Force $appRepos }
  $r = (Run-Exe @("--git-commit", (Q $a), "Build test")).text
  Expect "git: first commit" $r 'committed [0-9a-f]+ in Good'
  Expect "only a .git file in the addon" "$((Test-Path "$a\.git" -PathType Leaf)) $(Test-Path $appRepos)" '^True True$'
  Expect "git: nothing changed second time" (Run-Exe @("--git-commit", (Q $a), "Again")).text 'nothing changed'
  Put "$a\Core\Main.lua" "print('changed')`r`n"
  Expect "git: second commit after a change" (Run-Exe @("--git-commit", (Q $a), "Change")).text 'committed'
  Remove-Item -Recurse -Force $appRepos
} else { "skip  git isn't installed" }

# 10. Addon Mockery: download it (checked against GitHub's SHA-256) into a scratch data folder, then run
#     a clean addon (0 problems) and one that errors when it loads (problems found). Node from the PC.
#     Locally it also gets the API docs right after (skipped on GitHub's runners: unauthenticated API limits).
$env:FRAMESMITH_DATA = Join-Path $work "data"
$dl = @("--mock-download", "mockery"); if ($env:GITHUB_ACTIONS) { $dl += "--no-docs" }
$r = (Run-Exe $dl).text
Expect "mockery downloaded and checked, the new copy is used" $r 'got .*\\data\\mockery\\'
$fresh = if ($r -match '(?m)^got (.+)$') { $Matches[1].Trim() } else { '' }
if (-not $env:GITHUB_ACTIONS -and $r -notmatch 'docs ') { "skip  no Node on this PC for the API docs" }
elseif (-not $env:GITHUB_ACTIONS) { Expect "mockery: API docs fetched right after" $r 'docs there' }
$f = (Run-Exe @("--mock-find")).text
Expect "mockery found after download" $f 'mockery .*AddonMockeryForever'
if ($f -match 'node none') { "skip  no Node on this PC for the mock runs" }
else {
  $ok = Join-Path $addOns "MockOk"
  Put "$ok\MockOk.toc" "## Interface: 16001`r`n## Title: MockOk`r`n## Version: 1.0.0`r`n`r`nMockOk.lua`r`n"
  Put "$ok\MockOk.lua" "local f = CreateFrame(`"Frame`", `"MockOkFrame`", UIParent)`r`nf:SetSize(100, 50)`r`nf:SetPoint(`"CENTER`")`r`n"
  $r = (Run-Exe @("--mock-run", (Q $ok), "--mockery", (Q $fresh))).text
  Expect "mock: clean addon has 0 problems" $r 'counted problems: 0'
  Expect "mock: scenes page written" $r 'page .*MockOk-scenes\.html'
  $bad = Join-Path $addOns "MockBad"
  Put "$bad\MockBad.toc" "## Interface: 16001`r`n## Title: MockBad`r`n## Version: 1.0.0`r`n`r`nMockBad.lua`r`n"
  Put "$bad\MockBad.lua" "local t = nil`r`nprint(t.boom)`r`n"
  $r = (Run-Exe @("--mock-run", (Q $bad), "--mockery", (Q $fresh))).text
  Expect "mock: the error is found" $r 'counted problems: [1-9]'
  Expect "mock: says where" $r 'MockBad\.lua:2'
}
$env:FRAMESMITH_DATA = ''

# 11. what it uses: .NET Framework (real, and faked old/missing), the game, the addon, git, each with a link
$r = (Run-Exe @("--deps", "--game", (Q $root))).text
Expect "deps: .NET on this PC is new enough" $r "net`tok`t4\.\d"
Expect "deps: the game folder" $r "wow`tok`t.*_forever_"
Expect "deps: Framesmith missing in the fake game, with a link" $r "framesmith`tMISSING`t.*curseforge\.com"
Expect "deps: git listed with its website" $r "git`t(ok|missing)`t.*git-scm\.com"
Expect "deps: node listed" $r "node`t(ok|missing)`t"
$env:FRAMESMITH_TEST_NET_RELEASE = '0'
$r = (Run-Exe @("--deps", "--game", (Q $root))).text
Expect "deps: no .NET 4.5 = MISSING with Microsoft's link" $r "net`tMISSING`t4\.0 or not found`thttps://dotnet\.microsoft\.com/download/dotnet-framework"
$env:FRAMESMITH_TEST_NET_RELEASE = '379893'
$r = (Run-Exe @("--deps", "--game", (Q $root))).text
Expect "deps: 4.5.2 works but says 4.8 is better" $r "net`tok`t4\.5\.2 \(release 379893\), works, 4\.8 is better"
$env:FRAMESMITH_TEST_NET_RELEASE = ''

# 12. deep download folders (Windows' 260-character limit): Node from a deep folder works (only node.exe is
#     unpacked, not npm's deep node_modules); a folder too deep for Mockery says so and what to do
$deep = Join-Path $work ("deep\" + ("d" * 60) + "\" + ("e" * 50))
$env:FRAMESMITH_DATA = $deep
$r = (Run-Exe @("--mock-download", "node")).text
Expect "node: downloads into a deep folder ($($deep.Length) chars)" $r 'got .*node\.exe'
Expect "node: only node.exe unpacked" ([string]@(Get-ChildItem (Join-Path $deep "node") -Recurse -File).Count) '^[12]$'
$deeper = Join-Path $deep ("f" * 70)
$env:FRAMESMITH_DATA = $deeper
$r = (Run-Exe @("--mock-download", "mockery", "--no-docs")).text
Expect "mockery: too deep folder gets a clear message ($($deeper.Length) chars)" $r '260-character path limit.*FRAMESMITH_DATA'
$env:FRAMESMITH_DATA = Join-Path $work ("g" * (252 - $work.Length))
$r = (Run-Exe @("--mock-download", "mockery", "--no-docs")).text
Expect "mockery: a folder name past the limit itself, same message ($($env:FRAMESMITH_DATA.Length) chars)" $r '260-character path limit.*FRAMESMITH_DATA'
$env:FRAMESMITH_DATA = ''

# 13. split exports: files in subfolders (UI\Showcase.lua, Core\Init.lua) are written, backed up with their
#     subfolders, recognized as Framesmith's, and paths that leave the addon folder are refused
$svFile = Join-Path $sv "Framesmith.lua"
Put $svFile @'
FramesmithDB = {
  ["exports"] = {
    ["Split"] = { ["folder"] = "Split", ["kind"] = "addon", ["project"] = "Split", ["at"] = 1764800000,
      ["order"] = { "Core\\Init.lua", "UI\\Showcase.lua", "Core\\Logic.lua" },
      ["files"] = {
        ["Split.toc"] = "## Interface: 16001\n## Title: Split\n## Notes: Made with Framesmith\nCore\\Init.lua\nUI\\Showcase.lua\nCore\\Logic.lua\n",
        ["Design.lua"] = "--[=[ Framesmith design ]=]\nreturn {}\n",
        ["Core\\Init.lua"] = "-- Made with Framesmith\nlocal ADDON, ns = ...\n",
        ["Core\\Logic.lua"] = "-- Made with Framesmith\nlocal x = 1\n",
        ["UI\\Showcase.lua"] = "-- Made with Framesmith\nlocal f = CreateFrame(\"Frame\")\n",
      },
    },
    ["EvilUp"] = { ["folder"] = "EvilUp", ["kind"] = "addon", ["files"] = { ["..\\Evil.lua"] = "x" } },
    ["EvilDot"] = { ["folder"] = "EvilDot", ["kind"] = "addon", ["files"] = { ["UI\\..\\..\\Evil.lua"] = "x" } },
    ["EvilDrive"] = { ["folder"] = "EvilDrive", ["kind"] = "addon", ["files"] = { ["C:\\Evil.lua"] = "x" } },
    ["EvilRoot"] = { ["folder"] = "EvilRoot", ["kind"] = "addon", ["files"] = { ["\\Evil.lua"] = "x" } },
    ["EvilSlash"] = { ["folder"] = "EvilSlash", ["kind"] = "addon", ["files"] = { ["UI/Evil.lua"] = "x" } },
    ["EvilExt"] = { ["folder"] = "EvilExt", ["kind"] = "addon", ["files"] = { ["UI\\Evil.exe"] = "x" } },
  },
}
'@
$r = (Run-Exe @("--list", (Q $svFile))).text
Expect "split: export with subfolder files passes the check" $r "Split`taddon`tSplit`tCore\\Init\.lua, Core\\Logic\.lua, Design\.lua, Split\.toc, UI\\Showcase\.lua`tok"
foreach ($evil in "EvilUp", "EvilDot", "EvilDrive", "EvilRoot", "EvilSlash", "EvilExt") {
  Expect "split: $evil refused" $r "$evil`taddon`t.*isn't allowed"
}
$r = Run-Exe @("--write", (Q $svFile), (Q $addOns), "EvilDot")
Expect "split: writing a refused export fails" "$($r.code) $($r.text)" "^[1-9].*isn't allowed"
Expect "split: nothing written outside AddOns" ([string](Test-Path (Join-Path (Split-Path $addOns) "Evil.lua"))) 'False'
$split = Join-Path $addOns "Split"
$backups = Join-Path $env:TEMP "Framesmith backups"
Get-ChildItem $backups -Directory -Filter "Split-*" -ErrorAction SilentlyContinue | ForEach-Object { Remove-Item -LiteralPath $_.FullName -Recurse -Force }
$r = (Run-Exe @("--write", (Q $svFile), (Q $addOns), "Split")).text
Expect "split: wrote 5 files" $r 'Wrote 5 file'
Expect "split: UI\Showcase.lua written" ([string](Test-Path "$split\UI\Showcase.lua")) 'True'
Expect "split: Core\Init.lua and Core\Logic.lua written" ([string]((Test-Path "$split\Core\Init.lua") -and (Test-Path "$split\Core\Logic.lua"))) 'True'
Expect "split: CRLF line ends in subfolder files" ([IO.File]::ReadAllText("$split\UI\Showcase.lua")) "Framesmith`r`nlocal f"
Expect "split: recognized as Framesmith's (subfolders checked)" (Run-Exe @("--made-by", (Q $split))).text '^framesmith'
Put "$split\Core\Mine.lua" "-- my own code`r`n"
Expect "split: a hand-written file in a subfolder is noticed" (Run-Exe @("--made-by", (Q $split))).text 'not framesmith'
Start-Sleep -Milliseconds 1100
$r = (Run-Exe @("--write", (Q $svFile), (Q $addOns), "Split")).text
Expect "split: second write keeps a backup" $r 'old files kept in .*Split-\d{8}-\d{6}'
$bk = Get-ChildItem $backups -Directory -Filter "Split-*" | Sort-Object Name | Select-Object -Last 1
Expect "split: backup has the subfolders" ([string]((Test-Path "$($bk.FullName)\UI\Showcase.lua") -and (Test-Path "$($bk.FullName)\Core\Mine.lua"))) 'True'
Get-ChildItem $backups -Directory -Filter "Split-*" | ForEach-Object { Remove-Item -LiteralPath $_.FullName -Recurse -Force }

"problems: $script:problems"
