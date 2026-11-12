// Custom painted controls for a clean Windows 11 style console.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;

namespace PrinterMonitor
{
    internal static class UiTheme
    {
        public static readonly Color Background = Color.FromArgb(243, 245, 249);
        public static readonly Color Card = Color.White;
        public static readonly Color CardSelected = Color.FromArgb(238, 246, 255);
        public static readonly Color CardHover = Color.FromArgb(249, 250, 251);
        public static readonly Color Border = Color.FromArgb(226, 232, 240);
        public static readonly Color Text = Color.FromArgb(31, 41, 55);
        public static readonly Color TextSecondary = Color.FromArgb(107, 114, 128);
        public static readonly Color TextFaint = Color.FromArgb(148, 163, 184);
        public static readonly Color Accent = Color.FromArgb(37, 99, 235);
        public static readonly Color AccentLight = Color.FromArgb(219, 234, 254);
        public static readonly Color Green = Color.FromArgb(16, 185, 129);
        public static readonly Color GreenDark = Color.FromArgb(5, 150, 105);
        public static readonly Color Amber = Color.FromArgb(245, 158, 11);
        public static readonly Color AmberDark = Color.FromArgb(180, 83, 9);
        public static readonly Color Red = Color.FromArgb(239, 68, 68);
        public static readonly Color RedDark = Color.FromArgb(185, 28, 28);
        public static readonly Color Grey = Color.FromArgb(148, 163, 184);
        public static readonly Color GreyDark = Color.FromArgb(100, 116, 139);
        public static readonly Color Cyan = Color.FromArgb(6, 182, 212);
        public static readonly Color Purple = Color.FromArgb(139, 92, 246);
        public static readonly Color Indigo = Color.FromArgb(79, 70, 229);
        public static readonly Color Orange = Color.FromArgb(249, 115, 22);
        public static readonly Color Track = Color.FromArgb(229, 231, 235);

        public static readonly Font FontBase = new Font("Microsoft YaHei UI", 9f);
        public static readonly Font FontSmall = new Font("Microsoft YaHei UI", 8.25f);
        public static readonly Font FontBold = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
        public static readonly Font FontCardName = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
        public static readonly Font FontBanner = new Font("Microsoft YaHei UI", 15.5f, FontStyle.Bold);
        public static readonly Font FontTitle = new Font("Microsoft YaHei UI", 13.5f, FontStyle.Bold);
        public static readonly Font FontBig = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
        public static readonly Font FontChip = new Font("Microsoft YaHei UI", 8f);

        public static Color StateColor(PrinterState state)
        {
            switch (state)
            {
                case PrinterState.Ready: return Green;
                case PrinterState.Printing: return Accent;
                case PrinterState.Warning: return Amber;
                case PrinterState.Error: return Red;
                case PrinterState.Offline: return Grey;
                case PrinterState.Virtual: return Grey;
                default: return Grey;
            }
        }

        public static Color StateTextColor(PrinterState state)
        {
            switch (state)
            {
                case PrinterState.Ready: return GreenDark;
                case PrinterState.Printing: return Accent;
                case PrinterState.Warning: return AmberDark;
                case PrinterState.Error: return RedDark;
                case PrinterState.Offline: return GreyDark;
                default: return GreyDark;
            }
        }

        public static Color SupplyBarColor(SupplyStatus supply)
        {
            string d = (supply.Description ?? string.Empty).ToLowerInvariant();
            if (d.IndexOf("cyan", StringComparison.Ordinal) >= 0) return Color.FromArgb(0, 174, 239);
            if (d.IndexOf("magenta", StringComparison.Ordinal) >= 0) return Color.FromArgb(236, 0, 140);
            if (d.IndexOf("yellow", StringComparison.Ordinal) >= 0) return Color.FromArgb(234, 179, 8);
            if (d.IndexOf("black", StringComparison.Ordinal) >= 0) return Color.FromArgb(55, 65, 81);
            switch (supply.Type)
            {
                case 4: return Color.FromArgb(120, 120, 120);
                case 9: return Purple;
                case 10: return Indigo;
                case 15: return Orange;
                default: return Accent;
            }
        }

        public static Color SupplyHealthColor(SupplyStatus supply)
        {
            if (!supply.PercentKnown) return Grey;
            if (supply.IsReceptacle)
            {
                if (supply.Percent >= 90) return Red;
                if (supply.Percent >= 70) return Amber;
                return Green;
            }
            if (supply.Percent <= 0) return Red;
            if (supply.Percent <= 10) return Red;
            if (supply.Percent <= 25) return Amber;
            return Green;
        }

