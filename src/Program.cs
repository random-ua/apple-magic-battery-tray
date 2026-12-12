using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AppleMagicBatteryTray
{
    static class Program
    {
        public const string DisplayName = "Apple Magic Battery Tray";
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
                    using (var app = new TrayApp(args.Contains("--show"), AppleBluetooth.Read, new TraySettings(Application.ExecutablePath)))
                        Application.Run(app);
                }
                finally { instance.ReleaseMutex(); }
            }
            return 0;
        }
    }

    sealed class TrayApp : ApplicationContext
    {
        const int OpenRefreshMs = 1000;
        const int ClosedRefreshMs = 5000;

        readonly BatteryPanel panel;
        readonly BatteryDropDown popup;
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 100 };
        readonly System.Windows.Forms.Timer deviceDebounce = new System.Windows.Forms.Timer { Interval = 180 };
        readonly DeviceChangeWindow deviceEvents = new DeviceChangeWindow();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Func<BatteryDevice[]> readBatteries;
        readonly TraySettings settings;
        readonly ToolStripMenuItem openMenu;
        readonly ToolStripMenuItem refreshMenu;
        readonly ToolStripMenuItem exitMenu;
        BatteryDevice[] devices = new BatteryDevice[0];
        Icon currentIcon;
        DateTime? lastUpdated;
        bool readFailed;
        bool? startupEnabled;
        bool reading;
        bool refreshQueued;
        bool exiting;
        bool showOnStart;

        public TrayApp(bool showOnStart, Func<BatteryDevice[]> readBatteries, TraySettings settings)
        {
            this.showOnStart = showOnStart;
            this.readBatteries = readBatteries;
            this.settings = settings;
            try { UiText.Language = settings.ReadLanguage(); }
            catch (Exception error)
            {
                Trace.TraceWarning(error.ToString());
                UiText.Language = AppLanguage.System;
            }
            panel = new BatteryPanel();
            popup = new BatteryDropDown(panel);
            popup.Opened += delegate { timer.Interval = OpenRefreshMs; };
            popup.Closed += delegate
            {
                timer.Interval = ClosedRefreshMs;
                if (panel.ShowingSettings) panel.ShowSettings(false);
            };
            openMenu = (ToolStripMenuItem)menu.Items.Add(UiText.Open, null, delegate { Open(); });
            refreshMenu = (ToolStripMenuItem)menu.Items.Add(UiText.Refresh, null, delegate { Refresh(true); });
            menu.Items.Add(new ToolStripSeparator());
            exitMenu = (ToolStripMenuItem)menu.Items.Add(UiText.Exit, null, delegate { ExitThread(); });
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                if (popup.ConsumeOutsideClickAt(Cursor.Position))
                {
                    if (popup.Visible) popup.Close();
                    return;
                }
                if (popup.Visible) popup.Close();
                else Open();
            };

            panel.RefreshRequested += delegate { Refresh(true); };
            panel.SettingsRequested += delegate { ToggleSettings(); };
            panel.LanguageChanged += ChangeLanguage;
            panel.StartupChanged += ChangeStartup;
            deviceEvents.DevicesChanged += delegate
            {
                deviceDebounce.Stop();
                deviceDebounce.Start();
            };
            deviceDebounce.Tick += delegate
            {
                deviceDebounce.Stop();
                Refresh(true);
            };

            Render();
            tray.Visible = true;
            timer.Tick += delegate
            {
                timer.Interval = popup.Visible ? OpenRefreshMs : ClosedRefreshMs;
                if (this.showOnStart)
                {
                    this.showOnStart = false;
                    Open();
                }
                else Refresh(false);
            };
            timer.Start();
        }

        void Open()
        {
            popup.OpenAt(Cursor.Position);
            Refresh(true);
        }

        void ToggleSettings()
        {
            if (!panel.ShowingSettings)
            {
                panel.ShowSettingsError("");
                try { startupEnabled = settings.ReadStartup(); }
                catch (Exception error)
                {
                    Trace.TraceWarning(error.ToString());
                    startupEnabled = null;
                    panel.ShowSettingsError(UiText.SettingsReadFailed);
                }
                panel.SetSettingsValues(UiText.Language, startupEnabled);
            }
            panel.ShowSettings(!panel.ShowingSettings);
            popup.FitContent();
        }

        void ChangeLanguage(AppLanguage language)
        {
            try
            {
                settings.SaveLanguage(language);
                UiText.Language = language;
                panel.Localize();
                panel.ShowSettingsError(startupEnabled.HasValue ? "" : UiText.SettingsReadFailed);
                openMenu.Text = UiText.Open;
                refreshMenu.Text = UiText.Refresh;
                exitMenu.Text = UiText.Exit;
                Render();
            }
            catch (Exception error)
            {
                Trace.TraceWarning(error.ToString());
                panel.SetSettingsValues(UiText.Language, startupEnabled);
                panel.ShowSettingsError(UiText.SettingsSaveFailed);
            }
        }

        void ChangeStartup(bool enabled)
        {
            try
            {
                settings.SaveStartup(enabled);
                startupEnabled = enabled;
                panel.ShowSettingsError("");
            }
            catch (Exception error)
            {
                Trace.TraceWarning(error.ToString());
                panel.SetSettingsValues(UiText.Language, startupEnabled);
                panel.ShowSettingsError(UiText.SettingsSaveFailed);
            }
        }

        async void Refresh(bool queueIfBusy)
        {
            if (exiting) return;
            if (reading)
            {
                refreshQueued |= queueIfBusy;
                return;
            }
            reading = true;
            try
            {
                BatteryDevice[] result = await Task.Run(readBatteries);
                if (!exiting) ApplyReadings(result, false);
            }
            catch (Exception error)
            {
                Trace.TraceWarning(error.ToString());
                if (!exiting) ApplyReadings(new BatteryDevice[0], true);
            }
            finally
            {
                reading = false;
                if (refreshQueued)
                {
                    refreshQueued = false;
                    Refresh(false);
                }
            }
        }

        void ApplyReadings(BatteryDevice[] readings, bool failed)
        {
            readFailed = failed;
            if (!failed) lastUpdated = DateTime.Now;
            if (SameReadings(devices, readings))
            {
                panel.SetTimestamp(Timestamp());
                return;
            }
            devices = readings;
            Render();
        }

        string Timestamp()
        {
            if (readFailed) return UiText.ReadFailed;
            return lastUpdated.HasValue ? UiText.Updated(lastUpdated.Value) : UiText.Checking;
        }

        static bool SameReadings(BatteryDevice[] left, BatteryDevice[] right)
        {
            if (left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
            {
                var a = left[i];
                var b = right[i];
                if (a.Kind != b.Kind || a.Name != b.Name || a.Model != b.Model ||
                    a.Connected != b.Connected || a.Percent != b.Percent || a.Charge != b.Charge)
                    return false;
            }
            return true;
        }

        void Render()
        {
            panel.SetReadings(devices, Timestamp());
            popup.FitContent();
            Icon replacement = TrayGlyph.Create(devices);
            tray.Icon = replacement;
            if (currentIcon != null) currentIcon.Dispose();
            currentIcon = replacement;

            string tooltip = Program.DisplayName;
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
                deviceDebounce.Stop();
                deviceEvents.Dispose();
                popup.Dispose();
                timer.Dispose();
                deviceDebounce.Dispose();
                tray.Visible = false;
                tray.Dispose();
                if (currentIcon != null) currentIcon.Dispose();
                menu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
