# Виджет «Температура диска» для панели «Виджеты» Windows 11

Виджет показывает температуру накопителей (NVMe/SATA), график за последнее время и, при желании, фиксируется на выбранном диске. Работает поверх общей службы `HardwareMonitorService` из `..\..\Service` и не открывает LibreHardwareMonitor самостоятельно.

## Скриншоты

| Small | Medium | Large |
| --- | --- | --- |
| ![Small](docs/widget-small.png) | ![Medium](docs/widget-medium.png) | ![Large](docs/widget-large.png) |

## Возможности

- Размеры **Small / Medium / Large**.
- Подписка у службы только на нужные датчики: `HardwareTypes = ["Storage"]`, `SensorTypes = ["Temperature", "Level", "Load", "Factor"]`. Служба открывает LibreHardwareMonitor с группами `Cpu, Motherboard, Controller, Storage` (объединение подписок всех активных виджетов).
- Основной датчик диска — `Composite Temperature` (при отсутствии берётся первая обычная температура, но не `Warning`/`Critical`). Значения округляются до 0,1 °C.
- Дополнительные датчики выбранного диска: `Used Space` (занято, %), `Life` (ресурс, %; при отсутствии — `100 − Percentage Used`), `Power On Hours` (наработка, ч), `Total Activity` (активность, %). Если датчик недоступен, показывается `—`.
- История температур хранится в провайдере по каждому диску (до 60 точек). Максимум тоже ведётся по истории с момента запуска провайдера.
- Цветовая шкала накопителей (отличается от процессорной):
  - **НОРМА** — до 59 °C, `#2DA44E`;
  - **ТЕПЛО** — 60–69 °C, `#E0A100`;
  - **ГОРЯЧО** — 70–79 °C, `#E67E22`;
  - **КРИТИЧНО** — от 80 °C, `#D93025`.
- Крупное значение температуры и график рисуются в PNG (System.Drawing) для точной типографики; график с подписями шкалы над линиями, полупрозрачной заливкой и точкой на конце.
- Large-размер: 4-цветная шкала с выделением текущего диапазона, плитки `РЕСУРС` (`Life`, %), `НАРАБОТКА` (`Power On Hours`, ч), `АКТИВНОСТЬ` (`Total Activity`, %), `ОБНОВЛЕНО`, строка с остальными дисками.
- При обновлениях шаблон Adaptive Card отправляется только когда он меняется (обычно отправляется только `Data`).

## Настройка диска

В манифесте у виджета включено `IsCustomizable="true"`, провайдер реализует `IWidgetProvider2.OnCustomizationRequested` и `IWidgetProviderAnalytics`.

В меню `…` → **Customize Widget** открывается форма настройки:

- выпадающий список **Авто (самый горячий)** или конкретный накопитель (с текущей температурой в подписи);
- кнопки **Сохранить** и **Отмена**.

Выбор сохраняется в `CustomState` виджета (полное имя диска или пустая строка для режима «Авто») и восстанавливается в `RecoverWidgets` при перезапуске провайдера. После `Сохранить`/`Отмена`/закрытия формы по `X` виджет выходит из режима настройки (в том числе по аналитике `exitCustomization`) и возвращается к обычной карточке.

> Важно: пакет объявляет зависимость `Microsoft.WindowsAppRuntime.2` (минимум `2.7.2.0`). Её прокси-стабы для WinRT-интерфейсов виджет-провайдера (`IWidgetProvider2` и др.) нужны, чтобы хост мог вызвать кастомизацию; без этой зависимости `OnCustomizationRequested` не доходит до провайдера, а в форме показывается обычная карточка.

## Размеры

- **Small** — фон-график 268×88, крупная температура в формате `55°` (без `C`), справа сокращённое имя диска (`980 PRO 1TB`).
- **Medium** — заголовок с полным именем диска и временем обновления, крупная температура `55 °C`, в правом верхнем углу графика `Занято: 25%` (отступы как у названия диска в Small — 12 px), график 268×210 с подписями шкалы, снизу `Макс: 55 °C` слева и сводка по другим дискам справа (`980 PRO 1TB · 50 °C`, при нескольких — `Ещё N: до X °C`, при одном диске — `Порог: 81 °C`).
- **Large** — имя диска, крупная температура, в правом верхнем углу графика `Занято: 25%`, график 268×168, шкала-легенда, плитки 2×2 (`РЕСУРС`, `НАРАБОТКА` / `АКТИВНОСТЬ`, `ОБНОВЛЕНО`) и строка `Ещё: 980 PRO 1TB — 50 °C`.

