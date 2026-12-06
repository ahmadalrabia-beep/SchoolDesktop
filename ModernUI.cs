using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public class ModernCard : Panel
    {
        public int Radius { get; set; } = 14;
        public ModernCard() { BackColor = Color.White; Padding = new Padding(15); DoubleBuffered = true; ResizeRedraw = true; }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if (Width > 0 && Height > 0) { using var p = GetPath(); Region = new Region(p); } Invalidate(); }
        private GraphicsPath GetPath()
        {
            var path = new GraphicsPath(); int d = Radius * 2;
            path.AddArc(0, 0, d, d, 180, 90); path.AddArc(Width - d - 1, 0, d, d, 270, 90);
            path.AddArc(Width - d - 1, Height - d - 1, d, d, 0, 90); path.AddArc(0, Height - d - 1, d, d, 90, 90);
            path.CloseFigure(); return path;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; base.OnPaint(e);
            using var path = GetPath(); using var pen = new Pen(Color.FromArgb(226, 232, 240), 1); e.Graphics.DrawPath(pen, path);
        }
    }

    public static class UIHelper
    {
        public static Button MakeBtn(string text, Color bg, Point loc, Size size) => new Button
        {
            Text = text, Location = loc, Size = size, BackColor = bg, ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), FlatAppearance = { BorderSize = 0 }
        };

        public static Button MakeSideBtn(string text, Color bg) => new Button
        {
            Text = text, Dock = DockStyle.Top, Height = 44, BackColor = bg, ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 12, 0), Margin = new Padding(0, 0, 0, 8), Font = new Font("Segoe UI", 10f, FontStyle.Bold), FlatAppearance = { BorderSize = 0 }
        };

        public static Panel MakeStatCard(string title, out Label valLbl, Color accent)
        {
            var card = new ModernCard { Dock = DockStyle.Fill, Margin = new Padding(4, 0, 4, 0), Padding = new Padding(14, 8, 14, 8) };
            valLbl = new Label { Text = "0", Dock = DockStyle.Right, Width = 70, ForeColor = accent, Font = new Font("Segoe UI", 20f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter };
            var tLbl = new Label { Text = title, Dock = DockStyle.Fill, ForeColor = Color.FromArgb(71, 85, 105), Font = new Font("Segoe UI", 10f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
            card.Controls.Add(tLbl); card.Controls.Add(valLbl); return card;
        }
    }
}
