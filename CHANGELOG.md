# Changelog

## 0.4.5

- Errors tab: **Send to Discord** sends a saved error from one of our addons (Scrollkeeper, Tradekeeper, Bag Painter, WoWSims Gear Sync, Framesmith) to that addon's #bugs on the Mortarworks Discord. You see exactly what goes first and can add a note. Errors from other people's addons can't be sent

## 0.4.4

- Mock tab shows the scenes page right beside the output, small. Click it (or Open big) for a big window, In browser opens it in your browser
- The live page shows there too, plus a big window, instead of opening your browser (if this PC can't show web pages inside the companion, it still opens your browser)
- Uses Microsoft Edge WebView2, already part of Windows 10 and 11
- README has pictures of every tab now, plus a getting started list

## 0.4.3

- Writes addons Framesmith splits into files in subfolders (UI\Showcase.lua, Core\Init.lua...): makes the folders, backs up and restores them with their subfolders, and still refuses any path that would land outside the addon folder
- Exports list shows those paths in its Files column

## 0.4.2

- Node download only unpacks node.exe (that's all the mock runs), so a long user name or data folder no longer hits Windows' 260-character path limit. If a folder is still too deep, it says so and tells you to set FRAMESMITH_DATA to a short folder
- Run test gets Forever's API docs first when your Mockery has none yet (a fresh download from the command line didn't have them)
- After a Mockery download the companion uses that copy, not an older one it found elsewhere

## 0.4.1

- Checks everything it needs. If .NET Framework is older than 4.5 it says so when it starts and offers Microsoft's download page (4.8 recommended, Windows 10 and 11 already have it)
- About has a new **What it uses** list: .NET Framework, WoW Forever, the Framesmith addon, Git, Node.js, Addon Mockery Forever and your code editor, each found or missing, with its version and a button to get it
- Tools shows a **Get Git** button when git isn't installed; also finds git installed just for you (in your user folder)
- README lists the requirements with links

## 0.4.0

- **Mock** tab (Advanced): Addon Mockery Forever right in the companion. Run your addon in a fake WoW Forever, play its test scenario, get the problem count and a scenes page to look at; or open the live page and click around in your browser. Can run after every build (Ctrl+M runs it)
- Uses the Node and Mockery you have, or downloads them for you (Node from nodejs.org, Mockery from GitHub, both checked against their SHA-256), then gets Forever's API docs
- Picks up your addon's own test folder (test\ or tests\ with addonmock.json), or pick one

## 0.3.0

- Mode and theme are separate now. Theme is just the look (Gold or IDE) and works in both modes; pick it in About/Settings
- Advanced mode actually does more:
  - **Errors** tab: errors the game saved (BugGrabber/BugSack, or any addon's own errors list), counted, filtered, opened in your editor at the exact line
  - **Tools** tab: TOC check (interface vs your game, missing files, files that never load) and a Lua check (missing end, stray end, brackets), after every build if you want; git commit on build (repo kept outside the game folder); release zip (respects .pkgmeta ignore, can bump the version); new addon from a template; image to TGA texture
  - **Data** tab: browse any SavedVariables file (account or character) as a tree, search it, copy values; every backup the companion made, with restore
- Ctrl+K runs the checks, Ctrl+1..6 jump to tabs

## 0.2.0

- Simple and Advanced mode. First start asks which you want, the button at the top right switches any time
- Advanced is for devs: Build / Sync / Updates, SavedVariables, output dir, IDE, auto-build, push to inbox. Compact IDE look, monospace paths, output log with timestamps (errors in red, copy, clear), blue status bar with watch and auto-build state
- Keyboard shortcuts in both modes: Ctrl+B build, Ctrl+E open in IDE, Ctrl+P push, F5 reload, Ctrl+U check for updates, Ctrl+1/2/3 tabs

## 0.1.1

- Framesmith's new icon on the companion: the exe, the window, the tray and the pop-up
- "Write new exports by themselves" remembers what it already wrote, so starting the companion doesn't write (and open) every export again

## 0.1.0

First release on its own.

- Writes addons you export in Framesmith into your AddOns folder (old files backed up)
- Watches exported addons' Design.lua and sends changes back to Framesmith
- Opens addons in your code editor (VS Code, Cursor, VSCodium, Windsurf, Zed, Sublime Text, Notepad++, Notepad or your own pick), also right after writing if you want
- Lets you know when Framesmith or the companion has a new version, and updates itself
