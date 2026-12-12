namespace AppleMagicBatteryTray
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
                if (!Connected) return UiText.Disconnected;
                switch (Charge)
                {
                    case ChargeState.Charging: return UiText.Charging;
                    case ChargeState.NotCharging: return UiText.NotCharging;
                    case ChargeState.Full: return UiText.Full;
                    default: return Percent.HasValue ? UiText.UnknownCharge : UiText.NoReading;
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
