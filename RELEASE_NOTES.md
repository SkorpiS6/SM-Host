# Release v1.3.0

**Tag:** `v1.3.0`
**Title:** SM Host 1.3.0 — первый публичный релиз / first public release
**Asset:** `SM Host.zip` (`SM Host.exe` + `ИНСТРУКЦИЯ.txt`)

Текст ниже, от «Русский» до конца, вставляется в описание релиза на GitHub.

---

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
- 4 темы оформления и **5 языков интерфейса**: русский, английский, украинский, испанский и бразильский португальский.

**Установка**
1. Скачай `SM Host.zip` ниже и распакуй в любую папку.
2. Запусти `SM Host.exe`.
3. Если Windows пишет «Система Windows защитила ваш компьютер»: нажми **Подробнее**, потом **Выполнить в любом случае**. Программа не подписана сертификатом.

Нужна 64-битная Windows 10 или 11 и .NET Framework 4.5+ (в Windows 10 и 11 уже есть). Java ставить не нужно.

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
- 4 themes and **5 UI languages**: Russian, English, Ukrainian, Spanish and Brazilian Portuguese.

**Install**
1. Download `SM Host.zip` below and unpack it anywhere.
2. Run `SM Host.exe`.
3. If Windows says "Windows protected your PC": click **More info**, then **Run anyway**. The program is not code-signed.

Requires 64-bit Windows 10 or 11 and .NET Framework 4.5+ (already included in Windows 10 and 11). No Java install needed.

## SHA-256

| File | SHA-256 |
|---|---|
| `SM Host.zip` | `6678732641B13E01664BECB28EE134755A998590F8501C7DDF19ED39F55C7B41` |
| `SM Host.exe` | `87AC4119AB4499456D9386CBBD73D212934471006D48DD1DE1C2302D7D01C61C` |

Проверка / Verify (PowerShell, in the folder with the file):

```powershell
Get-FileHash ".\SM Host.exe" -Algorithm SHA256
```

---

Not an official Minecraft product. Not approved by or associated with Mojang or Microsoft. MIT License · SkorpiS, MAKASIN, Kernaz
