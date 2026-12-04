# Changelog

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
