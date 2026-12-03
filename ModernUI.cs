using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SchoolServerApp
{
    public class ModernCard : Panel
    {
        public int Radius { get; set; } = 14;
        public ModernCard()
        {
            BackColor = Color.White;
            Padding = new Padding(15);
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateRegion();
            Invalidate();
        }
        private void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            using var path = GetPath();
            this.Region = new Region(path);
        }
        private GraphicsPath GetPath()
        {
            var path = new GraphicsPath();
            int d = Radius * 2;
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(Width - d - 1, 0, d, d, 270, 90);
            path.AddArc(Width - d - 1, Height - d - 1, d, d, 0, 90);
            path.AddArc(0, Height - d - 1, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            base.OnPaint(e);
            using var path = GetPath();
            using var pen = new Pen(Color.FromArgb(226, 232, 240), 1);
            e.Graphics.DrawPath(pen, path);
        }
    }

    public static class UIHelper
    {
        public static Button MakeBtn(string text, Color bg, Point loc, Size size) => new Button
        {
            Text = text, Location = loc, Size = size, BackColor = bg, ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            FlatAppearance = { BorderSize = 0 }
        };
    }
}
