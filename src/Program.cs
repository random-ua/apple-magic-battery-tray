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
                using (var panel = new BatteryPanel())
                {
                    panel.SetReadings(BatteryDevice.Demo(), "Обновлено в 14:36");
                    panel.Opacity = 0;
                    panel.Show();
                    panel.Update();
                    using (var bitmap = new Bitmap(panel.Width, panel.Height))
                    {
                        panel.DrawToBitmap(bitmap, panel.ClientRectangle);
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
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 100 };
        readonly NotifyIcon tray = new NotifyIcon();
        BatteryDevice[] devices = BatteryDevice.IncludeMissing(new BatteryDevice[0]);
        Icon currentIcon;
        bool reading;
        bool exiting;
        bool showOnStart;

        public TrayApp(bool showOnStart)
        {
            this.showOnStart = showOnStart;
            menu.Items.Add("Открыть", null, delegate { Open(); });
            menu.Items.Add("Обновить", null, delegate { Refresh(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Выйти", null, delegate { ExitThread(); });
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                if (panel.Visible) panel.Hide();
                else Open();
            };

            panel.FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (!exiting && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    panel.Hide();
                }
            };
            panel.RefreshRequested += delegate { Refresh(); };

            Render("Ожидание проверки…");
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
            panel.Open(Cursor.Position);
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
                Render("Обновлено в " + DateTime.Now.ToString("HH:mm"));
            }
            catch (Exception error)
            {
                Trace.TraceWarning(error.ToString());
                if (!exiting)
                {
                    devices = BatteryDevice.IncludeMissing(new BatteryDevice[0]);
                    Render("Не удалось проверить Bluetooth");
                }
            }
            finally { reading = false; }
        }

        void Render(string timestamp)
        {
            panel.SetReadings(devices, timestamp);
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
                panel.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
