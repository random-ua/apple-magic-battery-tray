# TrayBattery

[Read in English](README.md)

Утилита для Windows, которая показывает заряд Apple Magic Keyboard, Magic Trackpad 2 и Magic Mouse 2 в области уведомлений. Нажмите на значок в трее, чтобы увидеть подключённые устройства. Шестерёнка внизу слева открывает настройки языка и автозапуска.

![Панель TrayBattery с демонстрационными данными](docs/preview.png)

## Сборка и запуск

Для запуска нужны Windows 10/11 и .NET Framework 4.8 или 4.8.1. Для сборки нужен поддерживаемый .NET SDK. Из папки проекта выполните:

    dotnet build TrayBattery.csproj -c Release
    Start-Process .\bin\Release\net48\TrayBattery.exe

Проект также можно открыть и собрать в Visual Studio с компонентами для классических приложений .NET. При сборке через .NET SDK эталонные сборки для .NET Framework загружаются с NuGet, если их нет локально.

Если значок скрыт, раскройте меню ^ рядом с часами.

TrayBattery читает заряд по Bluetooth HID. Проверено с Magic Keyboard (0x0267) и Magic Trackpad 2 (0x0265). Для других моделей нужен совместимый HID-отчёт.
