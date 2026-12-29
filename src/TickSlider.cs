using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace M42Tool
{
    /// <summary>
    /// 带刻度的整数滑块：点轨道上哪一处，就直接跳到最近的那一档，也能按住拖着走。
    /// 系统自带的 TrackBar 点轨道只会按 LargeChange 挪一格（点了半天也到不了位），
    /// 外观也跟不上这套界面，所以这里自己画。
    /// </summary>
    public class TickSlider : Control
    {
        private int _min = 0;
        private int _max = 10;
        private int _value = 0;

        private const int Inset = 10;    // 轨道两端各留半个滑块的宽度，避免滑块画到框外
        private const int TrackH = 4;
        private const int ThumbR = 7;
        private const int TickH = 6;
        private const int TickGap = 2;

        public event EventHandler ValueChanged;

        /// <summary>可选：把刻度值格式化成实际物理量（例如响应等级 0~7 对应 2~16 ms）。</summary>
        public Func<int, string> TickLabelFormat;

        public TickSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            TabStop = true;
            Height = 52;
        }

        public int Minimum
        {
            get { return _min; }
            set { _min = value; if (_value < _min) Value = _min; Invalidate(); }
        }

        public int Maximum
        {
            get { return _max; }
            set { _max = value; if (_value > _max) Value = _max; Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int v = value;
                if (v < _min) v = _min;
                if (v > _max) v = _max;
                if (v == _value) return;
                _value = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        /// <summary>某一档在控件里的横坐标。</summary>
        private int XOfValue(int v)
        {
            int span = Width - Inset * 2;
            if (span <= 0) return Inset;
            if (_max == _min) return Inset + span / 2;
            return Inset + (int)Math.Round((v - _min) * (double)span / (_max - _min));
        }

        /// <summary>横坐标落在哪一档（四舍五入，等于吸附到最近刻度）。</summary>
        private int ValueOfX(int x)
        {
            int span = Width - Inset * 2;
            if (span <= 0 || _max == _min) return _min;
            double t = (x - Inset) / (double)span;
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            return _min + (int)Math.Round(t * (_max - _min));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            Value = ValueOfX(e.X);          // 点哪到哪
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if ((e.Button & MouseButtons.Left) != 0) Value = ValueOfX(e.X);
        }

        protected override bool IsInputKey(System.Windows.Forms.Keys k)
        {
            if (k == System.Windows.Forms.Keys.Left || k == System.Windows.Forms.Keys.Right) return true;
            return base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == System.Windows.Forms.Keys.Left) { Value = _value - 1; e.Handled = true; }
            else if (e.KeyCode == System.Windows.Forms.Keys.Right) { Value = _value + 1; e.Handled = true; }
        }

        private int CenterY { get { return ThumbR + 6; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color surface = Parent != null ? Parent.BackColor : Theme.Surface;
            using (SolidBrush bg = new SolidBrush(surface))
                g.FillRectangle(bg, ClientRectangle);

            int cy = CenterY;
            int x0 = Inset, x1 = Width - Inset;
            int tx = XOfValue(_value);

            // 现代轨道：细圆角槽 + 已选渐变高亮
            int th = 6;
            RectangleF track = new RectangleF(x0, cy - th / 2f, Math.Max(4, x1 - x0), th);
            using (GraphicsPath tp = Theme.Round(track, th / 2f))
            using (SolidBrush tb = new SolidBrush(Theme.TrackIdle))
                g.FillPath(tb, tp);
            if (tx > x0)
            {
                RectangleF active = new RectangleF(x0, cy - th / 2f, Math.Max(4, tx - x0), th);
                using (GraphicsPath ap = Theme.Round(active, th / 2f))
                using (LinearGradientBrush lb = new LinearGradientBrush(
                    new RectangleF(active.X, active.Y, active.Width, active.Height), Theme.AccentHover, Theme.AccentDeep, LinearGradientMode.Horizontal))
                    g.FillPath(lb, ap);
            }

            // 刻度点
            int ticks = _max - _min;
            for (int i = 0; i <= ticks; i++)
            {
                int v = _min + i;
                int x = XOfValue(v);
                bool on = v <= _value;
                using (SolidBrush b = new SolidBrush(on ? Theme.Accent : Theme.Line))
                    g.FillEllipse(b, x - 1.5f, cy + th / 2f + 5f, 3f, 3f);
            }

            // 刻度数字
            using (Font f = Theme.F(7.5f))
            using (Brush b = new SolidBrush(Theme.Sub))
            {
                int numY = cy + th / 2 + 14;
                int mid = _min + ticks / 2;
                DrawNum(g, f, b, FormatTick(_min), XOfValue(_min), numY, 0);
                if (ticks >= 4) DrawNum(g, f, b, FormatTick(mid), XOfValue(mid), numY, 1);
                DrawNum(g, f, b, FormatTick(_max), XOfValue(_max), numY, 2);
            }

            // 滑块：带投影与白色高光圈的圆钮，保留足够触控/点击面积
            float kd = 18f;
            float kx = tx - kd / 2f, ky = cy - kd / 2f;
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(48, Theme.CardShadow)))
                g.FillEllipse(sh, kx + 0.5f, ky + 2.2f, kd, kd);
            using (SolidBrush kb = new SolidBrush(Color.White))
                g.FillEllipse(kb, kx, ky, kd, kd);
            using (Pen kp = new Pen(Theme.Accent, 2.4f))
                g.DrawEllipse(kp, kx + 3.2f, ky + 3.2f, kd - 6.4f, kd - 6.4f);
        }

        private string FormatTick(int value)
        {
            if (TickLabelFormat != null)
            {
                try { return TickLabelFormat(value); }
                catch { }
            }
            return value.ToString();
        }

        /// <summary>align：0 左对齐、1 居中、2 右对齐。</summary>
        private static void DrawNum(Graphics g, Font f, Brush b, string s, int x, int y, int align)
        {
            SizeF sz = g.MeasureString(s, f);
            float dx = align == 0 ? x : (align == 1 ? x - sz.Width / 2f : x - sz.Width);
            g.DrawString(s, f, b, dx, y);
        }
    }
}

