# SM Host

**English** · [Русский](README.ru.md)

A Windows panel for your own Minecraft server: create, run, mods, backups and access for friends in a couple of clicks.

[⬇ Download the latest version](../../releases/latest)

![Main window: a running server with TPS, memory and console](docs/screenshot-main.png)

## Screenshots

| My servers: two servers running at once | Server and program settings |
|---|---|
| ![My servers: two running servers, TPS chart and console](docs/screenshot-forge.png) | ![Settings](docs/screenshot-settings.png) |

## Features

- **Create a server in a couple of clicks.** Vanilla, Paper, Fabric, Forge and NeoForge, plus OptiFine (Vanilla with a link to the official OptiFine download for players). Versions come from the Mojang, Fabric, Forge, NeoForge and PaperMC APIs.
- **Downloads are verified.** Server jars are checked by SHA-1 or SHA-256. The EULA is accepted when you create a server, and old versions get the Log4Shell fix automatically.
- **No Java install needed.** The panel downloads the right Eclipse Temurin (Adoptium) version itself. The runtime is shared by all servers, and if a server folder was moved to another PC, the missing Java is downloaded on start.
- **Several servers at once.** Each has its own console, players, TPS and schedule. The panel catches port clashes and offers a free port, and warns you if the memory you give a server is close to your total RAM.
- **Monitoring.** TPS, memory, CPU, player count, TPS chart and uptime. TPS is polled quietly, the answers don't clutter the console.
- **Players.** Online list with pixel heads. From the menu you can op or deop, kick, ban or message a player.
- **Console.** Command history with the arrow keys and TAB completion (commands and player names).
- **Plugins and mods from Modrinth.** Plugins for Paper, mods for Fabric, Forge and NeoForge: search, categories, project page, install with dependencies, removal to the Recycle Bin.
- **CurseForge modpack import** from a zip or a share link (needs your own CurseForge API key).
- **Live world backups** without kicking players. The Nether and the End are included, and restoring first makes a safety copy of the current world. Stop and Restart wait until the copy is finished, and a copy that may be incomplete is marked `-partial.zip` and never pushes out the complete ones.
- **Schedule.** Start together with the panel, restart after a crash (at most 3 times in 10 minutes), auto backups with rotation, daily restart with chat warnings, timed command.
- **server.properties without Notepad.** The main options are on the Settings page, everything else is in the Advanced settings window. Only the changed lines are saved.
- **Login password** via the EasyAuth mod (Fabric) or LoginMod (Forge and NeoForge).
- **Access for friends.** Addresses for this PC, your home network and Radmin VPN, an "Address for friends" field and a Playit.gg button.
- **Looks.** 4 themes (Purple night, Nether, Overworld, Deep Dark) with a matching logo, UI in five languages (English, Russian, Ukrainian, Spanish and Brazilian Portuguese), animations that follow the Windows "Show animations" setting.
- **Small things.** Quick buttons for the server, mods, config, logs and world folders, world recreation, renaming and deleting a server to the Recycle Bin. A second copy of the panel won't start, it just tells you the panel is already open.

## System requirements

- **OS:** 64-bit Windows 10 or 11. It may work on 7 and 8.1, but that isn't tested, and downloads won't work without TLS 1.2.
- **.NET Framework 4.5** or newer. Windows 10 and 11 already have it.
- **RAM:** 4 GB or more, 8 GB+ is better. A server gets at least 2 GB; by default half of your RAM, but no more than 6 GB.
- **Internet** is needed to create servers and to download Java, mods and plugins. Servers you already have start without it.
- **Java** isn't needed, the panel downloads it.

## Installation

There is no installer, the program is portable.

1. Download the archive with `SM Host.exe` from [Releases](../../releases/latest).
2. Unpack it to any folder and run `SM Host.exe`.
3. If Windows says "Windows protected your PC": click **More info**, then **Run anyway**. The program isn't code-signed, so Windows doesn't know it.

New servers are created in a `Servers` folder next to the exe by default. The panel keeps its own settings in `%AppData%\McServerPanel`.

The archive also has a detailed guide: `GUIDE.txt` (English) and `ИНСТРУКЦИЯ.txt` (Russian).

### Check that the file wasn't tampered with

Every release lists the SHA-256 checksum. Open PowerShell in the folder with the file and run:

```powershell
Get-FileHash ".\SM Host.exe" -Algorithm SHA256
```

The hash must match the one in the release.

## Your first server

1. Create a server: pick a loader (Vanilla, Paper, Fabric, Forge or NeoForge) and a game version.
2. The panel downloads the server and Java and accepts the [Minecraft EULA](https://aka.ms/MinecraftEULA). By creating a server you agree to it.
3. Click "Start".
4. Copy the address from the "Address for friends" field and send it to your friends.

## FAQ

**The server doesn't start.** Look at the last lines in the panel's console, they usually say why it stopped. Common causes: the port is taken (the panel offers a free one) or not enough memory.

**A friend can't join.** On a local network nothing needs to be set up. Over the internet there are three ways: open port `25565` in Windows Firewall and forward it on your router, play over Radmin VPN, or click the Playit.gg button.

**My antivirus complains about the .exe.** Unsigned home-made programs sometimes get false positives. Compare the SHA-256 with the release.

**How do I update the panel?** Download the new version from Releases and replace `SM Host.exe`. Settings live in `%AppData%\McServerPanel` and servers in their own folders, so they stay.

## For developers

C# and WinForms on .NET Framework 4.x, no third-party libraries: JSON via `System.Web.Extensions`, zip via `System.IO.Compression`. All controls and drawing are custom. It's built with the system `csc.exe` by `build.ps1`, no Visual Studio or SDK needed:

```powershell
.\build.ps1
```

## Support the authors

SM Host is free. If the panel helped you, you can chip in:

[☕ Support on Donatello](https://donatello.to/SkorpiS)

Thank you! SkorpiS, MAKASIN, Kernaz and Kot_Tvoego_Druga

## License

The code is open under the MIT license, see [LICENSE](LICENSE). You can use, change and share it as long as you keep the line with the authors.

Not an official Minecraft product. Not approved by or associated with Mojang or Microsoft.

Authors: SkorpiS, MAKASIN, Kernaz and Kot_Tvoego_Druga