        public static Color TrayHealthColor(TrayStatus tray)
        {
            if (!tray.PercentKnown) return Grey;
            if (tray.Percent <= 0.5) return Red;
            if (tray.Percent < 15) return Amber;
            return Green;
        }

        public static string SupplyNote(SupplyStatus supply)
        {
            if (!supply.PercentKnown) return "未上报";
            if (supply.IsReceptacle)
            {
                if (supply.Percent >= 90) return "已满";
                if (supply.Percent >= 70) return "将满";
                return string.Empty;
            }
            bool lifeUnit = supply.Type == 9 || supply.Type == 10 || supply.Type == 15 || supply.Type == 16 || supply.Type == 18 || supply.Type == 20;
            if (supply.Percent <= 0) return lifeUnit ? "寿命已尽" : "已耗尽";
            if (supply.Percent <= 10) return lifeUnit ? "寿命将尽" : "即将耗尽";
            if (supply.Percent <= 25) return lifeUnit ? "寿命偏低" : "余量低";
            return string.Empty;
        }

        public static string TrayNote(TrayStatus tray)
        {
            if (!tray.PercentKnown) return "未知";
            if (tray.Percent <= 0.5) return "缺纸";
            if (tray.Percent < 15) return "余量低";
            return "正常";
        }

        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (d > rect.Width) d = rect.Width;
            if (d > rect.Height) d = rect.Height;
            if (d <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static void FillRoundRect(Graphics g, Brush brush, RectangleF rect, float radius)
        {
            using (GraphicsPath path = RoundRect(rect, radius)) g.FillPath(brush, path);
        }

        public static void DrawPill(Graphics g, string text, Font font, Rectangle rect, Color backColor, Color textColor)
        {
            using (GraphicsPath path = RoundRect(new RectangleF(rect.X, rect.Y, rect.Width, rect.Height), rect.Height / 2f))
            using (SolidBrush brush = new SolidBrush(backColor))
            {
                g.FillPath(brush, path);
            }
            TextRenderer.DrawText(g, text, font, rect, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        public static void DrawBar(Graphics g, Rectangle rect, double percent, Color fillColor)
        {
            using (GraphicsPath track = RoundRect(new RectangleF(rect.X, rect.Y, rect.Width, rect.Height), rect.Height / 2f))
            using (SolidBrush brush = new SolidBrush(Track))
            {
                g.FillPath(brush, track);
            }
            double p = Math.Max(0, Math.Min(100, percent));
            int width = (int)Math.Round(rect.Width * p / 100.0);
            if (width <= 0) return;
            if (width < rect.Height) width = rect.Height;
            using (GraphicsPath fill = RoundRect(new RectangleF(rect.X, rect.Y, width, rect.Height), rect.Height / 2f))
            using (SolidBrush brush = new SolidBrush(fillColor))
            {
                g.FillPath(brush, fill);
            }
        }

        public static void DrawText(Graphics g, string text, Font font, Rectangle rect, Color color, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, text ?? string.Empty, font, rect, color, flags | TextFormatFlags.NoPrefix);
        }

        public static int MeasureText(string text, Font font)
        {
            return TextRenderer.MeasureText(text ?? string.Empty, font).Width;
        }

        public static void DrawPrinterGlyph(Graphics g, RectangleF area, Color color)
        {
            using (Pen pen = new Pen(color, 2f))
            {
                pen.LineJoin = LineJoin.Round;
                // top paper
                g.DrawRectangle(pen, area.X + area.Width * 0.22f, area.Y + area.Height * 0.10f, area.Width * 0.56f, area.Height * 0.30f);
                // body
                using (SolidBrush brush = new SolidBrush(color))
                {
                    g.FillRectangle(brush, area.X + area.Width * 0.08f, area.Y + area.Height * 0.38f, area.Width * 0.84f, area.Height * 0.34f);
                }
                // bottom paper
                using (SolidBrush white = new SolidBrush(Color.White))
                {
                    g.FillRectangle(white, area.X + area.Width * 0.24f, area.Y + area.Height * 0.68f, area.Width * 0.52f, area.Height * 0.24f);
                }
                // led
                using (SolidBrush led = new SolidBrush(Color.White))
                {
                    g.FillEllipse(led, area.X + area.Width * 0.14f, area.Y + area.Height * 0.46f, area.Width * 0.08f, area.Width * 0.08f);
                }
            }
        }

        public static void EnableDoubleBuffer(Control control)
        {
            try
            {
                PropertyInfo property = typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);
                if (property != null) property.SetValue(control, true, null);
            }
            catch (Exception)
            {
            }
        }
    }

