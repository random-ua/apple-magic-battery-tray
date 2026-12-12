using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TrayBattery
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length == 2 && args[0] == "--diagnostics")
            {
                var lines = AppleBluetooth.Read().Select(d =>
                    String.Join("\t", d.Kind, d.Name, d.Model, d.Connected, d.Percent, d.Charge));
                File.WriteAllLines(args[1], lines, Encoding.UTF8);
                return 0;
            }

            if (args.Length == 2 && args[0] == "--capture")
            {
                var panel = new BatteryPanel();
                using (var popup = new BatteryDropDown(panel))
                {
                    panel.SetReadings(BatteryDevice.Demo(), UiText.Updated(new DateTime(2000, 1, 1, 14, 36, 0)));
                    popup.Opacity = 0;
                    popup.OpenAt(Screen.PrimaryScreen.WorkingArea.Location);
                    panel.Update();
                    using (var bitmap = new Bitmap(popup.Width, popup.Height))
                    {
                        popup.DrawToBitmap(bitmap, popup.ClientRectangle);
                        bitmap.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                return 0;
            }

            bool acquired;
            using (var instance = new Mutex(true, @"Local\TrayBattery-02F537E1", out acquired))
            {
                if (!acquired) return 0;
                try
                {
                    using (var app = new TrayApp(args.Contains("--show")))
                        Application.Run(app);
                }
                finally { instance.ReleaseMutex(); }
            }
            return 0;
        }
    }

    sealed class TrayApp : ApplicationContext
    {
        const int AutoRefreshMs = 30000;

        readonly BatteryPanel panel = new BatteryPanel();
        readonly BatteryDropDown popup;
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 100 };
        readonly NotifyIcon tray = new NotifyIcon();
        BatteryDevice[] devices = new BatteryDevice[0];
        Icon currentIcon;
        bool reading;
        bool exiting;
        bool showOnStart;

        public TrayApp(bool showOnStart)
        {
            this.showOnStart = showOnStart;
            popup = new BatteryDropDown(panel);
            menu.Items.Add(UiText.Open, null, delegate { Open(); });
            menu.Items.Add(UiText.Refresh, null, delegate { Refresh(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(UiText.Exit, null, delegate { ExitThread(); });
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                if (popup.Visible) popup.Close();
                else Open();
            };

            panel.RefreshRequested += delegate { Refresh(); };

            Render(UiText.Checking);
            tray.Visible = true;
            timer.Tick += delegate
            {
                timer.Interval = AutoRefreshMs;
                if (this.showOnStart)
                {
                    this.showOnStart = false;
                    Open();
                }
                else Refresh();
            };
            timer.Start();
        }

        void Open()
        {
            popup.OpenAt(Cursor.Position);
            Refresh();
        }

        async void Refresh()
        {
            if (reading || exiting) return;
            reading = true;
            try
            {
                BatteryDevice[] result = await Task.Run(() => AppleBluetooth.Read());
                if (exiting) return;
                devices = result;
                Render(UiText.Updated(DateTime.Now));
            }
            catch (Exception error)
            {
                Trace.TraceWarning(error.ToString());
                if (!exiting)
                {
                    devices = new BatteryDevice[0];
                    Render(UiText.ReadFailed);
                }
            }
            finally { reading = false; }
        }

        void Render(string timestamp)
        {
            panel.SetReadings(devices, timestamp);
            popup.FitContent();
            Icon replacement = TrayGlyph.Create(devices);
            tray.Icon = replacement;
            if (currentIcon != null) currentIcon.Dispose();
            currentIcon = replacement;

            string tooltip = "TrayBattery";
            foreach (var device in devices.Where(d => d.Connected))
            {
                string item = String.Format(" · {0}: {1}", device.Name,
                    device.Percent.HasValue ? device.Percent + "%" : "—");
                if (device.Charge == ChargeState.Charging) item += " ⚡";
                if (tooltip.Length + item.Length <= 63) tooltip += item;
            }
            tray.Text = tooltip;
        }

        protected override void ExitThreadCore()
        {
            exiting = true;
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                exiting = true;
                timer.Stop();
                timer.Dispose();
                tray.Visible = false;
                tray.Dispose();
                if (currentIcon != null) currentIcon.Dispose();
                menu.Dispose();
                popup.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
