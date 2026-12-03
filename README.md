# Framesmith Companion

The Windows side of [Framesmith](https://github.com/Mortarworks/Framesmith), the in-game addon UI designer for WoW Forever.

- **Exports**: in game you Export and pick "Save for the Windows companion", then /reload. The companion reads Framesmith's saved data and writes the addon into your `Interface\AddOns` folder. Old files get backed up first.
- **Watching**: change an exported addon's `Design.lua` outside the game and a little pop-up asks if it should go back to Framesmith. After /reload, Framesmith asks what to do with it.
- **Your editor**: open a written addon in VS Code, Cursor, VSCodium, Windsurf, Zed, Sublime Text, Notepad++ or any editor you pick. It can open by itself after writing too.
- **Updates**: tells you when Framesmith or the companion has a new version, and can update itself.

## Getting it

Grab `Framesmith-Companion.exe` from [Releases](https://github.com/Mortarworks/FramesmithCompanion/releases) and run it. It's one file and doesn't need an installer. It finds the game by itself (or you can point it at your folders).

## Building

Only Windows is needed: it uses the C# compiler and WPF that ship with Windows (.NET Framework 4).

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The exe lands in `bin\`. `tests\run-update.ps1` tests the update side (expect `problems: 0`).

Releases: push a `v*` tag and the workflow builds it and attaches the exe to a GitHub release.

## License

MIT, see LICENSE.
