namespace TrayBattery
{
    enum DeviceKind { Keyboard, Trackpad, Mouse }
    enum ChargeState { Unknown, NotCharging, Charging, Full }

    sealed class BatteryDevice
    {
        public readonly DeviceKind Kind;
        public readonly string Name;
        public readonly string Model;
        public readonly bool Connected;
        public readonly int? Percent;
        public readonly ChargeState Charge;

        public BatteryDevice(DeviceKind kind, string name, string model, bool connected, int? percent,
            ChargeState charge = ChargeState.Unknown)
        {
            Kind = kind;
            Name = name;
            Model = model;
            Connected = connected;
            Percent = connected ? percent : null;
            Charge = connected ? charge : ChargeState.Unknown;
        }

        public string Status
        {
            get
            {
                if (!Connected) return "Не подключено";
                switch (Charge)
                {
                    case ChargeState.Charging: return "Заряжается";
                    case ChargeState.NotCharging: return "Не заряжается";
                    case ChargeState.Full: return "Заряд завершён";
                    default: return Percent.HasValue ? "Статус зарядки неизвестен" : "Заряд недоступен";
                }
            }
        }

        public static BatteryDevice[] Demo()
        {
            return new[]
            {
                new BatteryDevice(DeviceKind.Keyboard, "Magic Keyboard", "", true, 18, ChargeState.NotCharging),
                new BatteryDevice(DeviceKind.Trackpad, "Magic Trackpad", "", true, 72, ChargeState.Charging)
            };
        }
    }
}
