using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TrayBattery
{
    sealed class BatteryPanel : Form
    {
        const int PanelWidth = 318, HeaderHeight = 41, RowHeight = 54, FooterHeight = 44, MaxVisibleRows = 5;
        readonly FlowLayoutPanel rows;
        readonly Label empty;
        readonly Label updated;
        readonly Button refresh;
        readonly float scale;
        readonly Font titleFont = new Font("Segoe UI Semibold", 11, GraphicsUnit.Point);
        readonly Font supportingFont = new Font("Segoe UI", 9, GraphicsUnit.Point);
        Rectangle workArea;
        Point anchor;

        public event EventHandler RefreshRequested;

        public BatteryPanel()
        {
            Text = "TrayBattery";
            using (Graphics graphics = CreateGraphics()) scale = graphics.DpiX / 96f;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = SystemColors.Window;
            ForeColor = SystemColors.WindowText;
            KeyPreview = true;

            var title = new Label
            {
                Text = "Заряд устройств", AutoSize = true, Font = titleFont,
                Location = new Point(Px(13), Px(11))
            };
            rows = new FlowLayoutPanel
            {
                Location = new Point(Px(14), Px(HeaderHeight)),
                Width = Px(PanelWidth - 28), FlowDirection = FlowDirection.TopDown,
                WrapContents = false
            };
            empty = new Label
            {
                Text = "Нет подключённых устройств",
                ForeColor = SystemColors.GrayText, Font = supportingFont, AutoSize = true,
                Location = new Point(Px(14), Px(HeaderHeight + 16))
            };
            updated = new Label { Font = supportingFont, ForeColor = SystemColors.GrayText, TextAlign = ContentAlignment.MiddleLeft };
            refresh = new Button
            {
                Text = "Обновить", Font = supportingFont, FlatStyle = FlatStyle.System,
                Size = new Size(Px(84), Px(26))
            };
            refresh.Click += delegate { if (RefreshRequested != null) RefreshRequested(this, EventArgs.Empty); };

            Controls.AddRange(new Control[] { title, rows, empty, updated, refresh });
            Disposed += delegate { titleFont.Dispose(); supportingFont.Dispose(); };
            Deactivate += delegate { Hide(); };
        }

        int Px(int value) { return (int)Math.Round(value * scale); }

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
                ClientSize = new Size(Px(PanelWidth), Px(HeaderHeight) + rowArea + Px(FooterHeight));
                updated.SetBounds(Px(14), Height - Px(35), Px(194), Px(26));
                refresh.Location = new Point(Width - Px(98), Height - Px(35));
                updated.Text = timestamp;
                if (Visible) PositionAtAnchor();
                Invalidate();
            }
            finally { rows.ResumeLayout(); }
        }

        public void Open(Point position)
        {
            anchor = position;
            workArea = Screen.FromPoint(position).WorkingArea;
            PositionAtAnchor();
            Show();
            Activate();
        }

        void PositionAtAnchor()
        {
            Rectangle area = workArea;
            int gap = Px(9);
            int x = anchor.X - Width + Px(35);
            int y = anchor.Y - Height - gap;
            if (anchor.Y < area.Top || y < area.Top) y = Math.Max(area.Top + gap, anchor.Y + gap);
            x = Math.Max(area.Left + gap, Math.Min(x, area.Right - Width - gap));
            y = Math.Max(area.Top + gap, Math.Min(y, area.Bottom - Height - gap));
            Location = new Point(x, y);
        }

        protected override bool ProcessCmdKey(ref Message message, Keys key)
        {
            if (key == Keys.Escape)
            {
                Hide();
                return true;
            }
            return base.ProcessCmdKey(ref message, key);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var border = new Pen(SystemColors.ControlDark))
                e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            using (var separator = new Pen(SystemColors.ControlLight))
                e.Graphics.DrawLine(separator, Px(14), Px(HeaderHeight) - 1, Width - Px(14), Px(HeaderHeight) - 1);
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
                AccessibleName = device.Name + ", " + device.Status +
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

                string details = device.Status;
                if (!String.IsNullOrEmpty(device.Model) && device.Name != device.Model)
                    details += " · " + device.Model;

                using (var primary = new SolidBrush(SystemColors.WindowText))
                using (var supporting = new SolidBrush(SystemColors.GrayText))
                using (var left = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                using (var right = new StringFormat { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap })
                {
                    g.DrawString(device.Name, nameFont, primary, new RectangleF(61, 9, width - 120, 20), left);
                    g.DrawString(details, statusFont, supporting, new RectangleF(61, 28, width - 120, 18), left);
                    g.DrawString(device.Percent.HasValue ? device.Percent + "%" : "—", percentFont, primary,
                        new RectangleF(width - 53, 9, 52, 22), right);
                }

                if (device.Percent.HasValue)
                {
                    float start = width - 42, end = width - 3;
                    using (var track = new Pen(SystemColors.ControlLight, 2))
                    using (var fill = new Pen(SystemColors.ControlDarkDark, 2))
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
            Color color = !level.HasValue ? Color.FromArgb(168, 168, 168)
                : level <= 20 ? Color.FromArgb(227, 82, 78)
                : level <= 40 ? Color.FromArgb(226, 169, 60)
                : Color.FromArgb(62, 174, 114);
            using (var brush = new SolidBrush(color))
            using (var outline = new Pen(Color.FromArgb(62, 62, 62), 1.5f))
            {
                g.FillEllipse(brush, x, 10, 11, 11);
                g.DrawEllipse(outline, x, 10, 11, 11);
            }
        }

        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    }
}
