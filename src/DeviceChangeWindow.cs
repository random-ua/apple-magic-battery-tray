using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TrayBattery
{
    sealed class DeviceChangeWindow : NativeWindow, IDisposable
    {
        const int DeviceChange = 0x0219;
        const int InterfaceType = 5;
        const int Arrival = 0x8000;
        const int RemovalComplete = 0x8004;
        IntPtr registration;

        public event EventHandler DevicesChanged;

        public DeviceChangeWindow()
        {
            CreateHandle(new CreateParams { Caption = "TrayBattery device notifications" });
            var filter = new InterfaceFilter { Size = Marshal.SizeOf(typeof(InterfaceFilter)), Type = InterfaceType };
            HidD_GetHidGuid(out filter.ClassGuid);
            registration = RegisterDeviceNotification(Handle, ref filter, 0);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == DeviceChange && message.LParam != IntPtr.Zero)
            {
                int change = message.WParam.ToInt32();
                if ((change == Arrival || change == RemovalComplete) &&
                    Marshal.ReadInt32(message.LParam, 4) == InterfaceType)
                {
                    EventHandler handler = DevicesChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
            base.WndProc(ref message);
        }

        public void Dispose()
        {
            if (registration != IntPtr.Zero)
            {
                UnregisterDeviceNotification(registration);
                registration = IntPtr.Zero;
            }
            if (Handle != IntPtr.Zero) DestroyHandle();
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct InterfaceFilter
        {
            public int Size, Type, Reserved;
            public Guid ClassGuid;
            public char Name;
        }

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr RegisterDeviceNotification(IntPtr recipient, ref InterfaceFilter filter, int flags);
        [DllImport("user32.dll")] static extern bool UnregisterDeviceNotification(IntPtr handle);
    }
}
