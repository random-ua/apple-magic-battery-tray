# Apple Magic Battery Tray

[Russian version](README.ru.md)

Check the battery on your Apple Bluetooth keyboard, trackpad, or mouse right from the Windows notification area. Click the tray icon to see battery levels and charging status. The gear button lets you choose a language or have the app start when you sign in.

![Battery levels and charging status in the Windows tray popup](docs/preview.png)

## Download

Get the Windows ZIP from the [latest release](https://github.com/random-ua/apple-magic-battery-tray/releases/latest). Extract it and run AppleMagicBatteryTray.exe. The app runs on Windows 10 and 11 with .NET Framework 4.8 or 4.8.1.

If the icon is hidden, use the arrow next to the clock to find it. The app has been tested with the Magic Keyboard (0x0267) and Magic Trackpad 2 (0x0265). Magic Mouse 2 and other supported variants need a compatible Bluetooth HID battery report.

## Build from source

With a supported .NET SDK installed, run this from the repository root:

    dotnet build AppleMagicBatteryTray.csproj -c Release
    Start-Process .\bin\Release\net48\AppleMagicBatteryTray.exe

You can also build the project in Visual Studio with the .NET desktop development workload.
