# Release v1.3.2

**Tag:** `v1.3.2`
**Title:** SM Host 1.3.2
**Asset:** `SM Host.zip` (`SM Host.exe` + `GUIDE.txt` + `ИНСТРУКЦИЯ.txt`)

Everything below, from "What's new" to the end, goes into the release description on GitHub.

---

## What's new in 1.3.2 / Что нового

**English**

> **Security fix, please update.** A specially made modpack archive could write files outside the server folder during import. Such files are now skipped, and the import log says how many.

- **Backups are safer.** Stop, Restart and closing the program wait until the world copy is finished. If the server exits during the copy, the copy is made again.
- **Incomplete copies are marked.** If the server didn't confirm the save, or an auto backup skipped busy files, the name ends in `-partial.zip`. Such copies never push out the complete ones.
- **Restoring is safer.** If the current world can't be saved first, it is left untouched.
- **Stop works while the server is starting.** The server stops as soon as it is up; if it doesn't report that within a minute, the stop command is sent anyway.
- **No server is left running** after you close the program, even if it was starting at that moment.
- Memory and the address for friends are no longer reset when the program starts.
- Difficulty and game mode are saved correctly on versions before 1.14.
- The panel no longer gets in the way when the server saves `server.properties`. On old versions (1.12.2 and Forge for it) that could flood the console with errors and leave the server shown as "Starting".
- Servers on a disconnected drive stay in the list.
- A two-line server description (MOTD) survives saving.
- The import window can't be closed halfway through, and an import error no longer closes the program.

**Known issue:** closing the window in the first half-second after it appears can crash the program. Wait until the window has fully appeared.

**Русский**

> **Исправление безопасности, обновитесь.** Специально сделанный архив сборки мог при импорте записать файлы за пределы папки сервера. Теперь такие файлы пропускаются, а в логе импорта видно, сколько их было.

- **Бэкапы надёжнее.** «Остановить», «Перезапустить» и закрытие программы ждут, пока мир скопируется. Если сервер завершился посреди копирования, копия делается заново.
- **Неполные копии помечены.** Если сервер не подтвердил сохранение или автобэкап пропустил занятые файлы, имя заканчивается на `-partial.zip`. Полные копии такие не вытесняют.
- **Восстановление надёжнее.** Если текущий мир не удалось сначала сохранить, он остаётся нетронутым.
- **«Остановить» работает и во время запуска.** Сервер остановится, как только запустится, а если за минуту об этом не сообщит, команда остановки уйдёт всё равно.
- **Сервер не остаётся работать** после закрытия программы, даже если в этот момент он запускался.
- Память и адрес для друзей больше не сбрасываются при запуске программы.
- Сложность и режим игры правильно сохраняются на версиях до 1.14.
- Панель больше не мешает серверу сохранять `server.properties`. На старых версиях (1.12.2 и Forge для неё) из-за этого консоль могло завалить ошибками, а сервер так и показывался как «Запускается».
- Серверы на отключённом диске остаются в списке.
- Описание сервера (MOTD) в две строки не портится при сохранении.
- Окно импорта нельзя закрыть на середине, а ошибка импорта больше не закрывает программу.

**Известная проблема:** если закрыть окно в первые полсекунды после появления, программа может вылететь. Дождитесь, пока окно появится полностью.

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
| `SM Host.zip` | `72968EEF900722455599465413A51971457C5D5D50C1D5B2C142329478F90DD0` |
| `SM Host.exe` | `0D29418FEF534AAE5B2BB4DA577FF0A47179363F74290384334A0AE919A16953` |

Verify / Проверка (PowerShell, in the folder with the file):

```powershell
Get-FileHash ".\SM Host.exe" -Algorithm SHA256
```

---

Not an official Minecraft product. Not approved by or associated with Mojang or Microsoft. MIT License · SkorpiS, MAKASIN, Kernaz, Kot_Tvoego_Druga
