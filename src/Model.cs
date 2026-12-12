using System;
using System.Collections.Generic;
using System.Linq;

namespace TrayBattery
{
    enum DeviceKind { Keyboard, Trackpad, Mouse }

    sealed class BatteryDevice
    {
        public readonly DeviceKind Kind;
        public readonly string Name;
        public readonly string Model;
        public readonly bool Connected;
        public readonly int? Percent;

        public BatteryDevice(DeviceKind kind, string name, string model, bool connected, int? percent)
        {
            Kind = kind;
            Name = name;
            Model = model;
            Connected = connected;
            Percent = connected ? percent : null;
        }

        public string Status
        {
            get { return !Connected ? "Не подключено" : Percent.HasValue ? "Подключено" : "Заряд недоступен"; }
        }

        public static string Category(DeviceKind kind)
        {
            switch (kind)
            {
                case DeviceKind.Keyboard: return "Клавиатура";
                case DeviceKind.Trackpad: return "Трекпад";
                default: return "Мышь";
            }
        }

        public static BatteryDevice[] IncludeMissing(IEnumerable<BatteryDevice> devices)
        {
            var rows = new List<BatteryDevice>();
            foreach (DeviceKind kind in Enum.GetValues(typeof(DeviceKind)))
            {
                var matches = devices.Where(d => d.Kind == kind).OrderBy(d => d.Name).ToArray();
                if (matches.Length == 0)
                    rows.Add(new BatteryDevice(kind, Category(kind), "", false, null));
                else
                    rows.AddRange(matches);
            }
            return rows.ToArray();
        }

        public static BatteryDevice[] Demo()
        {
            return IncludeMissing(new[]
            {
                new BatteryDevice(DeviceKind.Keyboard, "Magic Keyboard", "Клавиатура", true, 18),
                new BatteryDevice(DeviceKind.Trackpad, "Magic Trackpad", "Трекпад", true, 72)
            });
        }
    }
}
