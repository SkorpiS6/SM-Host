# Release v1.3.0

**Tag:** `v1.3.0`
**Title:** SM Host 1.3.0 — first public release
**Asset:** `SM Host.zip` (`SM Host.exe` + `GUIDE.txt` + `ИНСТРУКЦИЯ.txt`)

Everything below, from "English" to the end, goes into the release description on GitHub.

---

## English

SM Host is a Windows panel for your own Minecraft server: create, run, mods, backups and access for friends in a couple of clicks. One exe, nothing to install.

**Features**
- Create a server in a couple of clicks: Vanilla, Paper, Fabric, Forge, NeoForge, plus OptiFine for players. Java is downloaded automatically.
- Several servers at once, each with its own console, players, TPS and schedule.
- Monitoring: TPS, memory, CPU, players, TPS chart.
- Plugins and mods from Modrinth, CurseForge modpack import.
- Live world backups without kicking players, restore with a safety copy.
- Schedule: autostart, restart after a crash, auto backups, daily restart with chat warnings, timed command.
- Every server.properties setting in one window, login password via EasyAuth or LoginMod, addresses for friends and a Playit.gg button.
- 4 themes with a matching logo and **5 UI languages**: English, Russian, Ukrainian, Spanish and Brazilian Portuguese.

**Install**
1. Download `SM Host.zip` below and unpack it anywhere.
2. Run `SM Host.exe`.
3. If Windows says "Windows protected your PC": click **More info**, then **Run anyway**. The program is not code-signed.

Requires 64-bit Windows 10 or 11 and .NET Framework 4.5+ (already included in Windows 10 and 11). No Java install needed. The full guide is in `GUIDE.txt` inside the archive.

## Русский

SM Host — панель для своего сервера Minecraft на Windows: создание, запуск, моды, бэкапы и доступ для друзей в пару кликов. Один exe, без установки.

**Что умеет**
- Создание сервера в пару кликов: Vanilla, Paper, Fabric, Forge, NeoForge, плюс OptiFine для игроков. Java скачивается сама.
- Несколько серверов одновременно, у каждого своя консоль, игроки, TPS и расписание.
- Мониторинг: TPS, память, CPU, игроки, график TPS.
- Плагины и моды с Modrinth, импорт сборок CurseForge.
- Бэкапы мира на ходу, без кика игроков, восстановление со страховочной копией.
- Расписание: автозапуск, перезапуск после падения, автобэкапы, ежедневный перезапуск с предупреждением в чат, команда по таймеру.
- Все параметры server.properties в одном окне, пароль для входа через EasyAuth или LoginMod, адреса для друзей и кнопка Playit.gg.
- 4 темы оформления со своим логотипом и **5 языков интерфейса**: английский, русский, украинский, испанский и бразильский португальский.

**Установка**
1. Скачай `SM Host.zip` ниже и распакуй в любую папку.
2. Запусти `SM Host.exe`.
3. Если Windows пишет «Система Windows защитила ваш компьютер»: нажми **Подробнее**, потом **Выполнить в любом случае**. Программа не подписана сертификатом.

Нужна 64-битная Windows 10 или 11 и .NET Framework 4.5+ (в Windows 10 и 11 уже есть). Java ставить не нужно. Подробная инструкция — `ИНСТРУКЦИЯ.txt` в архиве.

## SHA-256

| File | SHA-256 |
|---|---|
| `SM Host.zip` | `CA05F50107036E2360579275E1B01C31D59B2FE9962B0CA0C69D23C6DB4A6A14` |
| `SM Host.exe` | `1670390CC135A6587EEA5A7223CA182BB20107A150EFBB0DEE95046391BC7930` |

Verify / Проверка (PowerShell, in the folder with the file):

```powershell
Get-FileHash ".\SM Host.exe" -Algorithm SHA256
```

---

Not an official Minecraft product. Not approved by or associated with Mojang or Microsoft. MIT License · SkorpiS, MAKASIN, Kernaz, Kot_Tvoego_Druga
