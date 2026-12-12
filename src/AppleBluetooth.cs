using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace AppleMagicBatteryTray
{
    static class AppleBluetooth
    {
        const int HidSuccess = 0x110000;
        const ushort BatterySystem = 0x85, ChargingUsage = 0x44, FullyChargedUsage = 0x46;
        const byte BatteryReportId = 0x90;
        static readonly IntPtr InvalidHandle = new IntPtr(-1);
        static readonly Regex BluetoothAddress = new Regex(
            @"^BTHENUM\\(?:DEV_([0-9A-F]{12})\\|\{[^}]+\}.*&([0-9A-F]{12})_C[0-9A-F]+$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static BatteryDevice[] Read()
        {
            var devices = new Dictionary<ulong, BatteryDevice>();
            Guid hidGuid;
            HidD_GetHidGuid(out hidGuid);
            IntPtr set = SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set == InvalidHandle) throw new Win32Exception();

            try
            {
                for (uint i = 0; ; i++)
                {
                    var entry = new InterfaceData { Size = Marshal.SizeOf(typeof(InterfaceData)) };
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, i, ref entry))
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (error == 259) break; // ERROR_NO_MORE_ITEMS
                        throw new Win32Exception(error);
                    }
                    uint size;
                    SetupDiGetDeviceInterfaceDetail(set, ref entry, IntPtr.Zero, 0, out size, IntPtr.Zero);
                    if (size == 0) continue;

                    var node = new DeviceData { Size = Marshal.SizeOf(typeof(DeviceData)) };
                    IntPtr detail = Marshal.AllocHGlobal(checked((int)size));
                    try
                    {
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetailWithNode(set, ref entry, detail, size, out size, ref node))
                            continue;
                        string path = Marshal.PtrToStringUni(IntPtr.Add(detail, 4));
                        ReadInterface(path, node.DevInst, devices);
                    }
                    finally { Marshal.FreeHGlobal(detail); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }

            return devices.Values.OrderBy(device => device.Kind).ThenBy(device => device.Name).ToArray();
        }

        static void ReadInterface(string path, uint node, IDictionary<ulong, BatteryDevice> devices)
        {
            const string vendor = "vid&0001004c_pid&";
            int vendorIndex = path.IndexOf(vendor, StringComparison.OrdinalIgnoreCase);
            if (vendorIndex < 0) return;
            int start = vendorIndex + vendor.Length;
            int pid;
            if (path.Length < start + 4 ||
                !int.TryParse(path.Substring(start, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out pid))
                return;

            DeviceKind kind;
            string model;
            if (!Identify(pid, out kind, out model)) return;
            ulong address;
            if (!TryGetBluetoothAddress(node, out address)) return;

            BatteryDevice existing;
            if (devices.TryGetValue(address, out existing) && existing.Percent.HasValue) return;

            var info = new BluetoothInfo { Size = Marshal.SizeOf(typeof(BluetoothInfo)), Address = address };
            bool haveInfo = BluetoothGetDeviceInfo(IntPtr.Zero, ref info) == 0;
            string name = haveInfo && !string.IsNullOrWhiteSpace(info.Name) ? info.Name : model;
            // A currently enumerated HID device is the fallback if Windows cannot query its radio.
            bool connected = !haveInfo || info.Connected != 0;
            ChargeState charge = ChargeState.Unknown;
            int? percent = connected ? ReadBattery(path, out charge) : null;
            devices[address] = new BatteryDevice(kind, name, model, connected, percent, charge);
        }

        static bool Identify(int pid, out DeviceKind kind, out string model)
        {
            switch (pid)
            {
                case 0x0265: kind = DeviceKind.Trackpad; model = "Magic Trackpad 2"; return true;
                case 0x0269: kind = DeviceKind.Mouse; model = "Magic Mouse 2"; return true;
                case 0x0267: case 0x028A: case 0x028C:
                    kind = DeviceKind.Keyboard; model = "Magic Keyboard"; return true;
                case 0x026C: case 0x028B: case 0x028D:
                    kind = DeviceKind.Keyboard; model = "Magic Keyboard (Num Pad)"; return true;
                default: kind = DeviceKind.Keyboard; model = ""; return false;
            }
        }

        static bool TryGetBluetoothAddress(uint node, out ulong address)
        {
            var id = new StringBuilder(512);
            do
            {
                id.Clear();
                if (CM_Get_Device_ID(node, id, id.Capacity, 0) == 0)
                {
                    // A classic Bluetooth HID service can be a sibling of the remote device node.
                    Match match = BluetoothAddress.Match(id.ToString());
                    if (match.Success &&
                        ulong.TryParse(match.Groups[1].Value + match.Groups[2].Value,
                            NumberStyles.HexNumber, CultureInfo.InvariantCulture, out address))
                        return true;
                }
            } while (CM_Get_Parent(out node, node, 0) == 0);
            address = 0;
            return false;
        }

        static int? ReadBattery(string path, out ChargeState charge)
        {
            charge = ChargeState.Unknown;
            using (SafeFileHandle file = CreateFile(path, 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                IntPtr data;
                if (file.IsInvalid || !HidD_GetPreparsedData(file, out data)) return null;
                try
                {
                    var caps = new byte[64];
                    if (HidP_GetCaps(data, caps) != HidSuccess ||
                        BitConverter.ToUInt16(caps, 0) != 0x14 ||
                        BitConverter.ToUInt16(caps, 2) != 0xFF00) return null;
                    int length = BitConverter.ToUInt16(caps, 4);
                    if (length < 3) return null;

                    var report = new byte[length];
                    report[0] = BatteryReportId;
                    if (!HidD_GetInputReport(file, report, length) || report[0] != BatteryReportId) return null;

                    ushort buttonCount = BitConverter.ToUInt16(caps, 46);
                    charge = ReadChargeState(data, report, buttonCount);
                    int value;
                    if (HidP_GetUsageValue(0, BatterySystem, 0, 0x65, out value, data, report, length) == HidSuccess &&
                        value >= 0 && value <= 100)
                        return value;

                    return null;
                }
                finally { HidD_FreePreparsedData(data); }
            }
        }

        static ChargeState ReadChargeState(IntPtr data, byte[] report, ushort buttonCount)
        {
            if (buttonCount == 0) return ChargeState.Unknown;
            var buttonCaps = new ButtonCapability[buttonCount];
            bool canCharge = HasBatteryFlag(data, buttonCaps, ChargingUsage);
            bool canReportFull = HasBatteryFlag(data, buttonCaps, FullyChargedUsage);
            if (!canCharge && !canReportFull) return ChargeState.Unknown;

            uint length = HidP_MaxUsageListLength(0, BatterySystem, data);
            if (length == 0) return ChargeState.Unknown;
            var active = new ushort[length];
            if (HidP_GetUsages(0, BatterySystem, 0, active, ref length, data, report, report.Length) != HidSuccess)
                return ChargeState.Unknown;
            if (canCharge && Array.IndexOf(active, ChargingUsage, 0, (int)length) >= 0)
                return ChargeState.Charging;
            if (canReportFull && Array.IndexOf(active, FullyChargedUsage, 0, (int)length) >= 0)
                return ChargeState.Full;
            return canCharge ? ChargeState.NotCharging : ChargeState.Unknown;
        }

        static bool HasBatteryFlag(IntPtr data, ButtonCapability[] caps, ushort usage)
        {
            ushort count = (ushort)caps.Length;
            if (HidP_GetSpecificButtonCaps(0, BatterySystem, 0, usage, caps, ref count, data) != HidSuccess)
                return false;
            for (int i = 0; i < count; i++)
                if (caps[i].ReportId == BatteryReportId) return true;
            return false;
        }

        [StructLayout(LayoutKind.Explicit, Size = 72)]
        struct ButtonCapability { [FieldOffset(2)] public byte ReportId; }

        [StructLayout(LayoutKind.Sequential)]
        struct InterfaceData { public int Size; public Guid ClassGuid; public int Flags; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        struct DeviceData { public int Size; public Guid ClassGuid; public uint DevInst; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct BluetoothInfo
        {
            public int Size;
            public ulong Address;
            public uint DeviceClass;
            public int Connected, Remembered, Authenticated;
            // Two native SYSTEMTIME values, each 16 bytes.
            public uint Seen1, Seen2, Seen3, Seen4, Used1, Used2, Used3, Used4;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string Name;
        }

        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", SetLastError = true)]
        static extern IntPtr SetupDiGetClassDevs(ref Guid guid, IntPtr enumerator, IntPtr hwnd, int flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr dev, ref Guid guid, uint index, ref InterfaceData data);
        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", SetLastError = true)]
        static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref InterfaceData data, IntPtr detail, uint size, out uint required, IntPtr dev);
        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", SetLastError = true)]
        static extern bool SetupDiGetDeviceInterfaceDetailWithNode(IntPtr set, ref InterfaceData data, IntPtr detail, uint size, out uint required, ref DeviceData dev);
        [DllImport("setupapi.dll")]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_IDW", CharSet = CharSet.Unicode)]
        static extern uint CM_Get_Device_ID(uint node, StringBuilder buffer, int length, uint flags);
        [DllImport("cfgmgr32.dll")]
        static extern uint CM_Get_Parent(out uint parent, uint node, uint flags);
        [DllImport("bthprops.cpl")]
        static extern uint BluetoothGetDeviceInfo(IntPtr radio, ref BluetoothInfo info);

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)]
        static extern bool HidD_GetPreparsedData(SafeFileHandle file, out IntPtr data);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)]
        static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, [Out] byte[] caps);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)]
        static extern bool HidD_GetInputReport(SafeFileHandle file, [In, Out] byte[] report, int length);
        [DllImport("hid.dll")]
        static extern int HidP_GetUsageValue(int type, ushort page, ushort collection, ushort usage,
            out int value, IntPtr data, byte[] report, int length);
        [DllImport("hid.dll")]
        static extern int HidP_GetSpecificButtonCaps(int type, ushort page, ushort collection, ushort usage,
            [Out] ButtonCapability[] caps, ref ushort length, IntPtr data);
        [DllImport("hid.dll")]
        static extern uint HidP_MaxUsageListLength(int type, ushort page, IntPtr data);
        [DllImport("hid.dll")]
        static extern int HidP_GetUsages(int type, ushort page, ushort collection, [Out] ushort[] usages,
            ref uint length, IntPtr data, byte[] report, int reportLength);

        [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    }
}
