using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TrayBattery
{
    static class Palette
    {
        public static readonly Color Background = Color.FromArgb(25, 29, 38);
        public static readonly Color Card = Color.FromArgb(35, 41, 53);
        public static readonly Color Edge = Color.FromArgb(56, 64, 82);
        public static readonly Color Text = Color.FromArgb(245, 247, 252);
        public static readonly Color Secondary = Color.FromArgb(162, 174, 197);
        public static readonly Color Muted = Color.FromArgb(136, 147, 169);

        public static Color Level(int? level)
        {
            if (!level.HasValue) return Muted;
            if (level <= 20) return Color.FromArgb(255, 115, 124);
            if (level <= 40) return Color.FromArgb(246, 193, 92);
            return Color.FromArgb(101, 220, 171);
        }

        public static void RoundFill(Graphics g, RectangleF rect, float radius, Color color)
        {
            float diameter = Math.Min(2 * radius, Math.Min(rect.Width, rect.Height));
            if (diameter <= 0) return;
            var corner = new RectangleF(rect.Location, new SizeF(diameter, diameter));
            using (var path = new GraphicsPath())
            using (var brush = new SolidBrush(color))
            {
                path.AddArc(corner, 180, 90);
                corner.X = rect.Right - diameter;
                path.AddArc(corner, 270, 90);
                corner.Y = rect.Bottom - diameter;
                path.AddArc(corner, 0, 90);
                corner.X = rect.Left;
                path.AddArc(corner, 90, 90);
                path.CloseFigure();
                g.FillPath(brush, path);
            }
        }
    }

    sealed class BatteryPanel : Form
    {
        const int PanelWidth = 374, RowHeight = 78, MaxVisibleRows = 5;
        const int HeaderHeight = 83, FooterHeight = 50;
        readonly FlowLayoutPanel rows;
        readonly Label subtitle;
        readonly Label updated;
        readonly Button refresh;
        readonly float scale;
        readonly Font supportingFont;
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
            BackColor = Palette.Background;
            ForeColor = Palette.Text;
            KeyPreview = true;
            supportingFont = new Font("Segoe UI", 9, GraphicsUnit.Point);
            ClientSize = new Size(Px(PanelWidth), Px(HeaderHeight + 3 * RowHeight + FooterHeight));

            var title = new Label
            {
                Text = "Заряд устройств", AutoSize = true,
                Font = new Font("Segoe UI Semibold", 16, GraphicsUnit.Point),
                Location = new Point(Px(19), Px(13))
            };
            subtitle = new Label { AutoSize = true, Location = new Point(Px(22), Px(49)), ForeColor = Palette.Secondary, Font = supportingFont };
            rows = new FlowLayoutPanel
            {
                Location = new Point(Px(18), Px(HeaderHeight)),
                Width = Px(PanelWidth - 32), FlowDirection = FlowDirection.TopDown,
                AutoScroll = true, WrapContents = false
            };
            updated = new Label { Font = supportingFont, ForeColor = Palette.Secondary, AutoSize = false };
            refresh = new Button
            {
                Text = "Обновить", Font = supportingFont, FlatStyle = FlatStyle.Flat,
                BackColor = Palette.Card, Size = new Size(Px(89), Px(28)), Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };
            refresh.FlatAppearance.BorderColor = Palette.Edge;
            refresh.Click += delegate { if (RefreshRequested != null) RefreshRequested(this, EventArgs.Empty); };

            Controls.AddRange(new Control[] { title, subtitle, rows, updated, refresh });
            Disposed += delegate { title.Font.Dispose(); supportingFont.Dispose(); };
            Deactivate += delegate { Hide(); };
        }

        int Px(int value) { return (int)Math.Round(value * scale); }

        public void SetReadings(BatteryDevice[] devices, string timestamp)
        {
            rows.SuspendLayout();
            try
            {
                while (rows.Controls.Count > 0) rows.Controls[0].Dispose();
                Width = Px(PanelWidth);
                int rowArea = Math.Min(devices.Length, MaxVisibleRows) * (Px(70) + Px(8));
                int cardWidth = PanelWidth - (devices.Length > MaxVisibleRows ? 58 : 36);
                foreach (BatteryDevice device in devices)
                {
                    var row = new DeviceRow(device, scale, cardWidth);
                    row.Margin = new Padding(0, 0, 0, Px(8));
                    rows.Controls.Add(row);
                }
                rows.AutoScroll = devices.Length > MaxVisibleRows;
                rows.Height = rowArea;
                ClientSize = new Size(Px(PanelWidth), Px(HeaderHeight) + rowArea + Px(FooterHeight));
                updated.SetBounds(Px(22), Height - Px(36), Px(217), Px(23));
                refresh.Location = new Point(Width - Px(108), Height - Px(39));
                int count = devices.Count(d => d.Connected);
                subtitle.Text = count == 0 ? "Bluetooth · Нет подключений" : "Bluetooth · Подключено: " + count;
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
            using (var pen = new Pen(Palette.Edge))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        sealed class DeviceRow : Control
        {
            readonly BatteryDevice device;
            readonly float scale;
            readonly Font nameFont = new Font("Segoe UI Semibold", 14, GraphicsUnit.Pixel);
            readonly Font statusFont = new Font("Segoe UI", 11.5f, GraphicsUnit.Pixel);
            readonly Font percentFont = new Font("Segoe UI Semibold", 20, GraphicsUnit.Pixel);
            readonly int width;

            public DeviceRow(BatteryDevice device, float scale, int width)
            {
                this.device = device;
                this.scale = scale;
                this.width = width;
                Size = new Size((int)Math.Round(width * scale), (int)Math.Round(70 * scale));
                BackColor = Palette.Background;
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
                var accent = Palette.Level(device.Percent);
                Palette.RoundFill(g, new RectangleF(0, 0, width, 70), 10, Palette.Card);
                Palette.RoundFill(g, new RectangleF(12, 13, 35, 35), 8, Palette.Background);
                DrawDevice(g, device.Kind, device.Connected ? Palette.Text : Palette.Muted);
                string details = device.Status;
                if (!String.IsNullOrEmpty(device.Model) && device.Name != device.Model)
                    details = device.Model + "  ·  " + details;

                using (var primary = new SolidBrush(device.Connected ? Palette.Text : Palette.Muted))
                using (var supporting = new SolidBrush(device.Connected ? Palette.Secondary : Palette.Muted))
                using (var level = new SolidBrush(accent))
                using (var left = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                using (var right = new StringFormat { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap })
                {
                    g.DrawString(device.Name, nameFont, primary, new RectangleF(58, 9, width - 135, 20), left);
                    g.DrawString(details, statusFont, supporting, new RectangleF(58, 29, width - 118, 20), left);
                    g.DrawString(device.Percent.HasValue ? device.Percent + "%" : "—", percentFont, level,
                        new RectangleF(width - 75, 10, 62, 29), right);
                }
                float barWidth = width - 72;
                Palette.RoundFill(g, new RectangleF(58, 53, barWidth, 5), 2.5f, Palette.Edge);
                if (device.Percent > 0)
                    Palette.RoundFill(g, new RectangleF(58, 53, barWidth * device.Percent.Value / 100f, 5), 2.5f, accent);
            }

            static void DrawDevice(Graphics g, DeviceKind kind, Color color)
            {
                using (var pen = new Pen(color, 1.35f))
                {
                    if (kind == DeviceKind.Keyboard)
                    {
                        g.DrawRectangle(pen, 19, 24, 21, 12);
                        for (int x = 22; x <= 36; x += 4) g.DrawLine(pen, x, 28, x + 1, 28);
                        g.DrawLine(pen, 25, 32, 34, 32);
                    }
                    else if (kind == DeviceKind.Trackpad)
                    {
                        g.DrawRectangle(pen, 19, 22, 21, 16);
                        g.DrawLine(pen, 22, 34, 37, 34);
                    }
                    else
                    {
                        g.DrawEllipse(pen, 23, 20, 13, 20);
                        g.DrawLine(pen, 29.5f, 21, 29.5f, 27);
                        g.DrawLine(pen, 24, 28, 35, 28);
                    }
                }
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
            int? keyboard = Minimum(devices.Where(d => d.Kind == DeviceKind.Keyboard).ToArray());
            int? pointer = Minimum(devices.Where(d => d.Kind != DeviceKind.Keyboard).ToArray());
            using (var bitmap = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Palette.RoundFill(g, new RectangleF(0, 6, 32, 20), 7, Palette.Background);
                    using (var outline = new Pen(Palette.Muted, 1.5f))
                    {
                        g.DrawEllipse(outline, 4, 11, 10, 10);
                        g.DrawEllipse(outline, 18, 11, 10, 10);
                    }
                    Dot(g, keyboard, 4);
                    Dot(g, pointer, 18);
                }

                IntPtr native = bitmap.GetHicon();
                try { using (Icon borrowed = Icon.FromHandle(native)) return (Icon)borrowed.Clone(); }
                finally { DestroyIcon(native); }
            }
        }

        static void Dot(Graphics g, int? level, int x)
        {
            using (var brush = new SolidBrush(Palette.Level(level)))
                g.FillEllipse(brush, x, 11, 10, 10);
        }

        static int? Minimum(BatteryDevice[] devices)
        {
            return devices.Where(d => d.Connected).Select(d => d.Percent).Min();
        }

        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    }
}