    internal sealed class StackPanel : Panel
    {
        public int Gap = 8;
        public int ContentPadding = 20;

        public StackPanel()
        {
            AutoScroll = true;
            BackColor = UiTheme.Card;
            UiTheme.EnableDoubleBuffer(this);
        }

        public void AddRow(Control control)
        {
            control.Margin = Padding.Empty;
            Controls.Add(control);
        }

        public void ClearRows()
        {
            for (int i = Controls.Count - 1; i >= 0; i--)
            {
                Control control = Controls[i];
                Controls.RemoveAt(i);
                control.Dispose();
            }
        }

        public void Reflow()
        {
            int pad = ContentPadding;
            int width = ClientSize.Width - pad * 2;
            if (width < 100) width = 100;
            int total = pad;
            for (int i = 0; i < Controls.Count; i++) total += Controls[i].Height + Gap;
            bool scroll = total > ClientSize.Height;
            if (scroll) width -= SystemInformation.VerticalScrollBarWidth;
            int y = pad;
            for (int i = 0; i < Controls.Count; i++)
            {
                Control control = Controls[i];
                control.SetBounds(pad, y, width, control.Height);
                y += control.Height + Gap;
            }
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            Reflow();
        }
    }

    internal sealed class FlatButton : Control
    {
        private bool hover;
        private bool pressed;
        public bool Primary;

