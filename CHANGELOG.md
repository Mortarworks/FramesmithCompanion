# Changelog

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
