using System;
using System.Drawing;
using System.Windows.Forms;

namespace M42Tool
{
    internal static class T
    {
        public static readonly Color Sand = Color.FromArgb(0xDD, 0xD7, 0xC5);
        public static readonly Color SandDark = Color.FromArgb(0xCB, 0xC4, 0xB0);
        public static readonly Color Side = Color.FromArgb(0x17, 0x17, 0x1B);
        public static readonly Color Side2 = Color.FromArgb(0x22, 0x22, 0x28);
        public static readonly Color Card = Color.FromArgb(0xFB, 0xFA, 0xF5);
        public static readonly Color Ink = Color.FromArgb(0x23, 0x23, 0x27);
        public static readonly Color Muted = Color.FromArgb(0x70, 0x6B, 0x5E);
        public static readonly Color Red = Color.FromArgb(0xD8, 0x28, 0x00);
        public static readonly Color RedHi = Color.FromArgb(0xF0, 0x40, 0x20);
        public static readonly Color RedLo = Color.FromArgb(0xA8, 0x1C, 0x00);
        public static readonly Color GrayHi = Color.FromArgb(0xF1, 0xED, 0xE2);
        public static readonly Color Gray = Color.FromArgb(0xE4, 0xDE, 0xCF);
        public static readonly Color GrayLo = Color.FromArgb(0xBD, 0xB5, 0xA3);
        public static readonly Color Green = Color.FromArgb(0x2E, 0x7D, 0x32);
        public static readonly Color Amber = Color.FromArgb(0xB2, 0x6A, 0x00);

        public static Font Base(float size = 9F, bool bold = false)
        {
            return new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        }
        public static Font Pixel(float size = 12F, bool bold = true)
        {
            return new Font("Consolas", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        }
    }

    internal sealed class Card : Panel
    {
        public string Title;
        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = T.Card;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(T.Card);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (Pen p = new Pen(T.Ink)) g.DrawRectangle(p, r);
            if (!string.IsNullOrEmpty(Title))
            {
                using (SolidBrush b = new SolidBrush(T.Red)) g.FillRectangle(b, 14, 13, 4, 18);
                TextRenderer.DrawText(g, Title, T.Base(10.5F, true), new Point(24, 12), T.Ink);
                using (Pen line = new Pen(Color.FromArgb(0xDD, 0xD7, 0xC8)))
                    g.DrawLine(line, 14, 39, Width - 15, 39);
            }
            base.OnPaint(e);
        }
    }

    internal enum BtnKind { Red, Gray, Dark }

    internal sealed class NesButton : Button
    {
        public BtnKind Kind = BtnKind.Gray;
        public NesButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = T.Base(9F, true);
            Cursor = Cursors.Hand;
            Size = new Size(96, 34);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color hi, body, lo, fore;
            if (!Enabled)
            {
                hi = Color.FromArgb(0xEC, 0xE8, 0xDD); body = Color.FromArgb(0xD4, 0xCE, 0xBF); lo = Color.FromArgb(0xB7, 0xB0, 0xA0); fore = T.Muted;
            }
            else if (Kind == BtnKind.Red)
            {
                hi = T.RedHi; body = T.Red; lo = T.RedLo; fore = Color.White;
            }
            else if (Kind == BtnKind.Dark)
            {
                hi = Color.FromArgb(0x3A, 0x3A, 0x42); body = T.Side2; lo = Color.Black; fore = Color.White;
            }
            else
            {
                hi = T.GrayHi; body = T.Gray; lo = T.GrayLo; fore = T.Ink;
            }

            int press = ClientRectangle.Contains(PointToClient(Cursor.Position)) && MouseButtons == MouseButtons.Left ? 2 : 0;
            using (SolidBrush b = new SolidBrush(body)) g.FillRectangle(b, r);
            using (SolidBrush b = new SolidBrush(hi)) g.FillRectangle(b, 1, 1 + press, Width - 3, 2);
            using (SolidBrush b = new SolidBrush(lo)) g.FillRectangle(b, 1, Height - 4 + press, Width - 3, 2);
            using (Pen p = new Pen(T.Ink)) g.DrawRectangle(p, r);
            Rectangle tr = new Rectangle(0, press, Width, Height);
            TextRenderer.DrawText(g, Text, Font, tr, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class NavButton : Button
    {
        public bool Active;
        public NavButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = T.Base(9.5F, false);
            Cursor = Cursors.Hand;
            Height = 42;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Active ? T.Red : T.Side);
            if (Active)
            {
                using (SolidBrush b = new SolidBrush(T.RedHi)) g.FillRectangle(b, 0, 0, Width, 2);
                using (SolidBrush b = new SolidBrush(T.RedLo)) g.FillRectangle(b, 0, Height - 2, Width, 2);
            }
            Color fg = Active ? Color.White : Color.FromArgb(0xC9, 0xC5, 0xBA);
            TextRenderer.DrawText(g, "  " + Text, T.Base(9.5F, Active), new Rectangle(18, 0, Width - 20, Height), fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }

    internal sealed class PixelCheckBox : CheckBox
    {
        public PixelCheckBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = T.Base(9F);
            AutoSize = false;
            Height = 24;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent == null ? T.Card : Parent.BackColor);
            Rectangle box = new Rectangle(0, 4, 16, 16);
            using (SolidBrush b = new SolidBrush(T.Gray)) g.FillRectangle(b, box);
            using (Pen p = new Pen(T.Ink)) g.DrawRectangle(p, box);
            if (Checked)
            {
                using (Pen p = new Pen(T.Red, 2.4f))
                {
                    p.StartCap = System.Drawing.Drawing2D.LineCap.Square;
                    p.EndCap = System.Drawing.Drawing2D.LineCap.Square;
                    g.DrawLines(p, new Point[] { new Point(3, 12), new Point(7, 15), new Point(14, 6) });
                }
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(23, 0, Width - 24, Height), T.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }
}
