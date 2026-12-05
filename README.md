# Framesmith Companion

The Windows side of [Framesmith](https://github.com/Mortarworks/Framesmith), the in-game addon UI designer for WoW Forever. You design a window in game, export it, and the companion turns it into a real addon in your `Interface\AddOns` folder. Edit the design outside the game and it sends it back in. It also opens your addon in your code editor, and in Advanced mode it has tools for addon authors: saved game errors, TOC and Lua checks, release zips, git, and a fake WoW client to test in.

![The Exports tab](docs/images/simple-exports.png)

## Getting started

1. Install **Framesmith** in game ([CurseForge](https://www.curseforge.com/wow/addons/framesmith)).
2. Grab `Framesmith-Companion.exe` from [Releases](https://github.com/Mortarworks/FramesmithCompanion/releases) and run it. One file, no installer.
3. The first start asks how you want it: **Simple** or **Advanced**, **Gold** or **IDE** look. You can change both any time.
4. In game, design something, then **Export > Save for the Windows companion** and `/reload` (that's when the game writes its saved data).
5. It shows up in the companion's list. Click **Write to AddOns**, then `/reload` again and your addon is in the game.

It finds your WoW install by itself. If it can't, or you have more than one, point it at your `Framesmith.lua` saved data file and your AddOns folder with **Browse**.

### What it needs

| | Needed for | Get it |
| --- | --- | --- |
| **Windows** with **.NET Framework 4.5 or newer** (4.8 recommended) | everything | Windows 10 and 11 already have 4.8. Older PCs: [dotnet.microsoft.com/download/dotnet-framework](https://dotnet.microsoft.com/download/dotnet-framework) |
| **WoW Forever** with the **Framesmith** addon | exports, errors, saved data | [Framesmith on CurseForge](https://www.curseforge.com/wow/addons/framesmith) |
| A code editor | optional, Notepad works | [VS Code](https://code.visualstudio.com/) |
| Git | Tools > Git only (Advanced) | [git-scm.com](https://git-scm.com/downloads/win) |
| Node.js + Addon Mockery Forever | the Mock tab only (Advanced) | the Mock tab downloads both for you, or [nodejs.org](https://nodejs.org/en/download) and [Mockery's releases](https://github.com/Mortarworks/AddonMockeryForever/releases) |
| Microsoft Edge WebView2 Runtime | the Mock tab's built-in preview only | Windows 10 and 11 already have it. Otherwise [Microsoft's download page](https://developer.microsoft.com/microsoft-edge/webview2/); without it the page opens in your browser instead |

The companion checks all of these itself. If .NET Framework is too old it says so when it starts and offers Microsoft's download page. **About > What it uses** lists each one as found or missing, with its version and a button to get it. (With no .NET Framework 4 at all, Windows itself won't start the exe and offers the download.)

Settings live in `%APPDATA%\Framesmith Companion\settings.txt`.

## Simple and Advanced

- **Simple**: write your exports, sync designs back, open them in your editor. Friendly names and a line of help on every page.
- **Advanced**: everything in Simple plus the dev tools (Errors, Mock, Tools, Data tabs), developer names (Build, Sync, SavedVariables, output dir, IDE, auto-build, push to inbox), an output log with timestamps (errors red, warnings yellow, copy, clear) and a status line (watcher, auto-build, error count). Help moves into tooltips.
- **Theme** is only the look and works with either mode: **Gold**, or **IDE** (dark editor look, monospace paths, square tabs, blue status bar).

| Advanced, Gold | Advanced, IDE |
| --- | --- |
| ![Advanced mode, Gold theme](docs/images/advanced-exports.png) | ![Advanced mode, IDE theme](docs/images/ide-exports.png) |

Shortcuts: **Ctrl+B** build, **Ctrl+E** open in your IDE, **Ctrl+P** push Design.lua to the inbox, **F5** reload, **Ctrl+U** check for updates, **Ctrl+K** run checks, **Ctrl+M** run the mock (both Advanced), **Ctrl+1..7** switch tabs.

## What it does

The first sections use Simple's names (Advanced calls them Build, Sync and Settings).

### Exports
- Lists every export Framesmith saved: folder, project, whole addon or a single .lua file, when, and which files (subfolders like `UI\Options.lua` too).
- **Write to AddOns** writes the addon into your `Interface\AddOns` folder. Files that are already there get backed up first.
- **Save .lua as...** saves the code wherever you want instead.
- **Write new exports by themselves**: new exports get written as soon as they show up. It remembers what it already wrote, so starting the companion doesn't rewrite everything.
- **Open AddOns folder** and **Refresh**.

### Your code editor
- Finds the popular editors on your PC: VS Code, VS Code Insiders, Cursor, Windsurf, VSCodium, Zed, Sublime Text, Notepad++ and Notepad. Pick one from the list, or **Other...** for any editor .exe.
- **Open in editor** opens the written addon folder. Editors that can't open folders get the addon's main .lua.
- **Open the addon in my editor after writing it**, if you want that.
- No VS Code? There's a **Get VS Code (free)** button. Seriously, it's a beast for Lua.

### Watching
![The Watching tab](docs/images/simple-watching.png)

- Watches your exported addons' `Design.lua`. Change one outside the game (by hand, or with another tool) and a little corner pop-up asks if it should go back to Framesmith.
- Per addon you can set it to always send or to ask first. **Send to Framesmith now**, **Open Design.lua** and **Look again** are there too.
- Sent designs go to Framesmith's `Inbox.lua`. After /reload Framesmith asks what to do: update the project (you can undo it), open it as a new project, look at it in the code window, or leave it.
- **Keep watching from the tray when I close this window**: closing the window keeps it running in the tray.

### About and updates
![The About tab](docs/images/simple-about.png)

- Shows your companion and Framesmith versions next to the newest ones out, and **What it uses** (see above).
- **Check for updates**: when it starts, then every 6 hours. It only asks GitHub for the newest releases of Framesmith and the companion. Nothing about you gets sent.
- When something's newer a gold bar shows up: **Open CurseForge** for the addon, **Update the companion** for the app (or Later).
- **Update the companion by itself**: downloads the new exe straight from this repo's GitHub releases, checks its size, its SHA-256 against the release, and that it really is the companion, then swaps it in and restarts. If anything doesn't check out it keeps the one you have.
- Both of those are on by default and you can turn either off.

### Advanced: Errors
![The Errors tab](docs/images/advanced-errors.png)

- Lists the errors the game saved: BugGrabber/BugSack's list, plus any addon that keeps its own `errors` list in its saved data (like Framesmith). Same error counted once, newest first, filter box.
- Each error's `Interface/AddOns/X/file.lua:123` becomes a real file and line. Double-click (or Enter) opens it in your IDE right at that line: VS Code, Cursor, Windsurf, VSCodium, Zed, Sublime and Notepad++ all jump to the line.
- Reloads by itself when the game saves (on /reload or logout) and says how many new ones came in.
- **Send to Discord** (our addons only): sends the selected error to that addon's #bugs on the [Mortarworks Discord](https://discord.gg/FcyJtQF74K). It shows exactly what goes (the error text and how often it happened, plus a note if you add one) before anything is sent.

### Advanced: Mock
![The Mock tab with the scenes preview](docs/images/advanced-mock.png)

[Addon Mockery Forever](https://github.com/Mortarworks/AddonMockeryForever) built in: a fake WoW Forever client that runs your addon without the game.
- **Run test** (Ctrl+M): loads the addon, plays its test scenario (your `test\` or `tests\` folder with an `addonmock.json`, or one you pick; none = the generic fake game), and reports the problems (Lua errors, calls that aren't in Forever's API).
- The scenes it drew show in a small preview next to the output. Click it (or **Open big**) for a big window, **In browser** for your web browser.
- **Live page**: the fake game to click around in, shown in the same preview and a big window. It reloads when your files change, and stops when you click Stop or quit the companion.
- **Run the test after every build**, so every export gets checked.
- It uses the Node and the Mockery folder already on your PC (Node on PATH or in Program Files; Mockery next to the companion's folder, in Documents, or one you point it at). Missing ones get downloaded when you say so: Node from nodejs.org, Mockery's newest release from GitHub, each checked against its published SHA-256, into `%APPDATA%\Framesmith Companion`. Then it fetches Forever's API docs (**Update API docs** does that again later).
- If you have WoW Forever installed, the mock uses the game's own art and fonts from your install.

### Advanced: Tools
![The Tools tab](docs/images/advanced-tools.png)

Pick an addon, then:
- **Check TOC + Lua**: `## Interface` against your installed game (read from the install, e.g. 1.60.1 -> 16001), files the .toc lists that don't exist, .lua files nothing loads (it follows .xml includes), missing Title/Version, `/` in paths, a .toc named wrong. The Lua check catches a missing or stray `end`/`until` and unclosed brackets, with file:line. Can run after every build.
- **Git**: commit now, or after every build. The repo data goes in `%APPDATA%\Framesmith Companion\repos`, so there's never a `.git` folder inside the game folder. Shows a **Get Git** button when git is missing.
- **Release zip**: `Folder\...` inside, version in the file name, leaves out .git, tests, tools, .pkgmeta `ignore:` entries and Framesmith's Design.lua. Can bump `## Version` first.
- **New addon**: folder with a .toc (your game's interface) and a starter .lua (ADDON_LOADED, saved data, slash command).
- **Image to TGA**: PNG/JPG to a 32-bit TGA in the addon's Media folder, power-of-two size (or pick one). Prints the path to use in code.

### Advanced: Data
![The Data tab](docs/images/advanced-data.png)

- **SavedVariables viewer**: every account and character saved data file as a tree, search keys and values, copy any value as Lua. Read-only.
- **Backups**: every backup the companion made before writing, with Restore (what's there now gets backed up first), Open folder, Delete.

### Safe by design
- Saved data and designs are read as plain table text. Nothing in them is ever run.
- Downloads only come from github.com (this repo's own releases, and Mockery's) and nodejs.org, and each one is checked against its published SHA-256.
- It never writes outside the addon folder an export names: paths that try to leave it are refused.

## Command line

For scripts and tests. Every one takes `--report <out.txt>` to write its result to a file.

| Switch | What it does |
| --- | --- |
| `--list <Framesmith.lua>` | Lists the exports in a saved data file |
| `--write <Framesmith.lua> <AddOns folder> <export folder>` | Writes one export (files in subfolders too) |
| `--made-by <addon folder>` | Says whether every file in it (subfolders too) was made by Framesmith |
| `--send <AddOns folder> <addon folder>` | Sends an addon's Design.lua to Framesmith's inbox |
| `--link-send <AddOns folder> <kind> [key=value ...]` | Leaves a message for Framesmith |
| `--link-sync <AddOns folder> <Framesmith.lua>` | Reads Framesmith's messages and says hello |
| `--editors` | Lists the code editors it found |
| `--preview-check` | The WebView2 runtime's version, or why the preview can't show |
| `--version` | Prints the companion's version |
| `--compare <a> <b>` | Compares two versions (-1, 0 or 1) |
| `--check` | Asks GitHub for the newest addon and companion now |
| `--release <release.json> [--addon x.y.z] [--companion x.y.z]` | Reads a saved GitHub release answer, says what's newer |
| `--url-ok <url>` | Says whether a download link would be allowed |
| `--send-error <addon> <error.txt> [note]` | Sends an error the way the Errors tab's Send to Discord does |
| `--self-update [--target <exe>]` | Checks, downloads, verifies and swaps in one go |
| `--verify <exe> <release.json>` | Checks a downloaded exe (size, SHA-256, `--version`) |
| `--install <new exe> [--target <exe>]` | Just the swap, no restart |
| `--cleanup [--target <exe>]` | Deletes leftover `.old` files from an update |
| `--toc-check <addon folder> [interface]` | TOC check |
| `--interface <game root>` | The game's interface number |
| `--lint <file.lua>` | Lua block and bracket check |
| `--bump <file.toc>` | Bumps `## Version` |
| `--package <addon folder> <out folder>` | Release zip |
| `--tga <image> <out.tga> [size]` | Image to TGA |
| `--new-addon <AddOns folder> <Name> [interface]` | New addon from the template |
| `--errors <game root> <SavedVariables folder>` | Saved game errors |
| `--git-commit <addon folder> <message>` | Commit (repo outside the folder) |
| `--deps [--game <root>] [--mine <folder>]` | What it uses (.NET, game, addon, git, Node, Mockery, editor): ok or missing, plus the link |
| `--mock-find [--mine <folder>]` | Where Node and Addon Mockery are |
| `--mock-download node\|mockery` | Downloads one (checked against SHA-256) |
| `--mock-run <addon folder> [--test folder] [--node exe] [--mockery folder]` | A mock test run |
| `--mock-docs [--node exe] [--mockery folder]` | Mockery's API docs update |

`--tray` starts it hidden in the tray.

## Building

Only Windows is needed: it uses the C# compiler and WPF that ship with Windows (.NET Framework 4). No NuGet and nothing downloaded at build time; the two WebView2 DLLs (Microsoft's, BSD license in `lib\webview2\LICENSE.txt`) are in the repo and get packed into the exe.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The exe lands in `bin\` (`-Out <path>` puts it somewhere else, handy while a copy is running). The version comes from `VERSION` (or `-Version x.y.z`).

Tests (both expect `problems: 0`):
- `tests\run-update.ps1`: the update side.
- `tests\run-tools.ps1`: the Advanced tools on a fake game folder.

`tests\make-shots.ps1` remakes the pictures in `docs\images` from a made-up game, so no real account or folder shows in them.

Code is split by part:
- `src\Companion*.cs`: the window, one file per tab or part (Exports, Editor, Watching, Updates, Mock, Preview, Advanced, Deps, Mode).
- `src\*.cs`: the work behind it (Exports, Inbox, Link, Editors, Errors, Game, Toc, Tools, Mock, Preview, Updates, Deps, Prefs, LuaReader).
- `src\Ui\*.xaml`: the window layouts.

Releases: push a `v*` tag. The workflow builds on Windows, runs the tests and attaches the exe to a GitHub release, with the notes from CHANGELOG.md.

## Help and chat

Questions, bugs and showing off what you made: the [Mortarworks Discord](https://discord.gg/FcyJtQF74K) (pick Framesmith when you join). Bugs can also go to [Issues](https://github.com/Mortarworks/FramesmithCompanion/issues).

## License

MIT, see LICENSE.
