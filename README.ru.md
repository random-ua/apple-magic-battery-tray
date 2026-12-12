# Apple Magic Battery Tray

[English version](README.md)

Проверяйте заряд клавиатуры, трекпада или мыши Apple прямо из области уведомлений Windows. Нажмите на значок в трее, чтобы увидеть проценты и состояние зарядки. Шестерёнка внизу открывает настройки языка и запуска при входе в Windows.

![Заряд устройств и состояние зарядки в панели рядом с треем](docs/preview.png)

## Скачать

Скачайте ZIP для Windows со страницы [последнего релиза](https://github.com/random-ua/apple-magic-battery-tray/releases/latest), распакуйте его и запустите AppleMagicBatteryTray.exe. Для запуска нужны Windows 10 или 11 и .NET Framework 4.8 либо 4.8.1.

Если значок скрыт, нажмите стрелку рядом с часами. Приложение проверено с Magic Keyboard (0x0267) и Magic Trackpad 2 (0x0265). Для Magic Mouse 2 и других поддерживаемых вариантов нужен совместимый отчёт о заряде Bluetooth HID.

## Сборка из исходников

С установленным .NET SDK выполните из папки проекта:

    dotnet build AppleMagicBatteryTray.csproj -c Release
    Start-Process .\bin\Release\net48\AppleMagicBatteryTray.exe

Проект также можно собрать в Visual Studio с компонентами для классических приложений .NET.
