using System;
using System.Globalization;

namespace AppleMagicBatteryTray
{
    static class UiText
    {
        public static AppLanguage Language { get; set; }

        static string Text(string russian, string english)
        {
            bool useRussian = Language == AppLanguage.Russian ||
                (Language == AppLanguage.System && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru");
            return useRussian ? russian : english;
        }

        public static string Open { get { return Text("Открыть", "Open"); } }
        public static string Refresh { get { return Text("Обновить", "Refresh"); } }
        public static string Exit { get { return Text("Выйти", "Exit"); } }
        public static string NoDevices { get { return Text("Нет подключённых устройств", "No devices connected"); } }
        public static string Checking { get { return Text("Проверка устройств…", "Checking devices…"); } }
        public static string ReadFailed { get { return Text("Не удалось проверить Bluetooth", "Couldn’t check Bluetooth"); } }
        public static string Disconnected { get { return Text("Не подключено", "Disconnected"); } }
        public static string Charging { get { return Text("Заряжается", "Charging"); } }
        public static string NotCharging { get { return Text("Не заряжается", "Not charging"); } }
        public static string Full { get { return Text("Заряд завершён", "Fully charged"); } }
        public static string UnknownCharge { get { return Text("Статус зарядки неизвестен", "Charging status unavailable"); } }
        public static string NoReading { get { return Text("Заряд недоступен", "Battery level unavailable"); } }
        public static string Settings { get { return Text("Настройки", "Settings"); } }
        public static string Back { get { return Text("Назад к устройствам", "Back to devices"); } }
        public static string InterfaceLanguage { get { return Text("Язык интерфейса", "Interface language"); } }
        public static string SystemLanguage { get { return Text("Как в Windows", "System default"); } }
        public static string StartWithWindows { get { return Text("Запускать при входе в Windows", "Start when I sign in to Windows"); } }
        public static string SettingsReadFailed { get { return Text("Автозапуск недоступен", "Startup setting unavailable"); } }
        public static string SettingsSaveFailed { get { return Text("Не удалось сохранить настройку", "Couldn't save setting"); } }

        public static string Updated(DateTime time)
        {
            return String.Format(Text("Обновлено в {0:t}", "Updated at {0:t}"), time);
        }
    }
}
