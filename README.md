# MicVolumeGuard

Небольшая утилита для Windows 10/11 (иконка в системном трее), которая **не даёт программам самовольно менять громкость микрофона**.

Зачем это нужно: Discord (особенно на аудиодвижке `Experimental` с `offloadAdmControls`), Telegram, голосовой чат в играх и звонки в браузерах могут менять системный уровень микрофона через AGC (автоматическую регулировку усиления). `MicVolumeGuard` отслеживает изменения уровня через Windows Core Audio и мгновенно возвращает выбранный тобой уровень обратно. При этом **сам владелец компьютера может менять уровень свободно**, а кнопка **Mute (отключение микрофона) никогда не трогается**.

---

## Быстрая установка на новом компьютере

Подходит для чистой Windows 10/11. **Права администратора не нужны**, .NET Framework уже встроен в Windows. Git тоже не нужен.

> **Не хочешь компилировать совсем?** Скачай готовый архив с программой `MicVolumeGuard-v1.0.0.zip` на странице **[Releases](https://github.com/kirillrub108/MicVolumeGuard/releases/latest)**, распакуй его и запусти `install.ps1` (или просто запусти `MicVolumeGuard.exe` напрямую). Если Windows SmartScreen при первом запуске покажет синее окно предупреждения для неподписанной программы — нажми «Подробнее» → «Выполнить в любом случае».

### Вариант 1 — одной командой (самый простой)

Нажми **Win + X** → **Терминал Windows** (или PowerShell), вставь эту строку целиком и нажми Enter:

```powershell
$tmp = Join-Path $env:TEMP ('mvg-' + [guid]::NewGuid().ToString('N')); Invoke-WebRequest -Uri 'https://codeload.github.com/kirillrub108/MicVolumeGuard/zip/refs/heads/master' -OutFile "$tmp.zip"; Expand-Archive -Path "$tmp.zip" -DestinationPath $tmp -Force; & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$tmp\MicVolumeGuard-master\install.ps1"; Remove-Item "$tmp.zip" -Force -ErrorAction SilentlyContinue; Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
```

Что произойдёт автоматически:
1. Скачается архив этого репозитория во временную папку и распакуется.
2. Скрипт `build.bat` скомпилирует `MicVolumeGuard.exe` встроенным в Windows компилятором `csc.exe`.
3. Программа скопируется в `%LOCALAPPDATA%\MicVolumeGuard\` (обычно `C:\Users\<ТвойПользователь>\AppData\Local\MicVolumeGuard\`).
4. Пропишется автозагрузка при входе в Windows и задача самовосстановления в Планировщике (каждые 5 минут проверяет, запущена ли программа).
5. Программа сразу запустится, а временные файлы скачивания удалятся.

### Вариант 2 — вручную (или если установлен Git)

1. На странице репозитория нажми **Code → Download ZIP** и распакуй архив **целиком**.
2. В папке с распакованными файлами открой PowerShell (или в адресной строке Проводника набери `powershell` и Enter) и выполни:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
   ```

---

## Как сразу начать пользоваться (первые 2 минуты)

1. **Найди иконку в трее.**
   В правом нижнем углу экрана появится **зелёный кружок с белым микрофоном**.
   На Windows 11 иконки часто прячутся под маленькой стрелочкой **`^`** («Скрытые значки») — нажми её и при желании перетащи значок защиты на видное место, чтобы он был всегда перед глазами.

2. **Что происходит сразу после установки.**
   Программа берёт **микрофон, который сейчас выбран в Windows устройством ввода по умолчанию**, и запоминает его текущий уровень громкости как эталон (например, 100%). С этого момента никакая программа в фоне не сможет его понизить — уровень будет мгновенно восстановлен.

3. **Как поставить свой уровень (например, 80%).**
   - **Самый простой способ:** правый клик по зелёной иконке → **«Эталонный уровень»** → выбрать нужный процент (`40%`, `50%`, `60%`, `70%`, `80%`, `90%`, `100%` или «Другой процент...»).
   - **Через обычный ползунок Windows:** двойной клик по иконке (или меню → «Открыть настройки микрофона Windows») и поменяй ползунок громкости микрофона. **Пока открыто это окно настроек звука**, защита считает изменения ручными и запоминает последний выставленный уровень как новый эталон.
   - Если ползунок уже стоит там, где тебе нужно — просто нажми в меню **«Текущий уровень Windows — сделать эталоном»**.

4. **Как понять, что защита срабатывает.**
   В папке установки есть файл `guard.log` (либо в меню трея нажми «Открыть журнал перехватов»). Там пишется время, на какой уровень программа попыталась сбить громкость, и какое окно было активно в этот момент. Цвет иконки в трее серый — значит защита на паузе; зелёный — защита работает.

5. **Временно отключить защиту.**
   Правый клик по иконке → снять галочку **«Защита включена»**. При повторном включении эталонный уровень сразу восстановится.

6. **Если сменил микрофон / наушники на другой разъём USB.**
   - Если это тот же микрофон, программа найдёт его автоматически по имени.
   - Если подключён **совсем другой** микрофон: сделай его устройством ввода по умолчанию в Windows, затем в меню трея выбери **«Привязать защиту к текущему микрофону по умолчанию»**.

---

## Полное удаление на новом/старом компьютере

Открой PowerShell (где скачана или распакована папка репозитория) и выполни:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1
```

Или если папки с исходниками под рукой нет, выполни эту строку напрямую:

```powershell
Get-Process MicVolumeGuard -ErrorAction SilentlyContinue | Stop-Process -Force; Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name MicVolumeGuard -ErrorAction SilentlyContinue; schtasks /delete /tn MicVolumeGuard /f; Start-Process cmd -WindowStyle Hidden -ArgumentList "/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q `"$env:LOCALAPPDATA\MicVolumeGuard`""
```

Удаляются процесс, ключ автозагрузки, задача планировщика и папка `%LOCALAPPDATA%\MicVolumeGuard`.

---

## Рекомендации для идеального звука (необязательно, но полезно)

Программа `MicVolumeGuard` сама по себе перехватывает любые изменения системного уровня. Но чтобы микрофон звучал максимально ровно и без программного «плавания» усиления внутри приложений:

### 1. Discord
В Discord открой **Настройки (шестерёнка) → Голос и видео (Voice & Video)**:
- **Аудиоподсистема (Audio Subsystem)** → поставь **Standard** (стандарт). Если Discord ругается или просит перезапуск — перезапусти его.
- **Automatic Gain Control (Автоматическая регулировка громкости)** → **выключи**, если она не нужна.

Либо быстро через файл (при **закрытом** Discord в PowerShell — сделает резервную копию `settings.json.bak`):

```powershell
$p = "$env:APPDATA\discord\settings.json"; if (Test-Path $p) { Copy-Item $p "$p.bak" -Force; $j = Get-Content $p -Raw | ConvertFrom-Json; $j.audioSubsystem = 'standard'; $j.offloadAdmControls = $false; $j | ConvertTo-Json -Depth 20 | Set-Content $p -Encoding UTF8 }
```

> Почему ползунок «Громкость входа» в Discord может «не работать» при включённой защите? На Windows этот ползунок в Discord напрямую двигает системный ползунок микрофона. Защита воспринимает это как попытку приложения изменить уровень и возвращает эталон. Меняй громкость микрофона через настройки Windows или трей — в Discord громкость твоего голоса всё равно уйдёт с этим уровнем.

### 2. ИИ-шумоподавление Windows 11 Voice Clarity (необязательно)
На некоторых микрофонах Windows 11 включает встроенный эффект **Voice Clarity** (устройство класса `AudioProcessingObject`, драйвер `VocaEffectPack`). Он обрабатывает звук внутри драйвера и может делать собственную регулировку усиления.

Если хочешь его отключить совсем (для всех микрофонов системы, обратимо):
- Найди в скачанной папке `disable-voice-clarity.ps1`, кликни правой кнопкой → **«Запуск с PowerShell»** и согласись на окно UAC (права администратора). Или выполни в PowerShell **от имени администратора**:
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\disable-voice-clarity.ps1
  ```
- Чтобы вернуть Voice Clarity обратно — запусти от имени администратора `enable-voice-clarity.ps1` (или включи устройство `Voice Clarity` в Диспетчере устройств).

### 3. Настройка «Обнаружение связи» в Windows
Защита автоматически поддерживает её в положении **«Действие не требуется»** (чтобы Windows не глушила звук при звонках).

---

## Возможные вопросы и решения

- **«Не вижу иконку в трее»** — посмотри под стрелку `^` в правом нижнем углу. Если и там её нет, проверь через `Ctrl+Shift+Esc` (Диспетчер задач), запущен ли процесс `MicVolumeGuard`. Если не запущен — открой `%LOCALAPPDATA%\MicVolumeGuard\` и дважды кликни по `MicVolumeGuard.exe`.
- **«Меня слышно тихо, но уровень Windows стоит на 100%»** — значит уровень микрофона никто не сбивал. Проверь:
  1) физическую ручку/колесо громкости микрофона или мьюта на кабеле/наушниках;
  2) усиление внутри самого приложения (например, в Telegram/играх есть свой отдельный ползунок микрофона);
  3) выключено ли шумоподавление/усиление в самой программе звонка.
- **«Хочу перенести на другой ПК без скачивания с GitHub»** — можно просто скопировать папку `%LOCALAPPDATA%\MicVolumeGuard` на флешку и запустить `MicVolumeGuard.exe` на новом компьютере. При первом запуске без `config.ini` он привяжется к микрофону по умолчанию. Для автозагрузки на новом ПК всё же проще запустить `install.ps1` из этого репозитория.

---

## Как устроено внутри (для разработчиков)

- Один файл исходника `MicVolumeGuard.cs` на чистом C# (.NET Framework 4.x, только стандартные библиотеки `System.Windows.Forms`, `System.Drawing`).
- Использует COM-интерфейсы Windows Core Audio: `IMMDeviceEnumerator`, `IAudioEndpointVolume` и `IAudioEndpointVolumeCallback`.
- Изменения от собственных восстановлений помечаются своим `guidEventContext` (`B7E4C91A-2F3D-4A5B-9C8E-6D1F0A3B5C7D`), чтобы программа не реагировала на свои же вызовы и не зацикливалась.
- Ручные изменения распознаются по активному (foreground) процессу: если в момент изменения громкости на переднем плане окно настроек звука Windows (`SystemSettings`, `ApplicationFrameHost`, `control`, `SndVol`, `mmc`, `explorer`, `ShellExperienceHost` и т.п.), новый уровень сохраняется как эталон. Во всех остальных случаях уровень возвращается к эталону.
- Сборка: запусти `build.bat` (использует `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`).

## English summary

**MicVolumeGuard** is a tiny, single-file Windows tray utility that prevents apps (Discord, WebRTC AGC, games, browsers) from automatically changing your microphone input volume. It restores your chosen target level within milliseconds via Core Audio `IAudioEndpointVolume` callbacks, never touches mic mute, and still lets you set volume intentionally via Windows Sound Settings or the tray menu. Runs per-user with no admin rights, autostarts at logon, and self-heals via a 5-minute scheduled task. No network access, no telemetry. Install by running `install.ps1`, uninstall with `uninstall.ps1`.

## Лицензия

[MIT](LICENSE) — можно свободно использовать, изменять и распространять.