Сокращение имён (`DriveNameFormatter.Shorten`) убирает префиксы-вендоры и `SSD/NVMe/PCIe/M.2/-`: `Samsung SSD 970 EVO Plus 2TB` → `970 EVO Plus 2TB`.

## Требования

- Windows 11 с панелью «Виджеты» (проверено на Windows 11 build 26300, x64).
- Установленная и запущенная служба `HardwareMonitorService` (см. `..\Service\README.md`). Виджет не собирает и не ставит службу сам, но `install.ps1` умеет установить её из `..\Service\dist\HardwareMonitorService.exe`, если её нет.
- Пакет `Microsoft.WindowsAppRuntime.2` версии `2.7.2.0` или новее.
- Для сборки: .NET SDK 10, `winapp` CLI (Windows App SDK / Developer CLI).

## Сборка и установка

```powershell
cd <папка репозитория DriveTemperatureWidget>

# тесты
dotnet test .\Drive.sln -c Release

# сборка MSIX (dist\DriveTemperatureWidget.msix) и dev-сертификата (dist\DriveTemperatureWidget.pfx/.cer)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\package.ps1

# установка (из PowerShell с правами администратора)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\install.ps1

# удаление пакета (служба не затрагивается)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\uninstall.ps1
```

`install.ps1` требует повышения прав: проверяет/ставит `HardwareMonitorService`, удаляет предыдущую версию пакета, импортирует сертификат в `LocalMachine\TrustedPeople` и ставит MSIX. Если сертификат уже импортирован, для итераций достаточно:

```powershell
Get-Process -Name 'DriveTemperature.WidgetProvider' -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Get-AppxPackage -Name DriveTemperatureWidget | Remove-AppxPackage
Add-AppxPackage .\dist\DriveTemperatureWidget.msix -ForceApplicationShutdown
```

После переустановки пакета закреплённый виджет и его `CustomState` сбрасываются — закрепите виджет заново через `Win+W` → `+`.

Проверка без панели виджетов (подключается к службе и печатает JSON):

```powershell
$exe = Join-Path (Get-AppxPackage -Name DriveTemperatureWidget).InstallLocation 'DriveTemperature.WidgetProvider.exe'
Start-Process -FilePath $exe -ArgumentList @('--self-test', '--wait', '25', '--output', "$env:TEMP\drive-selftest.json") -Wait
```

## Журнал и диагностика

- Журнал провайдера в упакованном виде: `%LOCALAPPDATA%\Packages\DriveTemperatureWidget_fmjy10q6mw6m8\LocalState\DriveTemperatureWidget\provider.log` (при запуске вне пакета — `%LOCALAPPDATA%\DriveTemperatureWidget\provider.log`).
- Журнал службы: `C:\ProgramData\HardwareMonitorService\logs\service.log`.
- Значение `CustomState` и лог событий (`OnActionInvoked`, `OnCustomizationRequested`, `OnAnalyticsInfoReported`, `Drives available`) помогают проверить выбор диска.

При первом подключении после закрепления виджет может несколько секунд показывать «Ожидание данных о накопителях»: служба переоткрывает LibreHardwareMonitor, добавляя группу `Storage`.

## Тесты

`tests\Drive.Tests` (xUnit, 56 тестов): шкала температур, выбор датчиков (температура, занято, ресурс, наработка, активность) и сокращение имён, история и максимумы по дискам, рендер графика/легенды, сборка Adaptive Card (включая карточку настройки с `Input.ChoiceSet` и статусные карточки).

## Структура

```
Drive\
  Drive.sln
  src\Drive.WidgetCore\        модель (DriveInfo, DriveSensorSelector, DriveHistoryTracker),
                               шкала, Adaptive Cards, PNG-графика
  src\Drive.WidgetProvider\    COM-провайдер виджета: WidgetProvider, WidgetHostController,
                               подписка на службу, настройка диска, SelfTest
  tests\Drive.Tests\           модульные тесты
  packaging\                   Package.appxmanifest, ассеты и скриншот для панели виджетов
  scripts\                     package.ps1, install.ps1, uninstall.ps1
  docs\                        скриншоты размеров
  dist\                        результат сборки (MSIX, сертификат)
```
