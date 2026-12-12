# TrayBattery

[Читать по-русски](README.ru.md)

A Windows tray utility for checking the battery of Apple Magic Keyboard, Magic Trackpad 2, and Magic Mouse 2. Click the tray icon to see connected devices. The gear at the bottom left opens language and startup settings.

![TrayBattery with sample battery readings](docs/preview.png)

## Build and run

Running TrayBattery requires Windows 10 or 11 and .NET Framework 4.8 or 4.8.1. To build it, use a supported .NET SDK and run these commands from the project folder:

    dotnet build TrayBattery.csproj -c Release
    Start-Process .\bin\Release\net48\TrayBattery.exe

You can also open the project in Visual Studio with the .NET desktop development workload. The .NET SDK restores the .NET Framework reference assemblies from NuGet when needed.

If the icon is hidden, open the overflow area next to the clock. TrayBattery reads battery data over Bluetooth HID and has been tested with Magic Keyboard (0x0267) and Magic Trackpad 2 (0x0265). Other models require a compatible HID report.
