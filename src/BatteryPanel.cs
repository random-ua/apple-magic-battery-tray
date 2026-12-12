using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TrayBattery
{
    sealed class BatteryDropDown : ToolStripDropDown
    {
        const int CloseOnOutsideClick = 0x8001; // WM_APP + 1
        readonly BatteryPanel panel;
        readonly ToolStripControlHost host;
        readonly MouseHook mouseHook;
        Point anchor;
        Point outsideClick;
        int outsideClickTick;
        bool outsideClickPending;
        IntPtr hookHandle;

        public BatteryDropDown(BatteryPanel panel)
        {
            this.panel = panel;
            mouseHook = OnGlobalMouse;
            AccessibleName = "TrayBattery";
            AutoClose = true;
            Padding = new Padding(1);
            Renderer = new ToolStripSystemRenderer();
            host = new ToolStripControlHost(panel) { AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty };
            Items.Add(host);
        }

        public void FitContent()
        {
            host.Size = panel.Size;
            PerformLayout();
            if (Visible) Location = PlaceAtAnchor();
        }

        public void OpenAt(Point point)
        {
            anchor = point;
            FitContent();
            Show(PlaceAtAnchor());
            SetForegroundWindow(Handle);
        }

        protected override void OnOpened(EventArgs e)
        {
            base.OnOpened(e);
            // A shell click can leave the tray menu outside normal WinForms activation tracking.
            if (hookHandle == IntPtr.Zero)
                hookHandle = SetWindowsHookEx(14, mouseHook, GetModuleHandle(null), 0); // WH_MOUSE_LL
        }

        protected override void OnClosed(ToolStripDropDownClosedEventArgs e)
        {
            StopTrackingMouse();
            base.OnClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) StopTrackingMouse();
            base.Dispose(disposing);
        }

        void StopTrackingMouse()
        {
            if (hookHandle == IntPtr.Zero) return;
            UnhookWindowsHookEx(hookHandle);
            hookHandle = IntPtr.Zero;
        }

        IntPtr OnGlobalMouse(int code, IntPtr message, IntPtr data)
        {
            int kind = message.ToInt32();
            if (code == 0 && (kind == 0x201 || kind == 0x204 || kind == 0x207 || kind == 0x20B))
            {
                var point = new Point(Marshal.ReadInt32(data), Marshal.ReadInt32(data, 4));
                if (Visible && !Bounds.Contains(point) && IsHandleCreated)
                {
                    outsideClick = point;
                    outsideClickTick = Environment.TickCount;
                    outsideClickPending = true;
                    PostMessage(Handle, CloseOnOutsideClick, IntPtr.Zero, IntPtr.Zero);
                }
            }
            return CallNextHookEx(IntPtr.Zero, code, message, data);
        }

        public bool ConsumeOutsideClickAt(Point point)
        {
            bool sameClick = outsideClickPending && unchecked((uint)(Environment.TickCount - outsideClickTick)) < 500 &&
                Math.Abs(point.X - outsideClick.X) <= 6 && Math.Abs(point.Y - outsideClick.Y) <= 6;
            outsideClickPending = false;
            return sameClick;
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == CloseOnOutsideClick)
            {
                if (Visible) Close(ToolStripDropDownCloseReason.AppClicked);
                return;
            }
            base.WndProc(ref message);
        }

        delegate IntPtr MouseHook(int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int id, MouseHook handler, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr handle);
        [DllImport("user32.dll")]
        static extern IntPtr CallNextHookEx(IntPtr handle, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

        Point PlaceAtAnchor()
        {
            Rectangle area = Screen.FromPoint(anchor).WorkingArea;
            int left = anchor.X - Width + 12;
            int top = anchor.Y - Height - 2;
            if (anchor.Y >= area.Bottom) top = area.Bottom - Height - 2;
            if (anchor.Y < area.Top) top = area.Top + 2;
            else if (top < area.Top) top = anchor.Y + 2;
            if (anchor.X < area.Left || anchor.X >= area.Right)
            {
                left = anchor.X < area.Left ? area.Left + 2 : area.Right - Width - 2;
                top = anchor.Y - 14;
            }
            return new Point(
                Math.Max(area.Left, Math.Min(left, area.Right - Width)),
                Math.Max(area.Top, Math.Min(top, area.Bottom - Height)));
        }
    }

    sealed class BatteryPanel : UserControl
    {
        const int PanelWidth = 347, TopPadding = 5, RowHeight = 54, FooterHeight = 44, MaxVisibleRows = 5;
        readonly FlowLayoutPanel rows;
        readonly Label empty;
        readonly Label updated;
        readonly Button refresh;
        readonly float scale;
        readonly Font supportingFont = new Font("Segoe UI", 9, GraphicsUnit.Point);

        public event EventHandler RefreshRequested;

        public BatteryPanel()
        {
            using (Graphics graphics = CreateGraphics()) scale = graphics.DpiX / 96f;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = SystemColors.Window;
            ForeColor = SystemColors.WindowText;

            rows = new FlowLayoutPanel
            {
                Location = new Point(Px(14), Px(TopPadding)),
                Width = Px(PanelWidth - 28), FlowDirection = FlowDirection.TopDown,
                WrapContents = false
            };
            empty = new Label
            {
                Text = UiText.NoDevices,
                ForeColor = SystemColors.GrayText, Font = supportingFont, AutoSize = true,
                Location = new Point(Px(14), Px(TopPadding + 16))
            };
            updated = new Label { Font = supportingFont, ForeColor = SystemColors.GrayText, TextAlign = ContentAlignment.MiddleLeft };
            refresh = new Button
            {
                Text = UiText.Refresh, Font = supportingFont, FlatStyle = FlatStyle.System,
                Size = new Size(Px(84), Px(26))
            };
            refresh.Click += delegate { if (RefreshRequested != null) RefreshRequested(this, EventArgs.Empty); };

            Controls.AddRange(new Control[] { rows, empty, updated, refresh });
            Disposed += delegate { supportingFont.Dispose(); };
        }

        int Px(int value) { return (int)Math.Round(value * scale); }

        public void SetTimestamp(string timestamp)
        {
            if (updated.Text != timestamp) updated.Text = timestamp;
        }

        public void SetReadings(BatteryDevice[] devices, string timestamp)
        {
            BatteryDevice[] connected = devices.Where(device => device.Connected).ToArray();
            bool hasRows = connected.Length > 0;
            bool scroll = connected.Length > MaxVisibleRows;
            int rowArea = Math.Max(1, Math.Min(connected.Length, MaxVisibleRows)) * Px(RowHeight);

            rows.SuspendLayout();
            try
            {
                while (rows.Controls.Count > 0) rows.Controls[0].Dispose();
                rows.AutoScroll = scroll;
                rows.Height = rowArea;
                int rowWidth = rows.ClientSize.Width - (scroll ? SystemInformation.VerticalScrollBarWidth : 0);
                foreach (BatteryDevice device in connected)
                {
                    var row = new DeviceRow(device, scale, rowWidth, Px(RowHeight));
                    row.Margin = Padding.Empty;
                    rows.Controls.Add(row);
                }
                rows.Visible = hasRows;
                empty.Visible = !hasRows;
                ClientSize = new Size(Px(PanelWidth), Px(TopPadding) + rowArea + Px(FooterHeight));
                updated.SetBounds(Px(14), Height - Px(35), Px(194), Px(26));
                refresh.Location = new Point(Width - Px(98), Height - Px(35));
                SetTimestamp(timestamp);
                Invalidate();
            }
            finally { rows.ResumeLayout(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!rows.Visible)
                using (var separator = new Pen(SystemColors.ControlLight))
                    e.Graphics.DrawLine(separator, Px(14), Height - Px(FooterHeight), Width - Px(14), Height - Px(FooterHeight));
        }

        sealed class DeviceRow : Control
        {
            readonly BatteryDevice device;
            readonly float scale;
            readonly Font nameFont = new Font("Segoe UI Semibold", 14, GraphicsUnit.Pixel);
            readonly Font statusFont = new Font("Segoe UI", 12, GraphicsUnit.Pixel);
            readonly Font percentFont = new Font("Segoe UI Semibold", 16, GraphicsUnit.Pixel);

            public DeviceRow(BatteryDevice device, float scale, int width, int height)
            {
                this.device = device;
                this.scale = scale;
                Size = new Size(width, height);
                BackColor = SystemColors.Window;
                AccessibleRole = AccessibleRole.StaticText;
                AccessibleName = device.Name +
                    (device.Charge == ChargeState.NotCharging ? "" : ", " + device.Status) +
                    (device.Percent.HasValue ? ", " + device.Percent + "%" : "");
                DoubleBuffered = true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.ScaleTransform(scale, scale);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                float width = Width / scale;
                float bottom = (Height - 1) / scale;
                using (var separator = new Pen(SystemColors.ControlLight))
                    g.DrawLine(separator, 0, bottom, width, bottom);

                using (var pen = new Pen(SystemColors.WindowText, 1.35f))
                {
                    pen.LineJoin = LineJoin.Round;
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    DrawDevice(g, pen, device.Kind);
                    if (device.Charge == ChargeState.Charging) DrawCable(g, pen, device.Kind);
                }

                string model = device.Name != device.Model ? device.Model : "";
                string status = device.Charge == ChargeState.NotCharging || device.Charge == ChargeState.Charging
                    ? "" : device.Status;
                string details = model.Length == 0 ? status : status.Length == 0 ? model : model + " · " + status;
                string charging = device.Charge == ChargeState.Charging ? " · " + UiText.Charging : "";
                float textWidth = width - 120;
                float chargingWidth = charging.Length == 0 ? 0 : g.MeasureString(charging, statusFont).Width;
                float nameWidth = textWidth - chargingWidth;
                float nameY = details.Length == 0 ? 18 : 9;
                Color levelColor = BatteryColor.ForLevel(device.Percent, false);

                using (var primary = new SolidBrush(SystemColors.WindowText))
                using (var supporting = new SolidBrush(SystemColors.GrayText))
                using (var level = new SolidBrush(levelColor))
                using (var left = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                using (var right = new StringFormat { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap })
                {
                    g.DrawString(device.Name, nameFont, primary, new RectangleF(61, nameY, nameWidth, 20), left);
                    if (charging.Length != 0)
                        g.DrawString(charging, statusFont, supporting,
                            61 + Math.Min(nameWidth, g.MeasureString(device.Name, nameFont).Width), nameY + 2);
                    g.DrawString(details, statusFont, supporting, new RectangleF(61, 28, textWidth, 18), left);
                    g.DrawString(device.Percent.HasValue ? device.Percent + "%" : "—", percentFont, level,
                        new RectangleF(width - 53, 9, 52, 22), right);
                }

                if (device.Percent.HasValue)
                {
                    float start = width - 42, end = width - 3;
                    using (var track = new Pen(SystemColors.ControlLight, 2))
                    using (var fill = new Pen(levelColor, 2))
                    {
                        g.DrawLine(track, start, 36, end, 36);
                        if (device.Percent > 0) g.DrawLine(fill, start, 36, start + (end - start) * device.Percent.Value / 100f, 36);
                    }
                }
            }

            static void DrawDevice(Graphics g, Pen pen, DeviceKind kind)
            {
                switch (kind)
                {
                    case DeviceKind.Keyboard:
                        g.DrawRectangle(pen, 2, 19, 28, 15);
                        for (int x = 6; x <= 25; x += 4) g.DrawLine(pen, x, 24, x + 1, 24);
                        g.DrawLine(pen, 10, 29, 22, 29);
                        break;
                    case DeviceKind.Trackpad:
                        g.DrawRectangle(pen, 4, 17, 24, 19);
                        g.DrawLine(pen, 7, 31, 25, 31);
                        break;
                    case DeviceKind.Mouse:
                        g.DrawEllipse(pen, 8, 15, 16, 23);
                        g.DrawLine(pen, 16, 16, 16, 23);
                        g.DrawLine(pen, 10, 24, 22, 24);
                        break;
                }
            }

            static void DrawCable(Graphics g, Pen pen, DeviceKind kind)
            {
                int edge = kind == DeviceKind.Keyboard ? 30 : kind == DeviceKind.Trackpad ? 28 : 24;
                g.DrawBezier(pen, edge, 27, 37, 27, 34, 34, 42, 34);
                g.DrawRectangle(pen, 42, 31, 7, 6);
                g.DrawRectangle(pen, 49, 32, 4, 4);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    nameFont.Dispose();
                    statusFont.Dispose();
                    percentFont.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }

    static class BatteryColor
    {
        public static Color ForLevel(int? level, bool tray)
        {
            if (!tray && SystemInformation.HighContrast) return SystemColors.WindowText;
            if (!level.HasValue) return tray ? Color.FromArgb(168, 168, 168) : SystemColors.GrayText;
            if (level <= 20) return tray ? Color.FromArgb(227, 82, 78) : Color.FromArgb(177, 39, 41);
            if (level <= 40) return tray ? Color.FromArgb(226, 169, 60) : Color.FromArgb(145, 91, 0);
            return tray ? Color.FromArgb(62, 174, 114) : Color.FromArgb(22, 113, 66);
        }
    }

    static class TrayGlyph
    {
        public static Icon Create(BatteryDevice[] devices)
        {
            var connected = devices.Where(device => device.Connected).ToArray();
            using (var bitmap = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    if (connected.Length == 0) Dot(g, null, 10);
                    else
                    {
                        DrawGroup(g, connected.Where(d => d.Kind == DeviceKind.Keyboard).ToArray(), 4);
                        DrawGroup(g, connected.Where(d => d.Kind != DeviceKind.Keyboard).ToArray(), 17);
                    }
                }

                IntPtr native = bitmap.GetHicon();
                try { using (Icon borrowed = Icon.FromHandle(native)) return (Icon)borrowed.Clone(); }
                finally { DestroyIcon(native); }
            }
        }

        static void DrawGroup(Graphics g, BatteryDevice[] devices, int x)
        {
            if (devices.Length != 0) Dot(g, devices.Select(d => d.Percent).Min(), x);
        }

        static void Dot(Graphics g, int? level, int x)
        {
            using (var brush = new SolidBrush(BatteryColor.ForLevel(level, true)))
            using (var outline = new Pen(Color.FromArgb(62, 62, 62), 1.5f))
            {
                g.FillEllipse(brush, x, 10, 11, 11);
                g.DrawEllipse(outline, x, 10, 11, 11);
            }
        }

        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    }
}
