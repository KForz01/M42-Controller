using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace M42Tool
{
    public enum M42HotKey
    {
        None,
        Left,
        Right,
        Middle,
        X1,
        X2,
        WheelUp,
        WheelDown,
        Led
    }

    /// <summary>
    /// M42 俯视图 + 左右引线标签。坐标沿用 v1.3.0 已对实拍图校准的 237×529 基准。
    /// </summary>
    public sealed class MouseMapPanel : Panel
    {
        private struct Hit
        {
            public M42HotKey Key;
            public RectangleF Rect;
        }

        private readonly List<Hit> _hits = new List<Hit>();
        private M42HotKey _active;
        private M42HotKey _hover;
        private static Bitmap _photo;

        public Action<M42HotKey> Pick;

        public MouseMapPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Cursor = Cursors.Default;
        }

        public void SetActive(M42HotKey key)
        {
            if (_active == key) return;
            _active = key;
            Invalidate();
        }

        private static Bitmap Photo()
        {
            if (_photo != null) return _photo;
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream st = asm.GetManifestResourceStream("M42Top.png"))
                {
                    if (st == null) return null;
                    using (Image img = Image.FromStream(st)) _photo = new Bitmap(img);
                }
            }
            catch
            {
                _photo = null;
            }
            return _photo;
        }

        private void AddHit(M42HotKey key, RectangleF rect)
        {
            _hits.Add(new Hit { Key = key, Rect = RectangleF.Inflate(rect, 2f, 2f) });
        }

        private M42HotKey HitTest(Point p)
        {
            for (int i = _hits.Count - 1; i >= 0; i--)
                if (_hits[i].Rect.Contains(p)) return _hits[i].Key;
            return M42HotKey.None;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            M42HotKey k = HitTest(e.Location);
            if (k != _hover)
            {
                _hover = k;
                Cursor = k == M42HotKey.None ? Cursors.Default : Cursors.Hand;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = M42HotKey.None;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            M42HotKey k = HitTest(e.Location);
            if (k != M42HotKey.None && Pick != null) Pick(k);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            using (SolidBrush bg = new SolidBrush(BackColor)) g.FillRectangle(bg, ClientRectangle);
            _hits.Clear();

            Bitmap photo = Photo();
            if (photo == null)
            {
                TextRenderer.DrawText(g, "缺少 M42Top.png 资源", Theme.F(9f), ClientRectangle,
                    Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            float sc = (Height - 24f) / photo.Height;
            if (sc > 1.05f) sc = 1.05f;
            float roomW = Width - 176f;
            if (photo.Width * sc > roomW) sc = roomW / photo.Width;
            float pw = photo.Width * sc;
            float ph = photo.Height * sc;
            float ox = (Width - pw) / 2f;
            float oy = (Height - ph) / 2f;
            g.DrawImage(photo, new RectangleF(ox, oy, pw, ph));

            Func<float, float> x = delegate(float v) { return ox + v * sc; };
            Func<float, float> y = delegate(float v) { return oy + v * sc; };

            DrawTag(g, "左键", 4f, 58f, 70f, _active == M42HotKey.Left, _hover == M42HotKey.Left,
                new PointF(x(35f), y(150f)), M42HotKey.Left);
            DrawTag(g, "侧键 前进", 4f, 296f, 76f, _active == M42HotKey.X2, _hover == M42HotKey.X2,
                new PointF(x(9f), y(247f)), M42HotKey.X2);
            DrawTag(g, "侧键 后退", 4f, 366f, 76f, _active == M42HotKey.X1, _hover == M42HotKey.X1,
                new PointF(x(9f), y(333f)), M42HotKey.X1);

            float rx = Width - 88f;
            DrawTag(g, "右键", rx, 96f, 84f, _active == M42HotKey.Right, _hover == M42HotKey.Right,
                new PointF(x(198f), y(120f)), M42HotKey.Right);
            DrawTag(g, "滚轮上", rx, 146f, 84f, _active == M42HotKey.WheelUp, _hover == M42HotKey.WheelUp,
                new PointF(x(118f), y(132f)), M42HotKey.WheelUp);
            DrawTag(g, "中键", rx, 186f, 84f, _active == M42HotKey.Middle, _hover == M42HotKey.Middle,
                new PointF(x(118f), y(175f)), M42HotKey.Middle);
            DrawTag(g, "滚轮下", rx, 226f, 84f, _active == M42HotKey.WheelDown, _hover == M42HotKey.WheelDown,
                new PointF(x(118f), y(218f)), M42HotKey.WheelDown);
            DrawTag(g, "灯效键", rx, 300f, 84f, _active == M42HotKey.Led, _hover == M42HotKey.Led,
                new PointF(x(118f), y(265f)), M42HotKey.Led);
        }

        private static Color WireColor { get { return Theme.WireColor; } }

        private void DrawTag(Graphics g, string text, float x, float y, float w,
            bool hot, bool hover, PointF to, M42HotKey key)
        {
            RectangleF box = new RectangleF(x, y, w, 24f);
            AddHit(key, box);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            Color fill = hot ? Theme.Accent : (hover ? Theme.AccentSoft : Theme.InputBg);
            Color edge = hot ? Theme.AccentDeep : (hover ? Theme.Accent : Color.FromArgb(0xC7, 0xD5, 0xE7));
            RectangleF rf = new RectangleF(box.X, box.Y, box.Width, box.Height);
            float tagRadius = Theme.Retro ? 2f : 8f;
            // 漂浮小投影
            using (GraphicsPath sp = Theme.Round(new RectangleF(rf.X, rf.Y + (Theme.Retro ? 0f : 1.6f), rf.Width, rf.Height), tagRadius))
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(hot ? 46 : 18, Theme.CardShadow)))
                g.FillPath(sb, sp);
            using (GraphicsPath gp = Theme.Round(rf, tagRadius))
            {
                using (LinearGradientBrush lb = new LinearGradientBrush(
                    new RectangleF(rf.X, rf.Y, rf.Width, rf.Height + 1),
                    Theme.Lighten(fill, hot ? 0.10 : 0.03), hot ? Theme.AccentDeep : Theme.Darken(fill, 0.04),
                    LinearGradientMode.Vertical))
                    g.FillPath(lb, gp);
                using (Pen p = new Pen(edge, hover || hot ? 1.5f : 1.05f))
                    g.DrawPath(p, gp);
            }
            Color fore = hot ? Color.White : (hover ? Theme.AccentDeep : Theme.Sub);
            TextRenderer.DrawText(g, text, Theme.FB(8f), Rectangle.Round(box), fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            float fromX = to.X > box.Right ? box.Right : (to.X < box.Left ? box.Left : box.Left + box.Width / 2f);
            float fromY = box.Top + box.Height / 2f;
            using (Pen p = new Pen(hot ? Theme.Accent : WireColor, hot ? 1.7f : 1.1f))
                g.DrawLine(p, fromX, fromY, to.X, to.Y);

            using (SolidBrush b = new SolidBrush(Theme.InputBg))
                g.FillEllipse(b, to.X - 4.6f, to.Y - 4.6f, 9.2f, 9.2f);
            using (Pen p = new Pen(hot ? Theme.Accent : WireColor, 1.2f))
                g.DrawEllipse(p, to.X - 4.6f, to.Y - 4.6f, 9.2f, 9.2f);
            using (SolidBrush b = new SolidBrush(hot ? Theme.Accent : WireColor))
                g.FillEllipse(b, to.X - 2.4f, to.Y - 2.4f, 4.8f, 4.8f);
        }
    }
}
