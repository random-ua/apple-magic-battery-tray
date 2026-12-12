using System;
using System.Globalization;

namespace TrayBattery
{
    static class UiText
    {
        static string Text(string russian, string english)
        {
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? russian : english;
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

        public static string Updated(DateTime time)
        {
            return String.Format(Text("Обновлено в {0:t}", "Updated at {0:t}"), time);
        }
    }
}