        public FlatButton(string text)
        {
            Text = text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 34;
            Cursor = Cursors.Hand;
            Font = UiTheme.FontBold;
            BackColor = UiTheme.Card;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            pressed = true;
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color back;
            Color textColor;
            if (Primary)
            {
                back = pressed ? Color.FromArgb(29, 78, 216) : (hover ? Color.FromArgb(59, 130, 246) : UiTheme.Accent);
                textColor = Color.White;
            }
            else
            {
                back = pressed ? Color.FromArgb(226, 232, 240) : (hover ? Color.FromArgb(241, 245, 249) : UiTheme.Card);
                textColor = UiTheme.Text;
            }
            using (GraphicsPath path = UiTheme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 8f))
            using (SolidBrush brush = new SolidBrush(back))
            {
                g.FillPath(brush, path);
                if (!Primary)
                {
                    using (Pen pen = new Pen(UiTheme.Border, 1f)) g.DrawPath(pen, path);
                }
            }
            UiTheme.DrawText(g, Text, Font, ClientRectangle, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class LiveBadge : Control
    {
        private bool active = true;
        public LiveBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Height = 30;
            Width = 120;
            BackColor = UiTheme.Card;
            Font = UiTheme.FontChip;
        }

        public bool Active
        {
            get { return active; }
            set { active = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color color = active ? UiTheme.Green : UiTheme.Grey;
            using (GraphicsPath path = UiTheme.RoundRect(new RectangleF(0.5f, 3f, Width - 1f, Height - 6f), (Height - 6f) / 2f))
            using (SolidBrush brush = new SolidBrush(active ? Color.FromArgb(236, 253, 245) : Color.FromArgb(243, 244, 246)))
            {
                g.FillPath(brush, path);
            }
            using (SolidBrush dot = new SolidBrush(color))
            {
                g.FillEllipse(dot, 10f, Height / 2f - 3.5f, 7f, 7f);
            }
            UiTheme.DrawText(g, active ? "实时监控中" : "监控已暂停", UiTheme.FontChip,
                new Rectangle(22, 0, Width - 26, Height), active ? UiTheme.GreenDark : UiTheme.GreyDark,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class PrinterCard : Control
    {
        private PrinterStatus data;
        private bool selected;
        private bool hover;

        public PrinterCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 104;
            Cursor = Cursors.Hand;
            BackColor = UiTheme.Background;
            UiTheme.EnableDoubleBuffer(this);
        }

        public PrinterStatus Data
        {
            get { return data; }
            set { data = value; Invalidate(); }
        }

        public bool Selected
        {
            get { return selected; }
            set { if (selected != value) { selected = value; Invalidate(); } }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (data == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (GraphicsPath path = UiTheme.RoundRect(new RectangleF(1f, 1f, Width - 2f, Height - 2f), 10f))
            {
                Color fill = selected ? UiTheme.CardSelected : (hover ? UiTheme.CardHover : UiTheme.Card);
                using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
                using (Pen pen = new Pen(selected ? UiTheme.Accent : UiTheme.Border, selected ? 1.6f : 1f)) g.DrawPath(pen, path);
            }

            Color stateColor = UiTheme.StateColor(data.State);
            using (GraphicsPath strip = UiTheme.RoundRect(new RectangleF(10f, 18f, 4f, Height - 36f), 2f))
            using (SolidBrush brush = new SolidBrush(stateColor))
            {
                g.FillPath(brush, strip);
            }

            TextFormatFlags singleLine = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            UiTheme.DrawText(g, data.Name, UiTheme.FontCardName,
                new Rectangle(22, 8, Width - 34, 24), UiTheme.Text, singleLine);

            // second line right side badges: 默认 / 队列 N
            int badgeRight = Width - 12;
            if (data.JobCount > 0)
            {
                string text = "队列 " + data.JobCount;
                Size queueSize = TextRenderer.MeasureText(text, UiTheme.FontChip);
                int w = queueSize.Width + 14;
                Rectangle rect = new Rectangle(badgeRight - w, 39, w, 18);
                UiTheme.DrawPill(g, text, UiTheme.FontChip, rect, Color.FromArgb(254, 243, 199), UiTheme.AmberDark);
                badgeRight -= w + 6;
            }
            if (data.IsDefault)
            {
                Size defaultSize = TextRenderer.MeasureText("默认", UiTheme.FontChip);
                int w = defaultSize.Width + 14;
                Rectangle rect = new Rectangle(badgeRight - w, 39, w, 18);
                UiTheme.DrawPill(g, "默认", UiTheme.FontChip, rect, UiTheme.AccentLight, UiTheme.Accent);
                badgeRight -= w + 6;
            }
            int badgeWidth = Width - 12 - badgeRight;

            // state line
            using (SolidBrush dot = new SolidBrush(stateColor))
            {
                g.FillEllipse(dot, 22f, 43f, 8f, 8f);
            }
            UiTheme.DrawText(g, data.Headline, UiTheme.FontBold,
                new Rectangle(36, 34, Width - 36 - 12 - badgeWidth, 24), UiTheme.StateTextColor(data.State), singleLine);

            string subline = data.Subline;
            if (data.Snmp != null && !data.Snmp.Responded && data.JobCount == 0 && data.State != PrinterState.Virtual)
                subline = "SNMP 未响应";
            UiTheme.DrawText(g, subline, UiTheme.FontSmall,
                new Rectangle(22, 58, Width - 34, 20), UiTheme.TextSecondary, singleLine);

            // bottom: network + toner mini bars
            string network;
            if (data.IsVirtual) network = "虚拟端口 " + data.Port;
            else if (!string.IsNullOrEmpty(data.IpAddress)) network = "IP " + data.IpAddress;
            else if (!string.IsNullOrEmpty(data.Port)) network = "端口 " + data.Port;
            else network = string.Empty;
            int barsWidth = 0;
            if (data.Snmp != null && data.Snmp.Responded)
            {
                int count = 0;
                for (int i = 0; i < data.Snmp.Supplies.Count; i++) if (data.Snmp.Supplies[i].Type == 3) count++;
                barsWidth = Math.Min(count, 4) * 20;
            }
            UiTheme.DrawText(g, network, UiTheme.FontSmall,
                new Rectangle(22, Height - 26, Width - 34 - barsWidth, 18), UiTheme.TextFaint, singleLine);

            if (barsWidth > 0)
            {
                int x = Width - 12 - barsWidth + 2;
                int drawn = 0;
                for (int i = 0; i < data.Snmp.Supplies.Count && drawn < 4; i++)
                {
                    SupplyStatus supply = data.Snmp.Supplies[i];
                    if (supply.Type != 3) continue;
                    Rectangle bar = new Rectangle(x + drawn * 20, Height - 19, 14, 6);
                    Color color = supply.PercentKnown ? UiTheme.SupplyBarColor(supply) : UiTheme.Grey;
                    UiTheme.DrawBar(g, bar, supply.PercentKnown ? supply.Percent : 0, color);
                    drawn++;
                }
            }
        }
    }

    internal sealed class StatusBanner : Control
    {
        private PrinterStatus data;

        public StatusBanner()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 92;
            BackColor = UiTheme.Card;
        }

        public PrinterStatus Data
        {
            get { return data; }
            set { data = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (data == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (GraphicsPath path = UiTheme.RoundRect(new RectangleF(1f, 1f, Width - 2f, Height - 2f), 12f))
            {
                Color fill = data.State == PrinterState.Error || data.State == PrinterState.Offline
                    ? Color.FromArgb(254, 242, 242)
                    : (data.State == PrinterState.Warning ? Color.FromArgb(255, 251, 235) : Color.FromArgb(240, 253, 244));
                using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
                using (Pen pen = new Pen(UiTheme.Border, 1f)) g.DrawPath(pen, path);
            }

            Color stateColor = UiTheme.StateColor(data.State);
            RectangleF iconRect = new RectangleF(18f, 20f, 52f, 52f);
            using (GraphicsPath path = UiTheme.RoundRect(iconRect, 12f))
            using (SolidBrush brush = new SolidBrush(stateColor))
            {
                g.FillPath(brush, path);
            }
            UiTheme.DrawPrinterGlyph(g, new RectangleF(iconRect.X + 10f, iconRect.Y + 8f, 32f, 34f), Color.White);

            TextFormatFlags single = TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
            UiTheme.DrawText(g, data.Name, UiTheme.FontSmall,
                new Rectangle(84, 12, Width - 250, 20), UiTheme.TextSecondary, single);
            UiTheme.DrawText(g, data.Headline, UiTheme.FontBanner,
                new Rectangle(84, 30, Width - 250, 34), UiTheme.StateTextColor(data.State), single);
            string sub = data.Subline;
            if (data.Error.Length > 0) sub = data.Error;
            UiTheme.DrawText(g, sub, UiTheme.FontBase,
                new Rectangle(84, 64, Width - 250, 22), UiTheme.TextSecondary, single);

            // right side chips
            string stateText = data.StateText;
            Size size = TextRenderer.MeasureText(stateText, UiTheme.FontChip);
            int chipWidth = Math.Max(60, size.Width + 26);
            Rectangle chip = new Rectangle(Width - 20 - chipWidth, 24, chipWidth, 26);
            Color chipBack = Color.FromArgb(255, 255, 255);
            using (GraphicsPath path = UiTheme.RoundRect(new RectangleF(chip.X, chip.Y, chip.Width, chip.Height), chip.Height / 2f))
            using (SolidBrush brush = new SolidBrush(chipBack))
            {
                g.FillPath(brush, path);
            }
            using (SolidBrush dot = new SolidBrush(stateColor))
            {
                g.FillEllipse(dot, chip.X + 8f, chip.Y + chip.Height / 2f - 3.5f, 7f, 7f);
            }
            UiTheme.DrawText(g, stateText, UiTheme.FontChip,
                new Rectangle(chip.X + 20, chip.Y, chip.Width - 24, chip.Height), UiTheme.StateTextColor(data.State),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            string updateText = "更新 " + data.LastUpdate.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            UiTheme.DrawText(g, updateText, UiTheme.FontSmall,
                new Rectangle(Width - 220, 58, 200, 18), UiTheme.TextFaint,
                TextFormatFlags.Right | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class ConsumableRow : Control
    {
        private SupplyStatus data;
        private bool wide;

        public ConsumableRow(bool wideRows)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            wide = wideRows;
            Height = 58;
            BackColor = UiTheme.Card;
        }

        public SupplyStatus Data
        {
            get { return data; }
            set { data = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (data == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (GraphicsPath path = UiTheme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 8f))
            {
                using (SolidBrush brush = new SolidBrush(UiTheme.Card)) g.FillPath(brush, path);
                using (Pen pen = new Pen(UiTheme.Border, 1f)) g.DrawPath(pen, path);
            }

            TextFormatFlags single = TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
            UiTheme.DrawText(g, data.Description, UiTheme.FontBold,
                new Rectangle(14, 6, Width - 200, 22), UiTheme.Text, single);
            UiTheme.DrawText(g, data.TypeText, UiTheme.FontSmall,
                new Rectangle(14, 28, Width - 200, 18), UiTheme.TextFaint, single);

            string note = UiTheme.SupplyNote(data);
            if (!string.IsNullOrEmpty(note))
            {
                int w = UiTheme.MeasureText(note, UiTheme.FontChip) + 16;
                Rectangle chip = new Rectangle(Width - 132 - w, 8, w, 20);
                Color back = note == "已满" || note == "已耗尽" || note == "寿命已尽" || note == "即将耗尽" || note == "寿命将尽"
                    ? Color.FromArgb(254, 226, 226)
                    : Color.FromArgb(254, 243, 199);
                Color text = note == "已满" || note == "已耗尽" || note == "寿命已尽" || note == "即将耗尽" || note == "寿命将尽"
                    ? UiTheme.RedDark
                    : UiTheme.AmberDark;
                if (note == "未上报") { back = Color.FromArgb(243, 244, 246); text = UiTheme.GreyDark; }
                UiTheme.DrawPill(g, note, UiTheme.FontChip, chip, back, text);
            }

            string percentText = data.PercentKnown ? ((int)Math.Round(data.Percent)).ToString(CultureInfo.InvariantCulture) + "%" : "—";
            UiTheme.DrawText(g, percentText, UiTheme.FontBig,
                new Rectangle(Width - 126, 6, 112, 26), UiTheme.SupplyHealthColor(data),
                TextFormatFlags.Right | TextFormatFlags.SingleLine);
            UiTheme.DrawText(g, data.CapacityText, UiTheme.FontSmall,
                new Rectangle(Width - 126, 30, 112, 18), UiTheme.TextFaint,
                TextFormatFlags.Right | TextFormatFlags.SingleLine);

            Rectangle bar = new Rectangle(14, 44, Width - 14 - 146, 8);
            if (bar.Width < 60) bar.Width = 60;
            Color barColor = data.PercentKnown ? UiTheme.SupplyBarColor(data) : UiTheme.Grey;
            UiTheme.DrawBar(g, bar, data.PercentKnown ? data.Percent : 0, barColor);
        }
    }

    internal sealed class TrayRow : Control
    {
        private TrayStatus data;

        public TrayRow()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 62;
            BackColor = UiTheme.Card;
        }

        public TrayStatus Data
        {
            get { return data; }
            set { data = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (data == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (GraphicsPath path = UiTheme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 8f))
            {
                using (SolidBrush brush = new SolidBrush(UiTheme.Card)) g.FillPath(brush, path);
                using (Pen pen = new Pen(UiTheme.Border, 1f)) g.DrawPath(pen, path);
            }

            TextFormatFlags single = TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
            UiTheme.DrawText(g, data.Name, UiTheme.FontBold,
                new Rectangle(14, 6, Width - 260, 22), UiTheme.Text, single);
            string media = "介质：" + data.MediaText + " · " + data.TypeText;
            UiTheme.DrawText(g, media, UiTheme.FontSmall,
                new Rectangle(14, 28, Width - 260, 18), UiTheme.TextFaint, single);

            string note = UiTheme.TrayNote(data);
            int noteWidth = UiTheme.MeasureText(note, UiTheme.FontChip) + 16;
            Rectangle noteChip = new Rectangle(Width - 224 - noteWidth, 9, noteWidth, 20);
            Color noteBack = note == "缺纸" ? Color.FromArgb(254, 226, 226) : (note == "余量低" ? Color.FromArgb(254, 243, 199) : (note == "正常" ? Color.FromArgb(209, 250, 229) : Color.FromArgb(243, 244, 246)));
            Color noteText = note == "缺纸" ? UiTheme.RedDark : (note == "余量低" ? UiTheme.AmberDark : (note == "正常" ? UiTheme.GreenDark : UiTheme.GreyDark));
            UiTheme.DrawPill(g, note, UiTheme.FontChip, noteChip, noteBack, noteText);

            string level = data.LevelText;
            UiTheme.DrawText(g, level, UiTheme.FontBold,
                new Rectangle(Width - 214, 6, 200, 22), UiTheme.TrayHealthColor(data),
                TextFormatFlags.Right | TextFormatFlags.SingleLine);
            UiTheme.DrawText(g, data.PercentKnown ? "已装纸张" : "容量未知", UiTheme.FontSmall,
                new Rectangle(Width - 214, 28, 200, 18), UiTheme.TextFaint,
                TextFormatFlags.Right | TextFormatFlags.SingleLine);

            Rectangle bar = new Rectangle(14, 50, Width - 14 - 234, 8);
            if (bar.Width < 60) bar.Width = 60;
            UiTheme.DrawBar(g, bar, data.PercentKnown ? data.Percent : 0, UiTheme.TrayHealthColor(data));
        }
    }

    internal sealed class SimpleRow : Control
    {
        private string title = string.Empty;
        private string stateText = string.Empty;
        private string detail = string.Empty;
        private Color chipBack = Color.FromArgb(209, 250, 229);
        private Color chipText = UiTheme.GreenDark;

        public SimpleRow()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 48;
            BackColor = UiTheme.Card;
        }

        public void SetData(string titleText, string stateTextValue, string detailText, bool danger, bool warning)
        {
            title = titleText;
            stateText = stateTextValue;
            detail = detailText;
            if (danger)
            {
                chipBack = Color.FromArgb(254, 226, 226);
                chipText = UiTheme.RedDark;
            }
            else if (warning)
            {
                chipBack = Color.FromArgb(254, 243, 199);
                chipText = UiTheme.AmberDark;
            }
            else
            {
                chipBack = Color.FromArgb(209, 250, 229);
                chipText = UiTheme.GreenDark;
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (GraphicsPath path = UiTheme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 8f))
            {
                using (SolidBrush brush = new SolidBrush(UiTheme.Card)) g.FillPath(brush, path);
                using (Pen pen = new Pen(UiTheme.Border, 1f)) g.DrawPath(pen, path);
            }

            TextFormatFlags single = TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
            if (!string.IsNullOrEmpty(stateText) && stateText.Length <= 8)
            {
                int chipWidth = UiTheme.MeasureText(stateText, UiTheme.FontChip) + 20;
                Rectangle chip = new Rectangle(Width - 14 - chipWidth, 8, chipWidth, 22);
                UiTheme.DrawPill(g, stateText, UiTheme.FontChip, chip, chipBack, chipText);
            }
            else if (!string.IsNullOrEmpty(stateText))
            {
                UiTheme.DrawText(g, stateText, UiTheme.FontBold,
                    new Rectangle(Width - 330, 6, 316, 22), chipText,
                    TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }

            UiTheme.DrawText(g, title, UiTheme.FontBold,
                new Rectangle(14, 6, Width - 220, 22), UiTheme.Text, single);
            if (!string.IsNullOrEmpty(detail))
            {
                UiTheme.DrawText(g, detail, UiTheme.FontSmall,
                    new Rectangle(14, 27, Width - 28, 18), UiTheme.TextFaint, single);
            }
        }
    }

    internal sealed class AlertRow : Control
    {
        private AlertStatus data;
        private SnmpStatus snmp;

        public AlertRow()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 54;
            BackColor = UiTheme.Card;
        }

        public void SetData(AlertStatus alert, SnmpStatus snmpStatus)
        {
            data = alert;
            snmp = snmpStatus;
            Invalidate();
        }

        private string AgeText()
        {
            if (data == null || data.TimeTicks <= 0 || snmp == null || snmp.UpTimeSec <= 0) return string.Empty;
            double age = snmp.UpTimeSec - data.TimeTicks / 100.0;
            if (age < 0) return string.Empty;
            if (age < 60) return "刚刚";
            if (age < 3600) return ((int)(age / 60)) + " 分钟前";
            if (age < 86400) return ((int)(age / 3600)) + " 小时前";
            return ((int)(age / 86400)) + " 天前";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (data == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (GraphicsPath path = UiTheme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 8f))
            {
                using (SolidBrush brush = new SolidBrush(UiTheme.Card)) g.FillPath(brush, path);
                using (Pen pen = new Pen(UiTheme.Border, 1f)) g.DrawPath(pen, path);
            }

            string level;
            Color chipBack;
            Color chipText;
            if (data.IsCritical) { level = "严重"; chipBack = Color.FromArgb(254, 226, 226); chipText = UiTheme.RedDark; }
            else if (data.IsWarning) { level = "警告"; chipBack = Color.FromArgb(254, 243, 199); chipText = UiTheme.AmberDark; }
            else { level = "提示"; chipBack = Color.FromArgb(243, 244, 246); chipText = UiTheme.GreyDark; }
            UiTheme.DrawPill(g, level, UiTheme.FontChip, new Rectangle(14, 16, 46, 22), chipBack, chipText);

            TextFormatFlags single = TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
            UiTheme.DrawText(g, AlertChinese.Text(data), UiTheme.FontBold,
                new Rectangle(70, 6, Width - 220, 22), UiTheme.Text, single);
            string detail = data.Code > 0 ? data.CodeWithNumber + " · " + data.GroupText : data.GroupText;
            string age = AgeText();
            if (age.Length > 0) detail += " · " + age;
            UiTheme.DrawText(g, detail, UiTheme.FontSmall,
                new Rectangle(70, 29, Width - 86, 18), UiTheme.TextFaint, single);
        }
    }

    internal sealed class JobRow : Control
    {
        private JobInfo data;

        public JobRow()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 56;
            BackColor = UiTheme.Card;
        }

        public JobInfo Data
        {
            get { return data; }
            set { data = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (data == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (GraphicsPath path = UiTheme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 8f))
            {
                using (SolidBrush brush = new SolidBrush(UiTheme.Card)) g.FillPath(brush, path);
                using (Pen pen = new Pen(UiTheme.Border, 1f)) g.DrawPath(pen, path);
            }

            uint flags = data.StatusFlags;
            string state;
            Color chipBack;
            Color chipText;
            if ((flags & 0x2u) != 0) { state = "错误"; chipBack = Color.FromArgb(254, 226, 226); chipText = UiTheme.RedDark; }
            else if ((flags & 0x10u) != 0) { state = "打印中"; chipBack = Color.FromArgb(219, 234, 254); chipText = UiTheme.Accent; }
            else if ((flags & 0x8u) != 0) { state = "处理中"; chipBack = Color.FromArgb(224, 231, 255); chipText = UiTheme.Indigo; }
            else if ((flags & 0x1u) != 0) { state = "已暂停"; chipBack = Color.FromArgb(254, 243, 199); chipText = UiTheme.AmberDark; }
            else { state = data.StatusText; chipBack = Color.FromArgb(243, 244, 246); chipText = UiTheme.GreyDark; }
            UiTheme.DrawPill(g, state, UiTheme.FontChip, new Rectangle(14, 17, 56, 22), chipBack, chipText);

            TextFormatFlags single = TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
            UiTheme.DrawText(g, data.Document, UiTheme.FontBold,
                new Rectangle(80, 6, Width - 250, 22), UiTheme.Text, single);
            string sub = "用户 " + (string.IsNullOrEmpty(data.User) ? "—" : data.User)
                + " · 任务 #" + data.JobId
                + (data.Submitted > DateTime.MinValue ? " · " + data.Submitted.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture) : string.Empty);
            UiTheme.DrawText(g, sub, UiTheme.FontSmall,
                new Rectangle(80, 30, Width - 90, 18), UiTheme.TextFaint, single);

            string pages = data.PagesPrinted + " / " + data.TotalPages + " 页";
            UiTheme.DrawText(g, pages, UiTheme.FontBold,
                new Rectangle(Width - 160, 6, 146, 22), UiTheme.Text,
                TextFormatFlags.Right | TextFormatFlags.SingleLine);
            UiTheme.DrawText(g, data.StatusText, UiTheme.FontSmall,
                new Rectangle(Width - 160, 30, 146, 18), UiTheme.TextFaint,
                TextFormatFlags.Right | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class EmptyState : Control
    {
        private string title;
        private string detail;

        public EmptyState()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 120;
            BackColor = UiTheme.Card;
            title = "未选择打印机";
            detail = "请从左侧列表选择一台打印机";
        }

        public void SetText(string titleText, string detailText)
        {
            title = titleText;
            detail = detailText;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = UiTheme.RoundRect(new RectangleF(1f, 1f, Width - 2f, Height - 2f), 10f))
            {
                using (SolidBrush brush = new SolidBrush(UiTheme.Card)) g.FillPath(brush, path);
                using (Pen pen = new Pen(UiTheme.Border, 1f)) g.DrawPath(pen, path);
            }
            UiTheme.DrawText(g, title, UiTheme.FontBig,
                new Rectangle(0, Height / 2 - 30, Width, 26), UiTheme.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine);
            UiTheme.DrawText(g, detail, UiTheme.FontSmall,
                new Rectangle(0, Height / 2 + 2, Width, 20), UiTheme.TextFaint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine);
        }
    }
}

