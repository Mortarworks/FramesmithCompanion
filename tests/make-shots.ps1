# Framesmith by generalwrex. Created 2026-12-05.
# Read the LICENSE file before using any of this code.
# Makes the README pictures (docs\images\*.png) from a made-up game, so no real account,
# character or folder of yours ends up in them:
#  - a demo install in %TEMP%\framesmith-shots, shown as drive G: (subst) so paths read G:\World of Warcraft\...
#  - three exported addons (QuestNotes split into subfolders, LootRoller, MyDesign), saved errors, saved data
#  - a Mock test run of MyDesign for the scenes page
#  - every tab in Simple and Advanced, Gold and IDE, drawn with FRAMESMITH_SHOT (settings in FRAMESMITH_DATA)
# The Mock tab shows on screen for a few seconds (its web preview can't be drawn off-screen).
# -Mockery: your Addon Mockery Forever folder (default: next to this repo). Needs Node for the Mock shot.
param([string]$Exe, [string]$Mockery, [string]$Drive = "G:")
$ErrorActionPreference = "Stop"
$companion = Split-Path $PSScriptRoot -Parent
if (-not $Exe) { $Exe = Join-Path $companion "bin\Framesmith Companion.exe" }
if (-not $Mockery) { $Mockery = Join-Path (Split-Path $companion -Parent) "AddonMockeryForever" }
$out = Join-Path $companion "docs\images"
$work = Join-Path $env:TEMP "framesmith-shots"
if (Test-Path $Drive) { throw "$Drive is already in use; pick another with -Drive" }
if (Test-Path $work) { cmd /c rmdir /s /q "`"$work`"" | Out-Null }
New-Item -ItemType Directory -Force $work, $out | Out-Null
function Put($path, $text) { New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null; [IO.File]::WriteAllText($path, ($text -replace "`r`n", "`n")) }
function LuaStr($s) { '"' + ($s -replace '\\', '\\' -replace '"', '\"' -replace "`r?`n", '\n') + '"' }

# --- the demo install ---------------------------------------------------------------------------
$root = Join-Path $work "World of Warcraft\_forever_"
$addOns = Join-Path $root "Interface\AddOns"
$sv = Join-Path $root "WTF\Account\YOURACCOUNT\SavedVariables"
Put (Join-Path $work "World of Warcraft\.build.info") ("Branch!STRING:0|Version!STRING:0|Product!STRING:0`n" + "us|1.60.1.71139|wowf`n")
Put "$addOns\Framesmith\Framesmith.toc" "## Interface: 16001`n## Title: Framesmith`n## Version: 0.1.0`n"
Put "$addOns\BugSack\BugSack.toc" "## Interface: 16001`n## Title: BugSack`n"

$design = @'
--[=[ Framesmith design ]=]
return {
  format = "Framesmith",
  name = "NAME",
  nodes = {},
  roots = {},
  version = 1
}
'@
$exports = [ordered]@{
  QuestNotes = @{ project = "Quest Notes"; kind = "addon"; at = 1796600000; files = [ordered]@{
    "QuestNotes.toc" = "## Interface: 16001`n## Title: Quest Notes`n## Version: 1.2.0`n## SavedVariables: QuestNotesDB`nCore\Init.lua`nUI\NotesWindow.lua`nUI\Options.lua`n"
    "Core\Init.lua" = "-- Quest Notes`n-- Made with Framesmith 0.1.0.`nlocal ADDON, ns = ...`nQuestNotesDB = QuestNotesDB or {}`n"
    "UI\NotesWindow.lua" = "-- Made with Framesmith 0.1.0.`nlocal ADDON, ns = ...`nlocal frame = CreateFrame(`"Frame`", nil, UIParent, `"BackdropTemplate`")`nframe:SetSize(320, 240)`nframe:SetPoint(`"CENTER`")`n"
    "UI\Options.lua" = "-- Made with Framesmith 0.1.0.`nlocal ADDON, ns = ...`nSLASH_QUESTNOTES1 = `"/qn`"`nSlashCmdList.QUESTNOTES = function() end`n"
    "Design.lua" = ($design -replace 'NAME', 'Quest Notes') } }
  LootRoller = @{ project = "Loot Roller"; kind = "addon"; at = 1796500000; files = [ordered]@{
    "LootRoller.toc" = "## Interface: 16001`n## Title: Loot Roller`n## Version: 0.3.0`nLootRoller.lua`n"
    "LootRoller.lua" = "-- Loot Roller`n-- Made with Framesmith 0.1.0.`nlocal ADDON, ns = ...`nlocal frame = CreateFrame(`"Frame`", nil, UIParent)`nframe:SetSize(260, 120)`nframe:SetPoint(`"TOP`", 0, -120)`n"
    "Design.lua" = ($design -replace 'NAME', 'Loot Roller') } }
  MyDesign = @{ project = "My Design"; kind = "addon"; at = 1796400000; files = [ordered]@{
    "MyDesign.toc" = "## Interface: 16001`n## Title: My Design`n## Version: 0.1.0`n## SavedVariables: MyDesignDB`nMyDesign.lua`n"
    "MyDesign.lua" = @'
-- My Design (MyDesign)
-- Made with Framesmith 0.1.0. /mydesign shows and hides it.
local ADDON, ns = ...
local function CreateMyDesign()
  local ui = {}
  local frame = CreateFrame("Frame", nil, UIParent, "BackdropTemplate")
  frame:SetBackdrop({ bgFile = "Interface\\Buttons\\WHITE8X8", edgeFile = "Interface\\Tooltips\\UI-Tooltip-Border", edgeSize = 14, insets = { bottom = 3, left = 3, right = 3, top = 3 } })
  frame:SetBackdropColor(0.06, 0.06, 0.08, 0.92)
  frame:SetBackdropBorderColor(0.5, 0.5, 0.55, 1)
  frame:SetSize(303, 200)
  frame:SetPoint("CENTER", UIParent, "CENTER", 32, -20)
  local title = frame:CreateFontString(nil, "OVERLAY", "GameFontNormalLarge")
  title:SetText("My Design")
  title:SetPoint("TOP", frame, "TOP", 0, -14)
  local button = CreateFrame("Button", nil, frame, "UIPanelButtonTemplate")
  button:SetText("Button")
  button:SetScript("OnClick", function() print("Button clicked") end)
  button:SetSize(112, 24)
  button:SetPoint("TOPLEFT", frame, "TOPLEFT", 96, -96)
  ui.frame = frame
  return ui
end
local ui
SLASH_MYDESIGN1 = "/mydesign"
SlashCmdList["MYDESIGN"] = function()
  if not ui then ui = CreateMyDesign() return end
  ui.frame:SetShown(not ui.frame:IsShown())
end
local events = CreateFrame("Frame")
events:RegisterEvent("ADDON_LOADED")
events:SetScript("OnEvent", function(_, _, loaded)
  if loaded ~= ADDON then return end
  MyDesignDB = MyDesignDB or {}
  ui = CreateMyDesign()
end)
'@
    "Design.lua" = ($design -replace 'NAME', 'My Design') } }
  BagCounter = @{ project = "Sample: Bag counter"; kind = "lua"; at = 1796650000; files = [ordered]@{
    "BagCounter.lua" = "-- Made with Framesmith 0.1.0.`nlocal f = CreateFrame(`"Frame`")`n" } }
}

# the written addons (BagCounter is still waiting to be written)
foreach ($name in "QuestNotes", "LootRoller", "MyDesign") {
  foreach ($f in $exports[$name].files.Keys) { Put (Join-Path "$addOns\$name" $f) $exports[$name].files[$f] }
}
$lines = @("FramesmithDB = {", "  [`"exports`"] = {")
foreach ($name in $exports.Keys) {
  $e = $exports[$name]
  $lines += "    [`"$name`"] = { [`"folder`"] = `"$name`", [`"project`"] = $(LuaStr $e.project), [`"kind`"] = `"$($e.kind)`", [`"at`"] = $($e.at),"
  $lines += "      [`"files`"] = {"
  foreach ($f in $e.files.Keys) { $lines += "        [$(LuaStr $f)] = $(LuaStr $e.files[$f])," }
  $lines += "      },", "    },"
}
$lines += "  },"
$lines += "  [`"errors`"] = {"
$lines += "    { [`"at`"] = 1796600500, [`"where`"] = `"Export`", [`"error`"] = `"Interface\\AddOns\\Framesmith\\Core\\Export.lua:212: attempt to index a nil value (field 'anchor')`" },"
$lines += "  },"
$lines += "}"
Put "$sv\Framesmith.lua" ($lines -join "`n")
Put "$sv\!BugGrabber.lua" @'
BugGrabberDB = {
["errors"] = {
{
["message"] = "Interface/AddOns/QuestNotes/UI/NotesWindow.lua:48: attempt to call method 'SetBackdrop' (a nil value)",
["stack"] = "[string \"@Interface/AddOns/QuestNotes/UI/NotesWindow.lua\"]:48: in function <Interface/AddOns/QuestNotes/UI/NotesWindow.lua:40>",
["counter"] = 4,
["time"] = "2026/12/05 19:02:11",
},
{
["message"] = "Interface/AddOns/LootRoller/LootRoller.lua:31: bad argument #2 to 'SetPoint' (number expected, got nil)",
["stack"] = "[string \"@Interface/AddOns/LootRoller/LootRoller.lua\"]:31: in main chunk",
["counter"] = 1,
["time"] = "2026/12/05 18:47:30",
},
},
}
'@
Put "$sv\QuestNotes.lua" @'
QuestNotesDB = {
["notes"] = {
["The Defias Brotherhood"] = "Bring a healer. Van Cleef drops the Cruel Barb.",
["Mankrik's Wife"] = "South of the Crossroads, by the burned huts.",
},
["window"] = { ["x"] = 120, ["y"] = -80, ["shown"] = true },
["fontSize"] = 13,
}
'@
Put "$sv\LootRoller.lua" "LootRollerDB = {`n[`"autoPass`"] = { [`"Linen Cloth`"] = true },`n[`"history`"] = { `"Need: Cruel Barb`", `"Greed: Smite's Mighty Hammer`" },`n}`n"
Put (Join-Path $root "WTF\Account\YOURACCOUNT\SavedVariables.lua") "-- account settings`n"
Put (Join-Path $root "WTF\Account\YOURACCOUNT\Wayfarer\Brannoc\SavedVariables\QuestNotes.lua") "QuestNotesCharDB = {`n[`"done`"] = 12,`n}`n"

# --- the drive, Mockery, settings ----------------------------------------------------------------
subst $Drive (Join-Path $work ".") | Out-Null
try {
  $g = "$Drive\World of Warcraft\_forever_"
  $mock = "$Drive\Tools\AddonMockeryForever"
  New-Item -ItemType Directory -Force "$Drive\Tools", "$Drive\Packages" | Out-Null
  if (Test-Path $Mockery) { cmd /c mklink /J "`"$mock`"" "`"$Mockery`"" | Out-Null }
  $data = Join-Path $work "data"
  New-Item -ItemType Directory -Force $data | Out-Null
  $env:FRAMESMITH_DATA = $data
  # backups and the Mock scenes page live in the temp folder: give the demo its own, with one backup in it
  $oldTmp = $env:TMP; $oldTemp = $env:TEMP
  $env:TMP = $env:TEMP = Join-Path $work "tmp"
  $bk = Join-Path $env:TEMP "Framesmith backups\QuestNotes-20261205-183012"
  Put "$bk\QuestNotes.toc" $exports.QuestNotes.files["QuestNotes.toc"]
  Put "$bk\Core\Init.lua" $exports.QuestNotes.files["Core\Init.lua"]
  Put "$bk\UI\NotesWindow.lua" $exports.QuestNotes.files["UI\NotesWindow.lua"]

  # a Mock run of MyDesign makes the scenes page the Mock tab shows
  if (Test-Path $mock) {
    $rep = Join-Path $work "mock.txt"
    Start-Process -FilePath $Exe -ArgumentList @("--mock-run", "`"$g\Interface\AddOns\MyDesign`"", "--mockery", "`"$mock`"", "--report", "`"$rep`"") -Wait -WindowStyle Hidden | Out-Null
    if (Test-Path $rep) { "mock run: " + ((Get-Content $rep | Select-Object -Last 2) -join " / ") }
  } else { "no Mockery at ${Mockery}: the Mock shot shows the empty preview" }

  function Shot($file, $mode, $theme, $tab, [switch]$Screen) {
    $settings = @(
      "saved=$g\WTF\Account\YOURACCOUNT\SavedVariables\Framesmith.lua", "addons=$g\Interface\AddOns", "dataFile=$g\WTF\Account\YOURACCOUNT\SavedVariables\QuestNotes.lua",
      "mode=$mode", "theme=$theme", "autoWrite=1", "openCode=1", "toolTarget=QuestNotes", "mockTarget=MyDesign",
      "mockeryDir=$mock", "packDir=$Drive\Packages", "linkedFramesmith=0.1.0", "always=LootRoller",
      "autoWritten=QuestNotes|639320000000000000;LootRoller|639320000000000000;MyDesign|639320000000000000")
    [IO.File]::WriteAllLines((Join-Path $data "settings.txt"), $settings)
    $png = Join-Path $out $file
    $env:FRAMESMITH_SHOT = $png
    $env:FRAMESMITH_SHOT_TAB = $tab
    $env:FRAMESMITH_SHOT_SCREEN = if ($Screen) { "1" } else { "" }
    Start-Process -FilePath $Exe -Wait | Out-Null
    if (Test-Path $png) { "ok    $file" } else { "MISSING $file" }
  }
  Shot "simple-exports.png" simple gold ExportsTab
  Shot "simple-watching.png" simple gold WatchingTab
  Shot "simple-about.png" simple gold AboutTab
  Shot "advanced-exports.png" advanced gold ExportsTab
  Shot "advanced-errors.png" advanced gold ErrorsTab
  Shot "advanced-tools.png" advanced gold ToolsTab
  Shot "advanced-data.png" advanced gold DataTab
  Shot "advanced-mock.png" advanced gold MockTab -Screen
  Shot "ide-exports.png" advanced ide ExportsTab
  Shot "ide-errors.png" advanced ide ErrorsTab
} finally {
  if ($oldTmp) { $env:TMP = $oldTmp; $env:TEMP = $oldTemp }
  $env:FRAMESMITH_SHOT = ""; $env:FRAMESMITH_SHOT_TAB = ""; $env:FRAMESMITH_SHOT_SCREEN = ""; $env:FRAMESMITH_DATA = ""
  if (Test-Path "$Drive\Tools\AddonMockeryForever") { cmd /c rmdir "`"$Drive\Tools\AddonMockeryForever`"" | Out-Null }
  subst $Drive /d | Out-Null
}
"pictures in $out"
