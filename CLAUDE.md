# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build

```powershell
.\build.ps1
# Output: dist\SM Host.exe and dist\SM Host.zip
```

To build and copy the exe into a server folder in one step:

```powershell
.\build.ps1 -ServerDir "<path to a server folder>"
```

Release package: `build.ps1` also writes `dist\SM Host.zip` = `SM Host.exe` + `docs\ИНСТРУКЦИЯ.txt` (user guide in Russian) + `docs\GUIDE.txt` (the same guide in English). After a user-visible change, update both guides and both READMEs (`README.md` is English and the main one, `README.ru.md` is Russian). The README screenshots in `docs\` (copies of `preview\home|servers|settings.png`) are rendered with the English UI (`--preview night en …`). `dist\` is build output and is not committed (see `.gitignore`); publish the exe/zip as GitHub Release assets. `build.ps1` contains Cyrillic, keep it saved as UTF-8 **with BOM** (Windows PowerShell 5.1 reads BOM-less scripts as ANSI).

The build uses `csc.exe` from .NET Framework 4 (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) — no SDK install required. All `*.cs` files in the directory are compiled together. The icon and theme logos are generated from the source pictures `icon-src\night|nether|overworld|deep.png` (a rounded frame on black) by `make-icon.ps1`: it flood-fills the black outside the frame to transparent, crops to the frame and writes `icon.ico` + `icon-256.png` (night) and `logo-nether|overworld|deep.png` (256×256). `build.ps1` runs it when any of those is missing; after changing a source picture run `.\make-icon.ps1` yourself and bump the shortcut icon suffix in `Shortcuts.cs`.

Code comments are written in English (the repository is public, MIT, see `LICENSE`); UI strings stay bilingual via `L.T`.

## Language constraints — C# 5 / .NET Framework 4

The compiler is the .NET 4 `csc.exe`. Several modern C# features are unavailable:

- No string interpolation (`$"..."`), no null-conditional (`?.`), no null-coalescing assignment (`??=`), no `nameof`
- No local functions, no tuples, no pattern matching
- Use `string.Format(...)` or concatenation instead of `$"..."`
- Use `Action<T>` / `Func<T>` delegates; lambdas are fine
- No `async`/`await` — background work goes on explicit `Thread` or `ThreadPool`
- UI callbacks from background threads: `BeginInvoke(new Action(delegate() { ... }))`
- Reference types: `System.Web.Extensions` for JSON (`JavaScriptSerializer`), `System.IO.Compression` for zip, `PresentationCore`/`WindowsBase`/`System.Xaml` (from the framework's `WPF` folder) only for `ImageCache.DecodeWic` — WIC decodes WebP mod icons that GDI+ can't (needs the "WebP Image Extensions" codec, present on Windows 10/11; without it the placeholder cube stays). Use fully qualified `System.Windows.Media.*` names, don't add `using System.Windows;`

## Architecture

The application is a single-process WinForms panel that manages one or more Minecraft server processes as children; several can run at the same time.

### File responsibilities

| File | Responsibility |
|---|---|
| `Panel.cs` | `Program.Main`, `MainForm` window logic (create/select server, `SetState` UI, command box, caption buttons, theme/language, preview), dialogs `ImportPackDialog`, `CreateDialog`, `MsgDialog` |
| `Runs.cs` | Running servers: `ServerRun` per started server (process, output queue, players, TPS, stats, schedule timers), per-server console logs (`LogOf`/`Append`/`LogTo`), start/stop/exit/crash-restart, output parsing, world backups (`WorldBackup`: zip incl. `_nether`/`_the_end`, skips locked files, `auto-*.zip` rotation; the archive is a `.part` file until it is known whether it is complete, `*-partial.zip` = busy files or an unconfirmed save, rotated separately; "stop" waits for a running backup and for "Done", at most a minute for the latter; on a running server `save-off` → `save-all flush` → wait for "Saved the game" → zip → `save-on`), scheduler (`ResetSchedule`/`ScheduleTick`; the next auto backup counts from the newest `auto-*.zip`, so restarts don't postpone it), autostart |
| `Credits.cs` | `partial class MainForm`: the Credits page (`Page.Credits`, last sidebar item) — thanks list (`CardListView`, "Website" buttons open the project sites), "About" card with logo, version from the assembly, authors (`Authors`: SkorpiS, MAKASIN, Kernaz, Kot_Tvoego_Druga; faces are 8×8 crops of their real skins incl. the hat layer, `heads\<name>.png`, embedded by `build.ps1` as `head-<name>.png`; `Heads` fallback) and the "not an official Minecraft product" notice |
| `Schedule.cs` | `ScheduleDialog` — per-server "Schedule and automation" window (autostart, crash restart, auto backup every N h keep M, daily restart HH:MM with chat warnings, timed command); values live in `ServerInfo` (`panel.ini`) |
| `Pages.cs` | `partial class MainForm`: sidebar pages (`enum Page`), `BuildControls`, `DoLayout`, `RebuildBackdrop` per page, server cards, stat tiles/TPS chart, delete/rename server, backups, server.properties settings; `InputDialog` |
| `PropsDialog.cs` | "Advanced settings" window: every `server.properties` key grouped by section with checkboxes / `NeonSlider` / combos / text boxes (known keys described in a static `Def` table, unknown keys go to "Other"); saves only changed keys via `ServerInfo.WriteProps` |
| `Splash.cs` | Startup splash (`Splash.Show/Finish`, `SplashForm` runs on its own STA thread with its own fonts/bitmaps, min 1.5 s) and `ResizeGhost` (used by `MainForm.AnimateResize`: one colour-keyed window over the whole animation area, the snapshot is `StretchBlt`-ed into a moving rect each frame, frames paced by `DwmFlush` — never resize a window per frame, that is what made it choppy) |
| `Shortcuts.cs` | `ShortcutIcons`: writes `%AppData%\McServerPanel\icons\theme-<kind>-v4.ico` (256 PNG + 48/32/16 DIB) and points the program's own `.lnk` shortcuts (Desktop / Start menu, target = this exe, via `WScript.Shell`) at it on startup and theme change; Night restores `exe,0`. Bump the `-v4` suffix if logos change (Explorer icon cache) |
| `Projects.cs` | `ProjectPage` — the Plugins and Mods pages (Modrinth search, categories, paging, detail panel, install/remove); `ImageCache` (icons cached in `%AppData%\McServerPanel\icons`) |
| `Widgets.cs` | Layout controls: `SideNav`, `TabStrip`, `StatTile`, `TpsChart`, `ServerCardList`, `CardListView`, `Pager`, `ChipBar`, `DetailView`, `Heads` (pixel player faces: an author's embedded `head-<nick>.png` if there is one, otherwise generated from the nick; the preview's demo players are the four authors), `Ui2` drawing helpers |
| `Skin.cs` (Logo) | `Logo.For/Create/WindowIcon(ThemeKind)` returns the embedded logo of the theme: `icon.png` (Night) or `logo-nether.png` / `logo-overworld.png` / `logo-deep.png` (256×256, transparent corners, made by `make-icon.ps1` from `icon-src\`; embedded by `build.ps1`). Used by the sidebar, splash and window/taskbar icon (the exe's file icon stays the compiled purple `icon.ico`) |
| `Skin.cs` | Base controls (`NeonButton`, `NeonTextBox`, `NeonCombo`, `NeonCheck`, `ConsoleView`, `PlayersView`, `Stepper`, `GlowLabel`) and `Theme` (palette, fonts) / `Art` (pixel backgrounds per theme) / `Glyph` drawing |
| `Lang.cs` | `L.T(ru, en)` UI language switch (ru, en, and uk/es/pt from the embedded `lang\*.txt` tables) and `%AppData%\McServerPanel\settings.ini` (`lang=ru|en|uk|es|pt`, `theme=`) |
| `Installer.cs` | All network I/O and disk operations: Java download, server core install (Vanilla/Paper/Fabric/Forge/NeoForge), Modrinth search/install for mods and plugins, CurseForge zip import |
| `Catalog.cs` | Loads available versions from Mojang/Fabric/Forge/NeoForge/PaperMC APIs; holds the in-memory version list; purely network + data, no UI |
| `Servers.cs` | `ServerInfo` (reads/writes `panel.ini` per server folder) and `Registry` (reads/writes `%AppData%\McServerPanel\servers.ini` — the global list of known servers) |

### Key data flow

1. **Server list**: `Registry.Load()` scans `servers.ini` and each server's `panel.ini` via `ServerInfo.Load()`. `Registry.ActiveDir` persists the last-selected server.

2. **Install flow**: `CreateDialog` → `Installer.Install(InstallJob)` runs in a background thread; downloads Java (`EnsureJava`), then the core jar or installer, runs `--installServer` for Forge/NeoForge, writes `panel.ini`. Returns a `ServerInfo`.

3. **Server processes** (Runs.cs): `StartServer(s, quiet)` creates a `ServerRun` in `runs` (keyed by `ServerInfo`), redirects stdin/stdout/stderr; output goes to the run's `ConcurrentQueue<string>`, drained every 100 ms by `drainTimer` for all runs; `Inspect(run, line)` parses join/leave/done/TPS/save lines. Each server has its own console log (`LogOf(s)`); the `ConsoleView` shows only the selected server's, `ShowRunView()` swaps console/players/TPS/tiles on selection. `quiet` = no dialogs (autostart, restarts). Port clash with another run or a busy port → offer a free port (or log and skip when quiet). `proc`, `tpsHistory`, `CurRun` are properties for the selected server.

4. **State machine**: `State` enum (`NoServer → Stopped → Starting → Running → Stopping`, plus `Installing` while `Background()` work runs). Each `ServerRun` has its own `State`, changed only via `SetRunState(run, s)` (side effects: bell, first TPS poll, schedule reset). `MainForm.state` is what the window shows; `SetState()` is UI only (enables/disables controls) and is called with `StateOf(current)` when the selection changes.

5. **Backdrop pattern**: `RebuildBackdrop()` draws the entire static background (panels, labels, icons) into a `Bitmap` once after each resize. Only dynamic elements (custom controls) repaint themselves. Skinned controls must be **direct children of `MainForm`** (they read `Parent.Backdrop`), so pages are not containers: `ShowPage(p)` toggles visibility of the controls registered for that page (`AddTo`/`Tab` in `BuildControls`), and shared controls (console, players list, status label, backup list) are re-positioned by `DoLayout` for whichever page shows them.

6. **CurseForge import**: `Installer.ParseCfPack()` extracts the zip's `overrides/` into the server folder (normalising folder names via `NormalizeCfFolder`) and returns `CfPackMeta`. `ImportCfMods()` then downloads each mod — first via CF API (if key provided), falling back to the public `www.curseforge.com/api/v1/mods/{id}/files/{fileId}` endpoint, then CDN URL construction, then Modrinth by slug.

7. **Localization**: every user-visible string is written in place as `L.T("русский", "English")`. Languages (`L.Codes`): `ru`, `en`, `uk`, `es`, `pt` (Brazilian). Russian and English come from the code; `uk`/`es`/`pt` are looked up by the exact English string in `lang\<code>.txt` (embedded by `build.ps1` as `lang-<code>.txt`; lines `English<TAB>translation`, or `English<TAB>Russian<TAB>translation` where one English text has several meanings; `\n` escapes; leading/trailing spaces matter because fragments are glued to names and numbers), falling back to English. **When you add or change an `L.T` string, add its translation to all three `lang\*.txt` files** — check with `--preview … langcheck=<file>` (writes untranslated strings shown on that screen). Don't build sentences from fragments when a `string.Format` with `{0}` works — word order differs between languages. `L.En` means "not Russian" (the English-based branch); use `L.T`, never `L.En ? en : ru`. The language is read once at startup (`L.Load()` in `Main`; with no setting it follows the Windows UI language); the language combo on the Settings page saves it and restarts the program (`--wait-mutex` lets the new instance wait for the old one's mutex). Don't add bare Cyrillic literals.

8. **Themes**: colours live in `Theme` fields set by `Theme.Apply(ThemeKind)` (`Night` = default purple, `Nether`, `Overworld`, `Deep`); `Art.Render(kind)` draws the matching 480×300 pixel background. Use palette fields (`Theme.Selection`, `Theme.PanelFill`, …) instead of hard-coded `Color.FromArgb`. The theme combo on the Settings page calls `MainForm.ApplyTheme`, which switches live (re-renders art, recolours controls and old console lines) and saves `theme=` to `settings.ini`, which `Main` applies on startup.

9. **Preview renders**: `"SM Host.exe" --preview <night|nether|overworld|deep>[>other] <ru|en|uk|es|pt> <out.png> [width height] [page=home|servers|plugins|mods|backups|settings|credits] [dialog=schedule|create|props] [loader=fabric|paper|…] [scroll=N] [langcheck=<file>] [overflow=<file>]` (`dialog=…` saves that window to `out.png`: `create` uses a made-up version list `Catalog.LoadDemo()` and `loader=` picks the loader, `props` writes a temporary `server.properties` with every known key and `scroll=` scrolls its rows; `overflow=` appends controls whose text doesn't fit — buttons, checkboxes, combos, labels, not text drawn on the backdrop) renders (with `a>b` it opens in theme `a` and switches live to `b`) the main window in a demo "server running" state to a PNG (no mutex, no registry writes, no network for plugin/mod lists). It never shows real data: `DemoRegistry()` replaces the server list with two made-up servers (folders on a non-existent `X:` drive) and `UpdateLanLabel` shows made-up LAN/Radmin addresses — keep it that way, the screenshots in `preview\` are published. Use it to check layout/theme changes.

10. **Paper and plugins**: `Loader.Paper` installs `paper.jar` from PaperMC (Fill v3 API, v2 fallback, SHA-256 checked) and a `plugins` folder; TPS is polled with `tps`. The Plugins page only works for Paper servers, the Mods page for Fabric/Forge/NeoForge. Deleting servers, backups and mod/plugin files sends them to the Recycle Bin (`Microsoft.VisualBasic.FileIO`).

11. **Animations**: `Anim` (Skin.cs) is one shared 15 ms timer that ticks `IAnimated` controls only while something moves (`Anim.Start(this)`, return `false` from `Step` when done); `Anim.Approach`/`Follow`/`EaseOut` for values, `HoverFade` (Widgets.cs) for per-item hover fades. Respects Windows "show animations" (`Anim.Enabled`). `Ui2.Button`/`Ui2.Card` take a hover amount 0…1.

### Per-server storage

Each server lives in its own folder. `panel.ini` stores: `name`, `loader`, `mcVersion`, `javaMajor`, `launch`, `password`, `passwordMod`, `memoryGb`, `address`, and the schedule: `autoStart`, `crashRestart`, `autoBackup`, `backupHours`, `backupKeep`, `dailyRestart`, `restartAt`, `timedCommand`, `commandMinutes`, `commandText` (`ServerInfo.Save` rewrites the whole file — add new keys to both `Load` and `Save`). Backups go to `<server>\backups` (`world-*.zip` manual, `auto-*.zip` scheduled). Java runtimes are shared in a `runtimes\jre-N` folder next to the servers, not duplicated per server.
