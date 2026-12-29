using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace M42Tool
{
    /// <summary>
    /// 视觉规范 v2（圆角扁平）：左侧深墨导航 + 浅灰内容底 + 白色圆角卡片 + 珊瑚橙强调。
    /// 控件全部使用系统原生控件，圆角通过 Region 裁切实现，避免自绘容器造成的绘制串位。
    /// </summary>
    public static partial class Theme
    {
        // ---------------- 颜色与圆角 ----------------
        // V2.3.4 起整套视觉参数由 ThemeCatalog.cs 中的内置主题预设提供，
        // 通过 Theme.ApplyTheme(id) 切换；这里的属性保持旧调用名不变，避免大范围改动绘制代码。
        // 兼容旧名字

        /// <summary>
        /// NES 复古按钮/面板：直角、1px 墨色描边、上/左一道高光、下/右一道暗边。
        /// 按下时高光和暗边对调、整体压暗一档，做出"键程"的错觉。
        /// 这套画法是照着刷写器（M42_firmware_update.exe）的按钮皮肤做的，两边观感一致。
        /// </summary>
        public static void PixelBox(Graphics g, Rectangle r, Color fill, Color ink, bool pressed, float radius = -1f)
        {
            if (r.Width < 4 || r.Height < 4) return;
            SmoothingMode old = g.SmoothingMode;
            PixelOffsetMode oldOff = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            float rad = Math.Min(radius > 0f ? radius : 10f, Math.Min(r.Width, r.Height) / 2f);
            RectangleF rf = new RectangleF(r.X + 0.5f, r.Y + 0.5f + (pressed ? 1f : 0f), r.Width - 1f, r.Height - 1f);
            using (GraphicsPath gp = Round(rf, rad))
            {
                Color top = pressed ? Darken(fill, 0.1) : Lighten(fill, 0.06);
                Color bot = pressed ? Darken(fill, 0.16) : Darken(fill, 0.04);
                using (LinearGradientBrush lb = new LinearGradientBrush(rf, top, bot, LinearGradientMode.Vertical))
                    g.FillPath(lb, gp);
                using (Pen bp = new Pen(Color.FromArgb(175, ink), 1f))
                    g.DrawPath(bp, gp);
            }
            g.SmoothingMode = old;
            g.PixelOffsetMode = oldOff;
        }

        internal static readonly Color RetroButtonInk = Color.FromArgb(0x17, 0x17, 0x1B);
        internal static readonly Color RetroButtonFace = Color.FromArgb(0xEF, 0xEB, 0xE0);
        internal static readonly Color RetroButtonHover = Color.FromArgb(0xE7, 0xE2, 0xD3);
        internal static readonly Color RetroButtonDown = Color.FromArgb(0xE6, 0xE1, 0xD2);

        /// <summary>
        /// V2.1.4 原版 NES 像素按钮：硬边 1px 墨框 + 1px 上左高光 + 1px 下右暗边；
        /// 按下时整体压暗并反转高光/暗边，不做抗锯齿、不做圆角和渐变。
        /// </summary>
        internal static void RetroPixelBox(Graphics g, Rectangle r, Color fill, Color ink, bool pressed)
        {
            if (r.Width < 4 || r.Height < 4) return;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            using (SolidBrush b = new SolidBrush(ink))
                g.FillRectangle(b, r);

            Color body = pressed ? Darken(fill, 0.12) : fill;
            using (SolidBrush b = new SolidBrush(body))
                g.FillRectangle(b, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);

            Color hi = pressed ? Darken(fill, 0.34) : Lighten(fill, 0.42);
            Color lo = pressed ? Lighten(fill, 0.18) : Darken(fill, 0.36);
            using (SolidBrush b = new SolidBrush(hi))
            {
                g.FillRectangle(b, r.X + 1, r.Y + 1, r.Width - 2, 1);
                g.FillRectangle(b, r.X + 1, r.Y + 1, 1, r.Height - 2);
            }
            using (SolidBrush b = new SolidBrush(lo))
            {
                g.FillRectangle(b, r.X + 1, r.Y + r.Height - 2, r.Width - 2, 1);
                g.FillRectangle(b, r.X + r.Width - 2, r.Y + 1, 1, r.Height - 2);
            }
            g.SmoothingMode = old;
        }

        /// <summary>现代玻璃卡片描边：圆角双线（冷灰外缘 + 顶部白色高光）。</summary>
        public static void PixelFrame(Graphics g, Rectangle r, Color ink, Color hi, Color lo)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            RectangleF rf = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
            using (GraphicsPath gp = Round(rf, 14f))
            {
                using (Pen p = new Pen(Color.FromArgb(190, CardBorder), 1.2f))
                    g.DrawPath(p, gp);
                using (Pen hiPen = new Pen(Color.FromArgb(150, Color.White), 1f))
                {
                    hiPen.StartCap = LineCap.Round;
                    hiPen.EndCap = LineCap.Round;
                    g.DrawLine(hiPen, rf.X + 16f, rf.Y + 1.1f, rf.Right - 16f, rf.Y + 1.1f);
                }
            }
            g.SmoothingMode = old;
        }

        // ---------------- 字体 ----------------
        public const string FamilyName = "Microsoft YaHei UI";
        private const string Family = FamilyName;

        public static Font F(float size)
        {
            return new Font(Family, size, FontStyle.Regular, GraphicsUnit.Point);
        }

        public static Font FB(float size)
        {
            return new Font(Family, size, FontStyle.Bold, GraphicsUnit.Point);
        }

        public static Font Mono(float size)
        {
            return new Font("Consolas", size, FontStyle.Regular, GraphicsUnit.Point);
        }

        // ---------------- 圆角 ----------------
        public static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0)
            {
                p.AddRectangle(r);
                p.CloseFigure();
                return p;
            }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>把控件裁成圆角矩形（尺寸变化时自动重算）。</summary>
        public static void RoundControl(Control c, int radius)
        {
            EventHandler apply = delegate
            {
                if (c.Width <= 0 || c.Height <= 0) return;
                int r = Math.Min(radius, Math.Min(c.Width, c.Height) / 2);
                using (GraphicsPath p = Round(new RectangleF(0, 0, c.Width, c.Height), r))
                    c.Region = new Region(p);
            };
            c.Resize += apply;
            c.HandleCreated += delegate { apply(null, EventArgs.Empty); };
            if (c.IsHandleCreated) apply(null, EventArgs.Empty);
        }

        /// <summary>取控件所在容器的实色背景，用于圆角边缘的抗锯齿过渡，避免 Region 裁切产生锯齿。</summary>
        public static Color UnderColor(Control c)
        {
            Control p = c != null ? c.Parent : null;
            while (p != null)
            {
                if (p.BackColor.A == 255) return p.BackColor;
                p = p.Parent;
            }
            return Surface;
        }

        public static Color Mix(Color a, Color b, double t)
        {
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static Color Darken(Color c, double t) { return Mix(c, Color.Black, t); }
        public static Color Lighten(Color c, double t) { return Mix(c, Color.White, t); }

        public static bool IsLight(Color c)
        {
            return (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) > 168;
        }

        // ---------------- 文字 ----------------
        /// <summary>卡片内的说明文字（白底）。</summary>
        public static Label Label(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.SetBounds(x, y, w, 20);
            l.AutoSize = false;
            l.ForeColor = Sub;
            l.Font = F(9f);
            l.BackColor = Color.Transparent;
            return l;
        }

        /// <summary>白底上的小字提示。底色透明，贴在什么颜色的卡片上就跟着什么色。</summary>
        public static Label Hint(string text, int x, int y, int w)
        {
            Label l = Label(text, x, y, w);
            l.Font = F(8.5f);
            l.ForeColor = Sub;
            l.BackColor = Color.Transparent;
            return l;
        }

        /// <summary>页面底色上的小字提示。</summary>
        public static Label PageHint(string text, int x, int y, int w)
        {
            Label l = Label(text, x, y, w);
            l.Font = F(9f);
            l.ForeColor = Sub;
            l.BackColor = Color.Transparent;
            return l;
        }

        /// <summary>
        /// 底色上的说明文字：透明背景（不画白条），可指定颜色和字号。
        /// 页面底部的常驻说明和状态行都用它，才不会在米色底上糊一块白。
        /// </summary>
        public static Label Caption(string text, int x, int y, int w, Color color, float size)
        {
            Label l = new Label();
            l.Text = text;
            l.SetBounds(x, y, w, 18);
            l.AutoSize = false;
            l.Font = F(size);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.TextAlign = ContentAlignment.MiddleLeft;
            return l;
        }

        public static Label SectionTitle(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.SetBounds(x, y, w, 24);
            l.ForeColor = Theme.Text;
            l.Font = FB(10f);
            l.BackColor = Color.Transparent;
            return l;
        }

        /// <summary>页面大标题（画在页面底色上）。</summary>
        public static Label PageTitle(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.SetBounds(x, y, w, 38);
            l.ForeColor = Theme.Text;
            l.Font = FB(18f);
            l.BackColor = Color.Transparent;
            return l;
        }

        /// <summary>字段名小标签（白底）。</summary>
        public static Label FieldLabel(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.SetBounds(x, y, w, 18);
            l.ForeColor = Sub;
            l.Font = F(8.5f);
            // 透明底：字段名本来就该贴在卡片上。写死 Surface 的话，
            // 卡片底色一换成窗口的米色，每个标签底下都会留一块白斑。
            l.BackColor = Color.Transparent;
            return l;
        }

        // ---------------- 卡片 ----------------
        public class CardPanel : Panel
        {
            private Label _title;
            private Label _cap;
            private int _cornerRadius = Theme.CardCornerRadius;

            public int CornerRadius
            {
                get { return _cornerRadius; }
                set { _cornerRadius = Math.Max(0, value); Invalidate(); }
            }

            public CardPanel()
            {
                BackColor = Theme.Surface;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                    | ControlStyles.AllPaintingInWmPaint, true);
            }

            private bool _mark = true;

            public bool ShowMark
            {
                get { return _mark; }
                set
                {
                    _mark = value;
                    if (_title != null) _title.Left = value ? 32 : 20;
                    Invalidate();
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;

                float m = 4f;
                RectangleF card = new RectangleF(m, m - 1f, Width - m * 2f, Height - m * 2f - 1f);
                int rad = Math.Max(0, Math.Min(_cornerRadius, Math.Min(Width, Height) / 2));

                if (Theme.Retro)
                {
                    // 复古 NES：去掉柔光玻璃投影，压成纸张卡片 + 1px 墨线描边。
                    using (GraphicsPath gp = Round(card, rad))
                    {
                        using (SolidBrush bg = new SolidBrush(BackColor))
                            g.FillPath(bg, gp);
                        using (Pen bp = new Pen(Theme.CardBorder, 1.4f))
                            g.DrawPath(bp, gp);
                        if (card.Height > 8f && card.Width > 8f)
                        {
                            using (Pen hp = new Pen(Color.FromArgb(140, 255, 255, 255), 1f))
                                g.DrawLine(hp, card.X + 2f, card.Y + 1.3f, card.Right - 2f, card.Y + 1.3f);
                        }
                    }
                }
                else
                {
                    // 柔和外投影（叠层低透明度），把玻璃卡片从磨砂底上托起来
                    for (int i = 3; i >= 1; i--)
                    {
                        RectangleF sh = new RectangleF(card.X - i * 0.6f, card.Y + 1.5f + i * 0.9f,
                            card.Width + i * 1.2f, card.Height + i * 0.8f);
                        using (GraphicsPath sp = Round(sh, rad + i))
                        using (SolidBrush sb = new SolidBrush(Color.FromArgb(i == 3 ? 10 : (i == 2 ? 14 : 18),
                            Theme.CardShadow.R, Theme.CardShadow.G, Theme.CardShadow.B)))
                            g.FillPath(sb, sp);
                    }

                    // 玻璃面板本体：用卡片底色清掉投影内圈，保持与 Acrylic/父底一致
                    using (GraphicsPath gp = Round(card, rad))
                    {
                        using (SolidBrush bg = new SolidBrush(BackColor))
                            g.FillPath(bg, gp);
                        using (Pen bp = new Pen(Color.FromArgb(215, Theme.CardBorder), 1.15f))
                            g.DrawPath(bp, gp);
                        // 顶部玻璃反光高光
                        using (Pen hp = new Pen(Color.FromArgb(190, 255, 255, 255), 1.3f))
                        {
                            hp.StartCap = LineCap.Round; hp.EndCap = LineCap.Round;
                            g.DrawLine(hp, card.X + 16f, card.Y + 1.3f, card.Right - 16f, card.Y + 1.3f);
                        }
                    }
                }

                if (_mark && _title != null)
                {
                    if (Theme.Retro)
                    {
                        using (SolidBrush bb = new SolidBrush(Theme.Accent))
                            g.FillRectangle(bb, 20f, 16f, 4f, 17f);
                    }
                    else
                    {
                        using (GraphicsPath bar = Round(new RectangleF(20f, 17f, 4f, 16f), 2f))
                        using (LinearGradientBrush bb = new LinearGradientBrush(
                            new RectangleF(20, 17, 4, 16), Theme.AccentHover, Theme.AccentDeep, LinearGradientMode.Vertical))
                            g.FillPath(bb, bar);
                    }
                }
                base.OnPaint(e);
            }

            public string Title
            {
                get { return _title == null ? "" : _title.Text; }
                set
                {
                    if (value == null || value.Length == 0) return;
                    if (_title == null)
                    {
                        _title = new Label();
                        _title.SetBounds(_mark ? 32 : 20, 14, 380, 24);
                        _title.Font = Theme.FB(10.5f);
                        _title.ForeColor = Theme.Text;
                        _title.BackColor = Color.Transparent;
                        Controls.Add(_title);
                    }
                    _title.Text = value;
                    _title.BringToFront();
                    Invalidate();
                }
            }

            public string Caption
            {
                get { return _cap == null ? "" : _cap.Text; }
                set
                {
                    if (value == null || value.Length == 0) return;
                    if (_cap == null)
                    {
                        _cap = new Label();
                        _cap.SetBounds(Width - 380, 16, 240, 20);
                        _cap.TextAlign = ContentAlignment.MiddleRight;
                        _cap.Font = Theme.F(8.5f);
                        _cap.ForeColor = Theme.Muted;
                        _cap.BackColor = Color.Transparent;
                        _cap.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                        Controls.Add(_cap);
                    }
                    _cap.Text = value;
                    _cap.BringToFront();
                }
            }
        }

        public static CardPanel Card(Control parent, int x, int y, int w, int h, string title)
        {
            CardPanel c = new CardPanel();
            c.SetBounds(x, y, w, h);
            c.Title = title;
            if (parent != null) parent.Controls.Add(c);
            return c;
        }

        /// <summary>兼容旧写法：不指定父容器。</summary>
        public static Panel Card(int x, int y, int w, int h, string title)
        {
            return Card(null, x, y, w, h, title);
        }

        // ---------------- 按钮 ----------------
        /// <summary>
        /// 自绘圆角按钮。系统 Button 套 Region 之后，flat 边框会把上沿吃掉一截、
        /// 禁用态还会画一圈凸起阴影，看上去"上边比下边短"，所以这里自己画：
        /// 标准圆角矩形 + 可选 1px 描边 + 悬停/按下/禁用配色，形状永远对称。
        /// </summary>
        public class Chip : Control, IButtonControl
        {
            // 注意：这里刻意不继承 Button。Button 基类会在自绘之上再补一圈 1px 下沉边（客户区最上一行/最左一列），
            // 就是按钮边上那些孤零零的灰点；改成 Control 后所有像素都由 OnPaint 决定。
            private DialogResult _dlg = DialogResult.None;

            public DialogResult DialogResult { get { return _dlg; } set { _dlg = value; } }
            public void NotifyDefault(bool value) { }
            public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }

            private int _radius = -1;                 // <0 表示胶囊（半径取高度的一半）
            private bool _border = true;
            private Color _borderColor = Theme.Line;
            private Color _hover = Color.Empty;
            private Color _down = Color.Empty;
            private bool _isHover;
            private bool _isDown;

            public Chip()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);
                BackColor = Theme.Surface;
                ForeColor = Theme.Text;
                Font = Theme.F(9f);
                Cursor = Cursors.Hand;
                // 这些自绘按钮不接收焦点：一旦拿到焦点，WinForms 会在客户区边缘补画虚线焦点框，
                // 落在圆角边缘就变成一个孤零零的小黑点（看着像"脏像素"）。
                TabStop = false;
                SetStyle(ControlStyles.Selectable, false);
                MouseEnter += delegate { _isHover = true; Invalidate(); };
                MouseLeave += delegate { _isHover = false; _isDown = false; Invalidate(); };
                MouseDown += delegate { _isDown = true; Invalidate(); };
                MouseUp += delegate { _isDown = false; Invalidate(); };
                EnabledChanged += delegate { Invalidate(); };
            }

            public int Radius
            {
                get { return _radius; }
                set { _radius = value; Invalidate(); }
            }

            public bool DrawBorder
            {
                get { return _border; }
                set { _border = value; Invalidate(); }
            }

            /// <summary>保留 BackColor 原始颜色（颜色色块/预览用），复古主题不对其做灰/红按钮重映射。</summary>
            public bool RawColor { get; set; }

            private bool _selected;

            /// <summary>步进按钮（CPI 的 −/＋）：不画文字，自己画横杠或十字，皮肤跟普通按钮一致。</summary>
            public bool StepSign { get; set; }

            /// <summary>true 画十字（＋），false 只有一根横杠（−）。配合 StepSign 使用。</summary>
            public bool StepPlus { get; set; }

            /// <summary>选中态（用来当单选/开关用）：底色换成强调色，文字变白。</summary>
            public bool Selected
            {
                get { return _selected; }
                set { if (_selected != value) { _selected = value; Invalidate(); } }
            }

            public Color BorderColor
            {
                get { return _borderColor; }
                set { _borderColor = value; Invalidate(); }
            }

                        private static GraphicsPath EllipsePath(RectangleF r)            {
                GraphicsPath p = new GraphicsPath();
                p.AddEllipse(r);
                p.CloseFigure();
                return p;
            }

            public Color HoverBack { get { return _hover; } set { _hover = value; } }
            public Color DownBack { get { return _down; } set { _down = value; } }

            private int EffRadius()
            {
                if (Width <= 0 || Height <= 0) return 0;
                int r = _radius < 0 ? Theme.ControlCornerRadius : _radius;
                if (Theme.Retro) r = Math.Min(r, 3);
                return Math.Max(0, Math.Min(r, Math.Min(Width, Height) / 2));
            }

            protected override void OnParentChanged(EventArgs e)
            {
                base.OnParentChanged(e);
                if (Parent != null)
                {
                    Parent.BackColorChanged += delegate { Invalidate(); };
                    Parent.Invalidate();
                }
            }

            // 这个控件不是 Button 派生的，默认不认 BM_CLICK（0x00F5）。
            // 补上之后，外部脚本/无障碍工具发的"点击"消息也能正常触发 Click。
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x00F5) { PerformClick(); return; }
                base.WndProc(ref m);
            }

            protected override void OnClick(EventArgs e)
            {
                base.OnClick(e);
                // Control 不像 Button 那样会根据 DialogResult 自动关闭父窗体。
                // 模态输入框/确认框的确定、取消都依赖这里把结果回传给 ShowDialog。
                if (_dlg != DialogResult.None)
                {
                    Form f = FindForm();
                    if (f != null)
                    {
                        f.DialogResult = _dlg;
                        f.Close();
                    }
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                RectangleF rf = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                int r = EffRadius();

                Color under = Parent != null ? Parent.BackColor : Theme.Surface;
                using (SolidBrush ub = new SolidBrush(under)) g.FillRectangle(ub, ClientRectangle);
                if (Theme.Retro)
                {
                    PaintRetroChip(g, under);
                    return;
                }
                Color fill;
                if (!Enabled) fill = Theme.Mix(BackColor, under, 0.58);
                else if (_selected) fill = Theme.Accent;
                else if (_isDown && !_down.IsEmpty) fill = _down;
                else if (_isHover && !_hover.IsEmpty) fill = _hover;
                else fill = BackColor;

                bool primary = Enabled && !_selected && (_down.IsEmpty && _hover.IsEmpty || IsAccentLike(BackColor));
                bool lifted = Enabled && (primary || _border || _selected);
                float pressY = (_isDown && Enabled) ? 1f : 0f;
                RectangleF body = new RectangleF(rf.X, rf.Y + pressY, rf.Width, rf.Height - pressY);

                // 极简平面玻璃按钮：不再画外投影，避免圆角按钮底边两角出现脏阴影。
                using (GraphicsPath gp = Round(body, r))
                {
                    Color top = Theme.Lighten(fill, _isDown ? -0.10 : 0.10);
                    Color bot = Theme.Darken(fill, _isDown ? 0.16 : 0.06);
                    using (LinearGradientBrush lb = new LinearGradientBrush(
                        new RectangleF(body.X, body.Y, body.Width, body.Height + 1), top, bot, LinearGradientMode.Vertical))
                        g.FillPath(lb, gp);

                    Color edge = _border ? _borderColor : Color.FromArgb(70, 255, 255, 255);
                    if (!Enabled) edge = Theme.LineSoft;
                    else if (primary) edge = Theme.Darken(fill, 0.10);
                    using (Pen bp = new Pen(edge, 1f))
                        g.DrawPath(bp, gp);

                    // 顶部窄高光，让平面按钮有玻璃按键的质感
                    if (Enabled && Height >= 18)
                    {
                        using (Pen hp = new Pen(Color.FromArgb(primary ? 85 : 150, 255, 255, 255), 1f))
                        {
                            hp.StartCap = LineCap.Round; hp.EndCap = LineCap.Round;
                            g.DrawLine(hp, body.X + Math.Min(r, 8) + 2f, body.Y + 1.2f,
                                body.Right - Math.Min(r, 8) - 2f, body.Y + 1.2f);
                        }
                    }
                }

                if (StepSign)
                {
                    Color ink = Enabled ? (Theme.IsLight(fill) ? Theme.Sub : Color.White) : Theme.Muted;
                    int cx = Width / 2;
                    int cy = Height / 2 + (_isDown && Enabled ? 1 : 0);
                    const int arm = 5;
                    using (Pen sp = new Pen(ink, 1.8f))
                    {
                        sp.StartCap = LineCap.Round; sp.EndCap = LineCap.Round;
                        g.DrawLine(sp, cx - arm, cy, cx + arm, cy);
                        if (StepPlus) g.DrawLine(sp, cx, cy - arm, cx, cy + arm);
                    }
                    return;
                }

                if (Text.Length > 0)
                {
                    Color tc = !Enabled ? Theme.Muted : (_selected ? Color.White : ForeColor);
                    Rectangle tr = ClientRectangle;
                    if (_isDown && Enabled) tr.Offset(0, 1);
                    TextRenderer.DrawText(g, Text, Font, tr, tc,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                        | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                }
            }

            private static bool IsAccentLike(Color c)
            {
                return c.R > 190 && c.G < 130 && c.B < 130;
            }

            /// <summary>复古主机主题：完全沿用 V2.1.4 的 NES 像素按钮画法与米灰/红配色。</summary>
            private void PaintRetroChip(Graphics g, Color under)
            {
                bool accent = Enabled && (_selected || IsAccentLike(BackColor) || IsAccentLike(ForeColor));
                Color fill;
                if (RawColor)
                {
                    if (!Enabled) fill = Mix(BackColor, under, 0.58);
                    else if (_selected) fill = Accent;
                    else if (_isDown && !_down.IsEmpty) fill = _down;
                    else if (_isHover && !_hover.IsEmpty) fill = _hover;
                    else fill = BackColor;
                }
                else if (!Enabled)
                {
                    fill = Mix(RetroButtonFace, under, 0.58);
                }
                else if (_selected)
                {
                    fill = Accent;
                }
                else if (accent)
                {
                    fill = _isDown ? AccentDeep : (_isHover ? AccentHover : Accent);
                }
                else
                {
                    fill = _isDown ? RetroButtonDown : (_isHover ? RetroButtonHover : RetroButtonFace);
                }

                Color ink = Enabled ? RetroButtonInk : LineSoft;
                RetroPixelBox(g, new Rectangle(0, 0, Width, Height), fill, ink, _isDown && Enabled);

                if (StepSign)
                {
                    Color si = Enabled ? RetroButtonInk : LineSoft;
                    int cx = Width / 2;
                    int cy = Height / 2 + (_isDown && Enabled ? 1 : 0);
                    SmoothingMode oldMode = g.SmoothingMode;
                    g.SmoothingMode = SmoothingMode.None;
                    using (SolidBrush sb = new SolidBrush(si))
                    {
                        g.FillRectangle(sb, cx - 5, cy - 1, 11, 3);
                        if (StepPlus) g.FillRectangle(sb, cx - 1, cy - 5, 3, 11);
                    }
                    g.SmoothingMode = oldMode;
                    return;
                }

                if (Text.Length > 0)
                {
                    Color tc = !Enabled ? Muted : ((_selected || accent) ? Color.White : RetroButtonInk);
                    Rectangle tr = ClientRectangle;
                    if (_isDown && Enabled) tr.Offset(0, 1);
                    TextRenderer.DrawText(g, Text, Font, tr, tc,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                        | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                }
            }
        }


        public enum BtnKind { Primary, Ghost, Soft, Quiet, Danger }

        private static Chip MakeButton(string text, BtnKind kind, int x, int y, int w, int h)
        {
            Chip b = new Chip();
            b.Text = text;
            b.SetBounds(x, y, w, h);
            switch (kind)
            {
                case BtnKind.Primary:
                    b.BackColor = Accent;
                    b.ForeColor = Color.White;
                    b.HoverBack = AccentHover;
                    b.DownBack = AccentDeep;
                    b.DrawBorder = false;
                    break;
                case BtnKind.Soft:
                    b.BackColor = AccentSoft;
                    b.ForeColor = AccentDeep;
                    b.HoverBack = AccentEdge;
                    b.DownBack = AccentEdge;
                    b.BorderColor = AccentEdge;
                    break;
                case BtnKind.Danger:
                    b.BackColor = DangerSoft;
                    b.ForeColor = Danger;
                    b.HoverBack = Theme.Darken(DangerSoft, 0.06);
                    b.DownBack = Theme.Darken(DangerSoft, 0.06);
                    b.BorderColor = DangerSoft;
                    break;
                case BtnKind.Quiet:
                    b.BackColor = Surface;
                    b.ForeColor = Sub;
                    b.HoverBack = SurfaceAlt;
                    b.DownBack = SurfaceAlt;
                    b.DrawBorder = false;
                    break;
                default:
                    b.BackColor = Surface;
                    b.ForeColor = Theme.Text;
                    b.BorderColor = Line;
                    b.HoverBack = HoverSoft;
                    b.DownBack = HoverStrong;
                    break;
            }
            return b;
        }

        public static Chip Primary(string text, int x, int y, int w, int h)
        {
            return MakeButton(text, BtnKind.Primary, x, y, w, h);
        }

        public static Chip Ghost(string text, int x, int y, int w, int h)
        {
            return MakeButton(text, BtnKind.Ghost, x, y, w, h);
        }

        public static Chip Soft(string text, int x, int y, int w, int h)
        {
            return MakeButton(text, BtnKind.Soft, x, y, w, h);
        }

        public static Chip Quiet(string text, int x, int y, int w, int h)
        {
            return MakeButton(text, BtnKind.Quiet, x, y, w, h);
        }

        public static Chip DangerButton(string text, int x, int y, int w, int h)
        {
            return MakeButton(text, BtnKind.Danger, x, y, w, h);
        }

        /// <summary>中性磁贴（卡片里的浅色方块按钮，用于灯效选择这类等距排列）。</summary>
        public static Chip Tile(string text, int x, int y, int w, int h)
        {
            Chip b = new Chip();
            b.Text = text;
            b.SetBounds(x, y, w, h);
            b.Radius = 10;
            b.BackColor = SurfaceAlt;
            b.ForeColor = Theme.Text;
            b.HoverBack = HoverSoft;
            b.DownBack = HoverStrong;
            b.DrawBorder = false;
            return b;
        }

        /// <summary>正圆形小按钮（CPI 的 −/＋ 这类）。d 是直径。</summary>
        public static Chip Circle(string text, int x, int y, int d, float fontSize)
        {
            Chip b = new Chip();
            b.Text = text;
            b.SetBounds(x, y, d, d);
            b.Radius = d / 2;
            b.Font = F(fontSize);
            b.BackColor = SurfaceAlt;
            b.ForeColor = Theme.Text;
            b.BorderColor = Theme.Ink;
            b.HoverBack = HoverSoft;
            b.DownBack = HoverStrong;
            return b;
        }

        /// <summary>
        /// 步进按钮：圆角小方块，符号是画出来的几何线条，不是字符。
        /// 和下拉框、普通按钮同一套白/浅米底 + 1px 墨边 + 上左高光。
        /// </summary>
        public static Chip Step(bool plus, int x, int y, int d)
        {
            Chip b = new Chip();
            b.SetBounds(x, y, d, d);
            b.StepSign = true;
            b.StepPlus = plus;
            b.BackColor = SurfaceAlt;
            b.ForeColor = Theme.Text;
            b.BorderColor = Theme.Ink;
            b.HoverBack = HoverSoft;
            b.DownBack = HoverStrong;
            b.Cursor = Cursors.Hand;
            return b;
        }

        // ---------------- 勾选框 ----------------
        public static CheckBox Check(string text, int x, int y, int w)
        {
            PixelCheck c = new PixelCheck();
            c.Text = text;
            c.SetBounds(x, y, w, 24);
            c.AutoSize = false;
            c.Font = F(9f);
            c.ForeColor = Theme.Text;
            c.BackColor = Surface;
            c.Cursor = Cursors.Hand;
            return c;
        }

        /// <summary>
        /// 复古像素勾选框：16px 白底墨边小方块，勾上就是红底 + 白对勾（折线走直角，不做抗锯齿）。
        /// 系统 CheckBox 那个带 3D 边的小方框放进这套皮肤里一眼就露馅，所以整块自绘。
        /// </summary>
        public class PixelCheck : CheckBox
        {
            private const int SwitchW = 24;
            private const int SwitchH = 13;
            private bool _hot;
            private bool _down;
            private static readonly Bitmap OffImage = LoadSwitch("SwitchOff.png");
            private static readonly Bitmap OnImage = LoadSwitch("SwitchOn.png");

            private static Bitmap LoadSwitch(string resourceName)
            {
                try
                {
                    Assembly asm = Assembly.GetExecutingAssembly();
                    using (System.IO.Stream st = asm.GetManifestResourceStream(resourceName))
                    {
                        if (st == null) return null;
                        return new Bitmap(st);
                    }
                }
                catch { return null; }
            }

            public PixelCheck()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                FlatStyle = FlatStyle.Flat;
                AutoSize = false;
                Height = 24;
                Cursor = Cursors.Hand;
                MouseEnter += delegate { _hot = true; Invalidate(); };
                MouseLeave += delegate { _hot = false; _down = false; Invalidate(); };
                MouseDown += delegate { _down = true; Invalidate(); };
                MouseUp += delegate { _down = false; Invalidate(); };
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;

                Color under = Parent != null ? Parent.BackColor : BackColor;
                using (SolidBrush ub = new SolidBrush(under))
                    g.FillRectangle(ub, ClientRectangle);

                int swW = Math.Min(26, Math.Max(18, Width));
                int swH = 15;
                float bx = 0f;
                float by = (Height - swH) / 2f;
                RectangleF track = new RectangleF(bx + 0.5f, by + 0.5f, swW - 1f, swH - 1f);

                if (Theme.Retro)
                {
                    // 复古 NES 拨动开关：方角槽 + 墨线描边 + 方形白键帽。
                    using (GraphicsPath tp = Round(track, 2f))
                    {
                        using (SolidBrush tb = new SolidBrush(Checked ? Theme.Accent : Theme.SurfaceAlt))
                            g.FillPath(tb, tp);
                        using (Pen bp = new Pen(Theme.FieldBorder, 1.2f))
                            g.DrawPath(bp, tp);
                    }
                    float rkd = swH - 3f;
                    float rkx = Checked ? bx + swW - rkd - 1.5f : bx + 1.5f;
                    float rky = by + 1.5f;
                    using (SolidBrush kb = new SolidBrush(Color.White))
                        g.FillRectangle(kb, rkx, rky, rkd, rkd);
                    using (Pen kp = new Pen(Theme.FieldBorder, 1.1f))
                        g.DrawRectangle(kp, rkx, rky, rkd, rkd);
                }
                else if (Checked)
                {
                    if (_hot) { track.Inflate(0.7f, 0f); }
                    using (GraphicsPath tp = Round(track, track.Height / 2f))
                    using (LinearGradientBrush tb = new LinearGradientBrush(
                        new RectangleF(track.X, track.Y, track.Width, track.Height),
                        _hot ? Theme.AccentHover : Theme.Accent, Theme.AccentDeep, LinearGradientMode.Vertical))
                        g.FillPath(tb, tp);
                    using (Pen gp = new Pen(Color.FromArgb(120, 255, 255, 255), 1f))
                    using (GraphicsPath tp2 = Round(track, track.Height / 2f))
                        g.DrawPath(gp, tp2);
                }
                else
                {
                    using (GraphicsPath tp = Round(track, track.Height / 2f))
                    using (LinearGradientBrush tb = new LinearGradientBrush(
                        new RectangleF(track.X, track.Y, track.Width, track.Height),
                        _hot ? Theme.Lighten(Theme.SwitchOffTop, 0.06) : Theme.SwitchOffTop,
                        _hot ? Theme.Lighten(Theme.SwitchOffBot, 0.04) : Theme.SwitchOffBot,
                        LinearGradientMode.Vertical))
                        g.FillPath(tb, tp);
                }

                if (!Theme.Retro)
                {
                    float kd2 = swH - 3f;
                    float kx2 = Checked ? bx + swW - kd2 - 1.5f : bx + 1.5f;
                    float ky2 = by + 1.5f;
                    using (SolidBrush sh = new SolidBrush(Color.FromArgb(40, Theme.CardShadow)))
                        g.FillEllipse(sh, kx2 + 0.3f, ky2 + 0.9f, kd2, kd2);
                    using (SolidBrush kb = new SolidBrush(Color.White))
                        g.FillEllipse(kb, kx2, ky2, kd2, kd2);
                    using (Pen kp = new Pen(Color.FromArgb(45, Theme.CardShadow), 1f))
                        g.DrawEllipse(kp, kx2 + 0.5f, ky2 + 0.5f, kd2 - 1f, kd2 - 1f);
                }

                Rectangle tr = new Rectangle(swW + 6, 0, Math.Max(0, Width - swW - 6), Height);
                TextRenderer.DrawText(g, Text, Font, tr,
                    !Enabled ? Muted : ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            }
        }

        // ---------------- 输入框（圆角外壳 + 无边框文本框） ----------------
        public class RoundedField : Panel
        {
            public readonly TextBox Box;
            private int _cornerRadius = Theme.ControlCornerRadius;

            public int CornerRadius
            {
                get { return _cornerRadius; }
                set
                {
                    int v = Math.Max(0, value);
                    if (_cornerRadius == v) return;
                    _cornerRadius = v;
                    if (Theme.Retro) RoundControl(this, v);
                    Invalidate();
                }
            }

            public RoundedField()
            {
                BackColor = InputBg;
                SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer
                    | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                if (Theme.Retro) Theme.RoundControl(this, _cornerRadius);

                Box = new TextBox();
                Box.BorderStyle = BorderStyle.None;
                Box.Font = Theme.F(9f);
                Box.BackColor = InputBg;
                Box.ForeColor = Theme.Text;
                Controls.Add(Box);
                Box.Enter += delegate { BackColor = Surface; Invalidate(); };
                Box.Leave += delegate { BackColor = InputBg; Invalidate(); };
                Box.TextChanged += delegate { OnTextChanged(EventArgs.Empty); };
                Box.KeyDown += delegate(object s, KeyEventArgs ke) { OnKeyDown(ke); };
                Box.KeyPress += delegate(object s, KeyPressEventArgs ke) { OnKeyPress(ke); };
                Height = 30;
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                // 现代主题在 OnPaint 里先铺容器底色再画抗锯齿圆角，不能用默认方底或 Region 裁切。
                if (Theme.Retro) base.OnPaintBackground(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                bool focus = Box != null && Box.Focused;
                RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                if (!Theme.Retro)
                {
                    using (SolidBrush ub = new SolidBrush(Theme.UnderColor(this)))
                        g.FillRectangle(ub, ClientRectangle);
                }
                using (GraphicsPath gp = Round(r, _cornerRadius))
                {
                    if (!Theme.Retro)
                        using (SolidBrush fb = new SolidBrush(BackColor)) g.FillPath(fb, gp);
                    using (Pen p = new Pen(focus ? Theme.Accent : FieldBorder, focus ? 1.6f : 1.1f))
                        g.DrawPath(p, gp);
                }
            }

            public bool ReadOnly
            {
                get { return Box.ReadOnly; }
                set { Box.ReadOnly = value; }
            }

            public bool Multiline
            {
                get { return Box.Multiline; }
                set { Box.Multiline = value; Box.ScrollBars = Box.ScrollBars; DoLayout(); }
            }

            public ScrollBars ScrollBars
            {
                get { return Box.ScrollBars; }
                set { Box.ScrollBars = value; }
            }

            public HorizontalAlignment TextAlign
            {
                get { return Box.TextAlign; }
                set { Box.TextAlign = value; }
            }

            public int MaxLength
            {
                get { return Box.MaxLength; }
                set { Box.MaxLength = value; }
            }

            /// <summary>为兼容旧调用保留：边框由外壳负责。</summary>
            public BorderStyle BorderStyle { get; set; }

            public override string Text
            {
                get { return Box.Text; }
                set { Box.Text = value; }
            }

            public new event EventHandler TextChanged;
            public new event KeyEventHandler KeyDown;
            public new event KeyPressEventHandler KeyPress;

            protected override void OnTextChanged(EventArgs e)
            {
                base.OnTextChanged(e);
                if (TextChanged != null) TextChanged(this, e);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (KeyDown != null) KeyDown(this, e);
            }

            protected override void OnKeyPress(KeyPressEventArgs e)
            {
                base.OnKeyPress(e);
                if (KeyPress != null) KeyPress(this, e);
            }

            public override Font Font
            {
                get { return base.Font; }
                set
                {
                    base.Font = value;
                    if (Box != null) { Box.Font = value; DoLayout(); }
                }
            }

            public override Color ForeColor
            {
                get { return base.ForeColor; }
                set { base.ForeColor = value; if (Box != null) Box.ForeColor = value; }
            }

            public override Color BackColor
            {
                get { return base.BackColor; }
                set { base.BackColor = value; if (Box != null) Box.BackColor = value; }
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                DoLayout();
            }

            private void DoLayout()
            {
                if (Box == null) return;
                if (Box.Multiline)
                    Box.SetBounds(10, 7, Math.Max(10, Width - 20), Math.Max(10, Height - 14));
                else
                {
                    int bh = Box.PreferredHeight;
                    Box.SetBounds(11, Math.Max(0, (Height - bh) / 2), Math.Max(10, Width - 22), bh);
                }
            }

            protected override void OnClick(EventArgs e)
            {
                base.OnClick(e);
                Box.Focus();
            }
        }

        public static RoundedField Field(Control parent, int x, int y, int w, int h)
        {
            RoundedField f = new RoundedField();
            f.SetBounds(x, y, w, h);
            if (parent != null) parent.Controls.Add(f);
            return f;
        }

        /// <summary>兼容旧写法。</summary>
        public static TextBox Input(int x, int y, int w, int h)
        {
            TextBox t = new TextBox();
            t.SetBounds(x, y, w, h);
            t.BorderStyle = BorderStyle.None;
            t.BackColor = InputBg;
            t.ForeColor = Theme.Text;
            t.Font = F(9f);
            return t;
        }

        // ---------------- 数字框 ----------------
        public class NumberBox : Panel
        {
            public readonly NumericUpDown Box;
            private int _cornerRadius = Theme.ControlCornerRadius;

            public int CornerRadius
            {
                get { return _cornerRadius; }
                set
                {
                    int v = Math.Max(0, value);
                    if (_cornerRadius == v) return;
                    _cornerRadius = v;
                    if (Theme.Retro) RoundControl(this, v);
                    Invalidate();
                }
            }

            public NumberBox()
            {
                BackColor = InputBg;
                SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer
                    | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                if (Theme.Retro) Theme.RoundControl(this, _cornerRadius);
                Box = new NumericUpDown();
                Box.BorderStyle = BorderStyle.None;
                Box.Font = Theme.F(9f);
                Box.BackColor = InputBg;
                Box.ForeColor = Theme.Text;
                Box.TextAlign = HorizontalAlignment.Left;
                Box.ValueChanged += delegate
                {
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                };
                Controls.Add(Box);
                Height = 30;
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                if (Theme.Retro) base.OnPaintBackground(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                bool focus = Box != null && Box.ContainsFocus;
                RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                if (!Theme.Retro)
                {
                    using (SolidBrush ub = new SolidBrush(Theme.UnderColor(this)))
                        g.FillRectangle(ub, ClientRectangle);
                }
                using (GraphicsPath gp = Round(r, _cornerRadius))
                {
                    if (!Theme.Retro)
                        using (SolidBrush fb = new SolidBrush(BackColor)) g.FillPath(fb, gp);
                    using (Pen p = new Pen(focus ? Theme.Accent : FieldBorder, focus ? 1.6f : 1.1f))
                        g.DrawPath(p, gp);
                }
            }

            public decimal Value
            {
                get { return Box.Value; }
                set
                {
                    decimal v = value;
                    if (v < Box.Minimum) v = Box.Minimum;
                    if (v > Box.Maximum) v = Box.Maximum;
                    Box.Value = v;
                }
            }

            public decimal Minimum
            {
                get { return Box.Minimum; }
                set { Box.Minimum = value; }
            }

            public decimal Maximum
            {
                get { return Box.Maximum; }
                set { Box.Maximum = value; }
            }

            public decimal Increment
            {
                get { return Box.Increment; }
                set { Box.Increment = value; }
            }

            public event EventHandler ValueChanged;

            public override Color BackColor
            {
                get { return base.BackColor; }
                set { base.BackColor = value; if (Box != null) Box.BackColor = value; }
            }

            public override Color ForeColor
            {
                get { return base.ForeColor; }
                set { base.ForeColor = value; if (Box != null) Box.ForeColor = value; }
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                if (Box == null) return;
                Box.SetBounds(6, Math.Max(0, (Height - 20) / 2), Math.Max(20, Width - 12), 20);
            }
        }

        public static NumberBox Number(Control parent, int x, int y, int w, int h)
        {
            NumberBox n = new NumberBox();
            n.SetBounds(x, y, w, h);
            if (parent != null) parent.Controls.Add(n);
            return n;
        }

        /// <summary>兼容旧写法。</summary>
        public static NumericUpDown Number(int x, int y, int w, int h)
        {
            NumericUpDown n = new NumericUpDown();
            n.SetBounds(x, y, w, h);
            n.BorderStyle = BorderStyle.None;
            n.BackColor = InputBg;
            n.ForeColor = Theme.Text;
            n.Font = F(9f);
            return n;
        }

        // ---------------- 下拉框 ----------------
        // 原生 ComboBox 的边框和右侧箭头由系统绘制。实测接管 WM_PAINT 之后它内部的子窗口
        // 仍会把画上去的内容盖掉（文字整段消失），所以这里整块自建：
        // 白底墨边方块 + 像素三角，点开弹一个自绘列表，选中项是浅红条 + 左侧红块。
        public class PixelCombo : Control
        {
            /// <summary>用法跟 ComboBox.Items 一致：Add / AddRange / Clear / Count / [i]。</summary>
            public sealed class ItemList
            {
                private readonly List<object> _list = new List<object>();
                private readonly PixelCombo _owner;

                internal ItemList(PixelCombo owner) { _owner = owner; }

                public int Count { get { return _list.Count; } }

                public object this[int index] { get { return _list[index]; } }

                public void Add(object item)
                {
                    _list.Add(item);
                    // 跟 ComboBox 一样：第一项进来时默认选中它，但不对外发事件，
                    // 免得构造期就触发 SelectedIndexChanged 去访问还没建好的控件。
                    if (_owner._index < 0) _owner._index = 0;
                    _owner.Invalidate();
                }

                public void AddRange(System.Collections.IEnumerable items)
                {
                    foreach (object o in items) _list.Add(o);
                    if (_owner._index < 0 && _list.Count > 0) _owner._index = 0;
                    _owner.Invalidate();
                }

                public void Clear()
                {
                    _list.Clear();
                    _owner._index = -1;
                    _owner.Invalidate();
                }

                internal object At(int i) { return _list[i]; }
            }

            private readonly ItemList _items;
            private int _index = -1;
            private bool _hot;
            private ComboPopup _popup;
            private int _closedAt;
            private int _cornerRadius = Theme.ControlCornerRadius;

            public int CornerRadius
            {
                get { return _cornerRadius; }
                set { _cornerRadius = Math.Max(0, value); Invalidate(); }
            }

            public event EventHandler SelectedIndexChanged;

            public PixelCombo()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                _items = new ItemList(this);
                Font = F(9f);
                Height = 30;
                BackColor = Surface;
                ForeColor = Theme.Text;
                Cursor = Cursors.Hand;
                TabStop = false;
                MouseEnter += delegate { _hot = true; Invalidate(); };
                MouseLeave += delegate { _hot = false; Invalidate(); };
            }

            public ItemList Items { get { return _items; } }

            public int SelectedIndex
            {
                get { return _index; }
                set
                {
                    int v = value;
                    if (v < -1) v = -1;
                    if (v >= _items.Count) v = _items.Count - 1;
                    if (_index == v) return;
                    _index = v;
                    Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
            }

            public object SelectedItem
            {
                get { return _index >= 0 && _index < _items.Count ? _items.At(_index) : null; }
                set
                {
                    for (int i = 0; i < _items.Count; i++)
                    {
                        if (Equals(_items.At(i), value)) { SelectedIndex = i; return; }
                    }
                }
            }

            public string SelectedText
            {
                get
                {
                    object o = SelectedItem;
                    return o == null ? "" : o.ToString();
                }
            }

            // 老代码沿用了 ComboBox 的这两个方法，留着当空实现
            public void BeginUpdate() { }
            public void EndUpdate() { }

            protected override void OnClick(EventArgs e)
            {
                base.OnClick(e);
                DropDown();
            }

            public void DropDown()
            {
                if (!Enabled) return;
                if (_popup != null) { ClosePopup(); return; }
                if (Environment.TickCount - _closedAt < 220) return;   // 点自己关掉时别又弹一次
                if (_items.Count == 0) return;

                _popup = new ComboPopup(this);
                _popup.FormClosed += delegate
                {
                    _popup = null;
                    _closedAt = Environment.TickCount;
                    Invalidate();
                };
                _popup.ShowList();
                Invalidate();
            }

            public void ClosePopup()
            {
                if (_popup != null) _popup.Close();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;

                Color under = Parent != null ? Parent.BackColor : Surface;
                using (SolidBrush ub = new SolidBrush(under)) g.FillRectangle(ub, ClientRectangle);

                bool active = _hot || _popup != null;
                RectangleF rf = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (GraphicsPath gp = Round(rf, _cornerRadius))
                {
                    Color top = Enabled ? InputBg : SurfaceAlt;
                    Color bot = Enabled ? Theme.Mix(InputBg, SurfaceAlt, 0.55) : SurfaceAlt;
                    using (LinearGradientBrush fb = new LinearGradientBrush(
                        new RectangleF(0, 0, Width, Height + 1), top, bot, LinearGradientMode.Vertical))
                        g.FillPath(fb, gp);
                    using (Pen p = new Pen(active ? Theme.Accent : FieldBorder, active ? 1.6f : 1.1f))
                        g.DrawPath(p, gp);
                    if (active)
                        using (Pen glow = new Pen(Color.FromArgb(46, Theme.Accent), 2.4f))
                            g.DrawPath(glow, gp);
                }

                // 右侧现代细线折角箭头
                float cx = Width - 17f, cy = Height / 2f + 0.5f;
                using (Pen ap = new Pen(Enabled ? (active ? Theme.Accent : Theme.Sub) : Theme.Muted, 1.6f))
                {
                    ap.StartCap = LineCap.Round; ap.EndCap = LineCap.Round; ap.LineJoin = LineJoin.Round;
                    g.DrawLines(ap, new PointF[] {
                        new PointF(cx - 4.2f, cy - 2.2f),
                        new PointF(cx, cy + 2.1f),
                        new PointF(cx + 4.2f, cy - 2.2f)
                    });
                }

                string text = SelectedText;
                bool empty = string.IsNullOrEmpty(text);
                if (empty) text = "—";
                Rectangle tr = new Rectangle(12, 1, Math.Max(0, Width - 36), Height - 2);
                TextRenderer.DrawText(g, text, Font, tr, empty ? Muted : ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            }
        }
        /// <summary>
        /// 下拉列表本体，整块自绘（不再用 ListBox）。
        /// 这么做的原因：ListBox 的滚动条、滚动节流、重绘节奏都由系统决定，
        /// 一百多项的键表第一次滚动会明显顿一下（还要现建滚动条、重画整块），
        /// 而且它那根系统灰滚动条放在这套皮肤里也扎眼。
        /// 现在只画可见的那十来行，滚轮一次走 3 行，右侧滚动条自己画成像素风。
        /// </summary>
        internal class ComboList : Control
        {
            private const int SbW = 13;          // 滚动条宽度（够宽才抓得住滑块）

            private string[] _texts = new string[0];
            private int _itemH = 22;
            private int _top;
            private int _sel = -1;
            private int _hover = -1;
            private bool _barHot;                // 鼠标在滚动条上
            private bool _dragging;              // 正在拖滑块
            private int _dragOffset;

            public event EventHandler Chosen;
            public event EventHandler Canceled;

            public ComboList()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                Font = F(9f);
                BackColor = Surface;
                Cursor = Cursors.Hand;
                TabStop = true;
                Theme.RoundControl(this, Theme.ControlCornerRadius);
            }

            public int Count { get { return _texts.Length; } }
            public int ItemHeight { get { return _itemH; } }

            /// <summary>正在拖滚动条。外面靠它避免拖动时被"点外面就收起"的逻辑打断。</summary>
            public bool IsDragging { get { return _dragging; } }

            public int SelectedIndex
            {
                get { return _sel; }
                set { _sel = value; Invalidate(); }
            }

            public int TopIndex
            {
                get { return _top; }
                set { SetTop(value); }
            }

            private int VisibleCount
            {
                get { return Math.Max(1, (Height - 4) / _itemH); }
            }

            private int MaxTop
            {
                get { return Math.Max(0, _texts.Length - VisibleCount); }
            }

            private bool HasBar { get { return _texts.Length > VisibleCount; } }

            /// <summary>一次性把条目搬进来：先算好显示文本，绘制时不再走 ToString()。</summary>
            public void Load(PixelCombo.ItemList src)
            {
                int n = src.Count;
                _texts = new string[n];
                for (int i = 0; i < n; i++)
                {
                    object o = src[i];
                    _texts[i] = o == null ? "" : o.ToString();
                }
                _top = 0;
                _hover = -1;
                Invalidate();
            }

            public void EnsureVisible(int index)
            {
                if (index < 0) return;
                if (index < _top) SetTop(index);
                else if (index >= _top + VisibleCount) SetTop(index - VisibleCount + 1);
            }

            private void SetTop(int value)
            {
                int v = value;
                if (v < 0) v = 0;
                if (v > MaxTop) v = MaxTop;
                if (v == _top) return;
                _top = v;
                Invalidate();
            }

            private int IndexAt(int y)
            {
                int i = _top + y / _itemH;
                if (y < 0 || i < 0 || i >= _texts.Length) return -1;
                return i;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;

                using (SolidBrush b = new SolidBrush(Surface)) g.FillRectangle(b, ClientRectangle);

                int textW = Width - (HasBar ? SbW : 0);
                int vis = VisibleCount;
                for (int row = 0; row < vis; row++)
                {
                    int idx = _top + row;
                    if (idx >= _texts.Length) break;

                    RectangleF r = new RectangleF(4, 2 + row * _itemH, textW - 8, _itemH);
                    bool sel = idx == _sel;
                    bool hot = idx == _hover;

                    if (sel || hot)
                    {
                        using (GraphicsPath gp = Round(r, 7f))
                        using (SolidBrush b = new SolidBrush(sel ? AccentSoft : HoverSoft))
                            g.FillPath(b, gp);
                    }
                    if (sel)
                    {
                        using (GraphicsPath bp = Round(new RectangleF(r.X + 3, r.Y + 5, 3, r.Height - 10), 1.5f))
                        using (SolidBrush b = new SolidBrush(Accent))
                            g.FillPath(b, bp);
                    }

                    TextRenderer.DrawText(g, _texts[idx], Font,
                        new Rectangle((int)r.X + 12, (int)r.Y, Math.Max(0, (int)r.Width - 16), (int)r.Height),
                        sel ? AccentDeep : Theme.Text,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                        | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                }

                if (HasBar) DrawBar(g);
            }

            /// <summary>滑块的位置和高度。位置按「已滚过的比例」算，高度按「可见行 / 总行数」算。</summary>
            private Rectangle ThumbRect()
            {
                int vis = VisibleCount;
                int thumbH = Math.Max(24, (int)((float)Height * vis / Math.Max(1, _texts.Length)));
                if (thumbH > Height) thumbH = Height;
                int maxTop = Math.Max(1, MaxTop);
                int y = (int)((float)(Height - thumbH) * _top / maxTop);
                // 槽里左侧 1px 是墨线、右侧贴窗口边框，所以滑块取偶数宽、两边各让 2px，
                // 这样左右留白完全一样（差 1px 在这套像素风里看得出来）。
                int thumbW = SbW - 5;
                return new Rectangle(Width - SbW + 3, y + 1, thumbW, Math.Max(6, thumbH - 2));
            }

            private void DrawBar(Graphics g)
            {
                RectangleF track = new RectangleF(Width - 7, 4, 3, Height - 8);
                using (GraphicsPath tp = Round(track, 1.5f))
                using (SolidBrush b = new SolidBrush(TrackIdle))
                    g.FillPath(b, tp);

                Rectangle th = ThumbRect();
                RectangleF tf = new RectangleF(Width - 8, th.Y + 2, 5, Math.Max(10, th.Height - 4));
                using (GraphicsPath thr = Round(tf, 2.5f))
                using (SolidBrush b = new SolidBrush(_dragging ? AccentDeep : (_barHot ? AccentHover : ThumbIdle)))
                    g.FillPath(b, thr);
            }

            /// <summary>把滑块中心挪到 y 处，用于点轨道和拖动。</summary>
            private void ScrollToBarY(int y, int grabOffset)
            {
                int thumbH = ThumbRect().Height;
                int range = Math.Max(1, Height - thumbH);
                int top = y - grabOffset;
                if (top < 0) top = 0;
                if (top > range) top = range;
                SetTop((int)Math.Round((float)top / range * MaxTop));
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                if (_dragging)
                {
                    ScrollToBarY(e.Y, _dragOffset);
                    return;
                }

                bool bar = HasBar && e.X >= Width - SbW;
                if (bar != _barHot) { _barHot = bar; Invalidate(); }

                int idx = bar ? -1 : IndexAt(e.Y - 2);
                if (idx != _hover) { _hover = idx; Invalidate(); }
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                bool dirty = false;
                if (_hover != -1) { _hover = -1; dirty = true; }
                if (_barHot) { _barHot = false; dirty = true; }
                if (dirty) Invalidate();
                base.OnMouseLeave(e);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (HasBar && e.X >= Width - SbW)
                {
                    // 点在滑块上就抓着它拖；点在轨道上先跳过去，再继续拖
                    Rectangle th = ThumbRect();
                    if (th.Contains(e.Location))
                    {
                        _dragOffset = e.Y - th.Y;
                    }
                    else
                    {
                        _dragOffset = th.Height / 2;
                        ScrollToBarY(e.Y, _dragOffset);
                    }
                    _dragging = true;
                    Capture = true;
                    Invalidate();
                    return;
                }

                int idx = IndexAt(e.Y - 2);
                if (idx < 0) return;
                _sel = idx;
                Invalidate();
                if (Chosen != null) Chosen(this, EventArgs.Empty);
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                if (_dragging)
                {
                    _dragging = false;
                    Capture = false;
                    Invalidate();
                }
                base.OnMouseUp(e);
            }


            protected override void OnMouseWheel(MouseEventArgs e)
            {
                HandledMouseEventArgs he = e as HandledMouseEventArgs;
                if (he != null) he.Handled = true;

                int step = SystemInformation.MouseWheelScrollLines;
                if (step <= 0 || step > 5) step = 3;
                SetTop(_top + (e.Delta > 0 ? -step : step));
            }

            protected override bool IsInputKey(System.Windows.Forms.Keys keyData)
            {
                if (keyData == System.Windows.Forms.Keys.Up || keyData == System.Windows.Forms.Keys.Down
                    || keyData == System.Windows.Forms.Keys.Enter || keyData == System.Windows.Forms.Keys.Escape)
                    return true;
                return base.IsInputKey(keyData);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == System.Windows.Forms.Keys.Down)
                {
                    if (_sel < _texts.Length - 1) { _sel++; EnsureVisible(_sel); Invalidate(); }
                    e.Handled = true;
                }
                else if (e.KeyCode == System.Windows.Forms.Keys.Up)
                {
                    if (_sel > 0) { _sel--; EnsureVisible(_sel); Invalidate(); }
                    e.Handled = true;
                }
                else if (e.KeyCode == System.Windows.Forms.Keys.Enter)
                {
                    if (Chosen != null && _sel >= 0) Chosen(this, EventArgs.Empty);
                    e.Handled = true;
                }
                else if (e.KeyCode == System.Windows.Forms.Keys.Escape)
                {
                    if (Canceled != null) Canceled(this, EventArgs.Empty);
                    e.Handled = true;
                }
            }
        }

        /// <summary>下拉列表：墨框小米色面板 + 自绘条目（选中浅红底 + 左侧红块）。</summary>
        internal class ComboPopup : Form
        {
            private readonly PixelCombo _owner;
            private readonly ComboList _list;
            private int _shownAt;
            private Timer _watch;

            public ComboPopup(PixelCombo owner)
            {
                _owner = owner;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                BackColor = Surface;
                DoubleBuffered = true;
                Theme.RoundControl(this, 12);

                _list = new ComboList();
                _list.SetBounds(2, 2, 10, 10);
                _list.Chosen += delegate
                {
                    int i = _list.SelectedIndex;
                    if (i >= 0) _owner.SelectedIndex = i;
                    Close();
                };
                _list.Canceled += delegate { Close(); };
                Controls.Add(_list);

                // 主窗被外部程序或自身逻辑抢回前焦点时，Deactivate 会在弹出的一瞬间就来一发，
                // 那样下拉刚出来就没了。前 350ms 内的事件直接忽略，之后才当真。
                Deactivate += delegate
                {
                    if (Environment.TickCount - _shownAt > 350) Close();
                };

                // 补一条兜底：弹出期间在别处按下鼠标就收起（Deactivate 没来的时候靠它）
                _watch = new Timer();
                _watch.Interval = 90;
                _watch.Tick += delegate
                {
                    if (!Visible) return;
                    if (_list.IsDragging) return;     // 拖滚动条拖到边界外，别当成"点了别处"
                    Point m = Cursor.Position;
                    if (!Bounds.Contains(m) && Control.MouseButtons != MouseButtons.None) Close();
                };
                FormClosed += delegate { _watch.Stop(); _watch.Dispose(); };
            }

            public void ShowList()
            {
                _list.Load(_owner.Items);

                int n = _list.Count;
                // 外框 2px + 列表自身上下各 2px 内边距；少算 4px 会让最后一行被判定为需要滚动。
                int h = Math.Min(n * _list.ItemHeight + 12, 260);
                int w = Math.Max(60, _owner.Width);

                Point below = _owner.PointToScreen(new Point(0, _owner.Height - 1));
                Point above = _owner.PointToScreen(new Point(0, 0));
                Rectangle scr = Screen.FromControl(_owner).WorkingArea;

                int y = below.Y;
                if (y + h > scr.Bottom) y = Math.Max(scr.Top, above.Y - h);
                int x = below.X;
                if (x + w > scr.Right) x = scr.Right - w;

                Bounds = new Rectangle(x, y, w, h);
                _list.SetBounds(2, 2, Math.Max(10, w - 4), Math.Max(10, h - 4));

                if (_owner.SelectedIndex >= 0 && _owner.SelectedIndex < n)
                {
                    _list.SelectedIndex = _owner.SelectedIndex;
                    _list.EnsureVisible(_owner.SelectedIndex);
                }

                _shownAt = Environment.TickCount;
                Show(_owner.FindForm());
                Activate();
                _list.Focus();
                _watch.Start();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (GraphicsPath gp = Round(r, Theme.Retro ? 2f : 12f))
                using (Pen p = new Pen(FieldBorder, 1.1f))
                    e.Graphics.DrawPath(p, gp);
            }
        }

        public static PixelCombo Select(int x, int y, int w, int h)
        {
            PixelCombo c = new PixelCombo();
            c.SetBounds(x, y, w, h);
            c.BackColor = Surface;
            c.ForeColor = Theme.Text;
            c.Font = F(9f);
            return c;
        }

        // ---------------- 色块按钮 ----------------
        public class SwatchButton : Chip
        {
            public SwatchButton()
            {
                Radius = 8;
                DrawBorder = true;
                RawColor = true;
                BorderColor = Theme.Line;
                BackColor = InputBg;
                Text = "";
                TabStop = false;
                MouseEnter += delegate { BorderColor = Theme.Darken(BackColor, 0.28); };
                MouseLeave += delegate { BorderColor = Theme.Line; };
            }
        }

        // ---------------- 左侧导航 ----------------
        // 导航项也全自绘：未选中就是一段普通文字（没有描边、没有底色块），
        // 选中才画红色的圆角胶囊 + 白色粗体字，跟旧版观感一致。
        public class NavItem : Control, IButtonControl
        {
            private DialogResult _dlg = DialogResult.None;
            public DialogResult DialogResult { get { return _dlg; } set { _dlg = value; } }
            public void NotifyDefault(bool value) { }
            public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }

            private int _glyph;
            private string _base = "";
            private bool _hover;
            private bool _selected;

            // 六个导航图标全部矢量绘制，不再用字符（字符在不同字体/缩放下字形和字重都不一样，
            // 10px 的 ◐ ▷ ◈ 还带抗锯齿灰边）。统一规格：14×14 的槽、左边缘 22、垂直居中、描边 1.4px。
            public const int GlyphDevice = 0;
            public const int GlyphKeyMap = 1;
            public const int GlyphMacro = 2;
            public const int GlyphCpi = 3;
            public const int GlyphLed = 4;
            public const int GearGlyph = 5;
            public const int GlyphParam = 6;

            private const float IconX = 22f;      // 图标槽左边缘
            private const float IconBox = 14f;    // 图标槽边长
            private const float TextX = 56f;      // 文字起点：所有项共用，保证左对齐

            public bool Selected
            {
                get { return _selected; }
                set { if (_selected != value) { _selected = value; Invalidate(); } }
            }

            public int Glyph
            {
                get { return _glyph; }
                set { _glyph = value; Invalidate(); }
            }

            public override string Text
            {
                get { return _base; }
                set
                {
                    // 先写基类（基类的 setter 会拿虚拟的 Text getter 比较，顺序反了就会被判成"没变"而不发 WM_SETTEXT，
                    // 窗口文本就一直是空的，按名字找控件会失败）
                    string v = value ?? "";
                    base.Text = v;
                    _base = v;
                    Invalidate();
                }
            }

            public NavItem()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                    | ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);
                SetStyle(ControlStyles.Selectable, false);
                Cursor = Cursors.Hand;
                Font = Theme.F(9.5f);
                ForeColor = NavText;
                TabStop = false;
                MouseEnter += delegate { _hover = true; Invalidate(); };
                MouseLeave += delegate { _hover = false; Invalidate(); };
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x00F5) { PerformClick(); return; }
                base.WndProc(ref m);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                using (SolidBrush bg = new SolidBrush(NavBg)) g.FillRectangle(bg, ClientRectangle);

                if (Retro)
                {
                    // 完全按 V2.1.4：未选中是深色导航文字；选中是红底黑框 + 左侧 3px 亮红条。
                    Color retroPlate = NavBg;
                    if (_selected)
                    {
                        RetroPixelBox(g, new Rectangle(1, 1, Width - 2, Height - 2), Accent, AccentDeep, false);
                        using (SolidBrush bar = new SolidBrush(AccentHover))
                            g.FillRectangle(bar, 2, 2, 3, Height - 4);
                        retroPlate = Accent;
                    }
                    else if (_hover)
                    {
                        using (SolidBrush hb = new SolidBrush(NavHover))
                            g.FillRectangle(hb, 1, 1, Width - 2, Height - 2);
                        using (SolidBrush edge = new SolidBrush(InkOnDark))
                        {
                            g.FillRectangle(edge, 1, 1, Width - 2, 1);
                            g.FillRectangle(edge, 1, Height - 2, Width - 2, 1);
                        }
                        retroPlate = NavHover;
                    }
                    Color retroText = _selected ? Color.White : NavText;
                    TextFormatFlags retroFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                        | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
                    DrawNavIcon(g, _glyph, IconX + IconBox / 2f, Height / 2f, retroText, retroPlate);
                    TextRenderer.DrawText(g, _base, Font,
                        new Rectangle((int)TextX, 0, Math.Max(10, Width - (int)TextX - 6), Height), retroText, retroFlags);
                    return;
                }

                Color plate = NavBg;
                RectangleF pill = new RectangleF(2.5f, 2.5f, Width - 5f, Height - 5f);
                float nr = 11f;
                if (_selected)
                {
                    plate = Accent;
                    // 柔和投影
                    using (GraphicsPath sp = Round(new RectangleF(pill.X, pill.Y + 2f, pill.Width, pill.Height), nr))
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(70, 0x00, 0x00, 0x00)))
                        g.FillPath(sb, sp);
                    using (GraphicsPath gp = Round(pill, nr))
                    {
                        using (LinearGradientBrush lb = new LinearGradientBrush(pill, AccentHover, AccentDeep, LinearGradientMode.Vertical))
                            g.FillPath(lb, gp);
                        using (Pen hp = new Pen(Color.FromArgb(100, 255, 255, 255), 1f))
                            g.DrawPath(hp, gp);
                    }
                }
                else if (_hover)
                {
                    plate = NavHover;
                    using (GraphicsPath gp = Round(pill, nr))
                    {
                        using (SolidBrush b = new SolidBrush(NavHover))
                            g.FillPath(b, gp);
                        using (Pen bp = new Pen(Color.FromArgb(36, 255, 255, 255), 1f))
                            g.DrawPath(bp, gp);
                    }
                }

                Color tc = _selected ? Color.White : (_hover ? Lighten(NavText, 0.18) : NavText);
                TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;

                DrawNavIcon(g, _glyph, IconX + IconBox / 2f, Height / 2f, tc, plate);
                TextRenderer.DrawText(g, _base, Font,
                    new Rectangle((int)TextX, 0, Math.Max(10, Width - (int)TextX - 6), Height), tc, flags);
            }

            // ---------------- 导航图标（14×14，统一描边 1.4px） ----------------
            internal static void DrawNavIcon(Graphics g, int kind, float cx, float cy, Color col, Color plate)
            {
                switch (kind)
                {
                    case GlyphKeyMap: DrawKeyMap(g, cx, cy, col, plate); break;
                    case GlyphMacro: DrawPointer(g, cx, cy, col); break;
                    case GlyphCpi: DrawGauge(g, cx, cy, col, plate); break;
                    case GlyphParam: DrawSliders(g, cx, cy, col); break;
                    case GlyphLed: DrawBulb(g, cx, cy, col, plate); break;
                    case GearGlyph: DrawGear(g, cx, cy, 6.2f, col, plate); break;
                    default: DrawMouse(g, cx, cy, col, plate); break;
                }
            }

            private static Pen Stroke(Color col)
            {
                Pen p = new Pen(col, 1.4f);
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                return p;
            }

            /// <summary>按键设置：鼠标侧影 + 左下两颗侧键（表示"这颗键改成什么"）。</summary>
            private static void DrawKeyMap(Graphics g, float cx, float cy, Color c, Color plate)
            {
                // 机身：右侧圆角实心块，左边缘留出侧键的位置
                using (GraphicsPath body = Round(new RectangleF(cx - 2.6f, cy - 6.0f, 7.0f, 12.0f), 3.4f))
                using (SolidBrush b = new SolidBrush(c))
                    g.FillPath(b, body);
                // 两颗侧键：短横条
                using (SolidBrush b = new SolidBrush(c))
                {
                    g.FillRectangle(b, cx - 5.8f, cy - 3.4f, 2.6f, 1.7f);
                    g.FillRectangle(b, cx - 5.8f, cy - 0.9f, 2.6f, 1.7f);
                }
                // 滚轮槽用底色挖出来
                using (SolidBrush b = new SolidBrush(plate))
                using (GraphicsPath slot = Round(new RectangleF(cx + 0.1f, cy - 4.8f, 1.9f, 3.2f), 0.95f))
                    g.FillPath(b, slot);
            }

            /// <summary>设备：鼠标正视 —— 实心圆角机身 + 滚轮槽 + 一条按键分隔线（细描边在 14px 下会糊，实心反而干净）。</summary>
            private static void DrawMouse(Graphics g, float cx, float cy, Color c, Color plate)
            {
                using (GraphicsPath body = Round(new RectangleF(cx - 4.0f, cy - 6.2f, 8.0f, 12.4f), 3.9f))
                using (SolidBrush b = new SolidBrush(c))
                    g.FillPath(b, body);
                using (SolidBrush b = new SolidBrush(plate))
                {
                    g.FillRectangle(b, cx - 4.0f, cy - 1.9f, 8.0f, 1.5f);
                    using (GraphicsPath slot = Round(new RectangleF(cx - 1.0f, cy - 5.0f, 2.0f, 3.4f), 1.0f))
                        g.FillPath(b, slot);
                }
            }

            /// <summary>鼠标宏：指针箭头（实心），和系统光标同形。</summary>
            private static void DrawPointer(Graphics g, float cx, float cy, Color c)
            {
                PointF[] pts = {
                    new PointF(cx - 4.0f, cy - 6.2f),
                    new PointF(cx - 4.0f, cy + 3.6f),
                    new PointF(cx - 1.2f, cy + 1.2f),
                    new PointF(cx + 0.5f, cy + 5.0f),
                    new PointF(cx + 2.3f, cy + 4.2f),
                    new PointF(cx + 0.7f, cy + 0.5f),
                    new PointF(cx + 4.2f, cy + 0.2f),
                };
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddPolygon(pts);
                    // 箭头的重心偏左上，整体挪 0.3/0.7 回到视觉中心
                    System.Drawing.Drawing2D.Matrix save = g.Transform;
                    g.TranslateTransform(0.3f, 0.7f);
                    using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, gp);
                    g.Transform = save;
                }
            }

            /// <summary>CPI：扇形表盘 —— 196°~344° 的弧 + 轴心 + 斜指的表针，针尖和弧之间留缝，不然会连成一根。</summary>
            private static void DrawGauge(Graphics g, float cx, float cy, Color c, Color plate)
            {
                float r = 5.9f;
                float oy = cy + 2.4f;
                using (Pen p = new Pen(c, 2.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(p, cx - r, oy - r, r * 2f, r * 2f, 196f, 148f);
                using (Pen p = new Pen(c, 2.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(p, cx, oy, cx + 1.62f, oy - 2.10f);
                using (SolidBrush b = new SolidBrush(c))
                    g.FillEllipse(b, cx - 1.3f, oy - 1.3f, 2.6f, 2.6f);
            }

            /// <summary>鼠标参数：两条调节滑杆，区别于 CPI 的扇形仪表。</summary>
            private static void DrawSliders(Graphics g, float cx, float cy, Color c)
            {
                using (Pen line = new Pen(c, 1.35f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(line, cx - 5.4f, cy - 2.8f, cx + 5.4f, cy - 2.8f);
                    g.DrawLine(line, cx - 5.4f, cy + 3.0f, cx + 5.4f, cy + 3.0f);
                }
                using (SolidBrush b = new SolidBrush(c))
                {
                    g.FillRectangle(b, cx - 2.6f, cy - 4.6f, 3.0f, 3.6f);
                    g.FillRectangle(b, cx + 1.2f, cy + 1.2f, 3.0f, 3.6f);
                }
            }

            /// <summary>灯效：光点 + 8 道光线（太阳）。灯泡在 14px 下头大脖子细，会看成气球；光点读数更稳。</summary>
            private static void DrawBulb(Graphics g, float cx, float cy, Color c, Color plate)
            {
                using (SolidBrush b = new SolidBrush(c))
                    g.FillEllipse(b, cx - 2.9f, cy - 2.9f, 5.8f, 5.8f);
                using (Pen p = new Pen(c, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4.0;
                        float c0 = (float)Math.Cos(a), s0 = (float)Math.Sin(a);
                        g.DrawLine(p, cx + c0 * 4.2f, cy + s0 * 4.2f, cx + c0 * 6.1f, cy + s0 * 6.1f);
                    }
                }
            }

            /// <summary>8 齿齿轮：齿尖 R、齿根 0.76R、中间挖一个 0.36R 的孔（用底色补，兼容选中态的红色胶囊底）。</summary>
            internal static void DrawGear(Graphics g, float cx, float cy, float R, Color col, Color plate)
            {
                float root = R * 0.76f;
                const int teeth = 8;
                float step = 360f / teeth;
                List<PointF> pts = new List<PointF>(teeth * 5);
                for (int i = 0; i < teeth; i++)
                {
                    float a = i * step - 90f;
                    pts.Add(Pt(cx, cy, root, a - 15f));
                    pts.Add(Pt(cx, cy, R, a - 8f));
                    pts.Add(Pt(cx, cy, R, a + 8f));
                    pts.Add(Pt(cx, cy, root, a + 15f));
                    pts.Add(Pt(cx, cy, root, a + step / 2f));
                }
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddPolygon(pts.ToArray());
                    using (SolidBrush b = new SolidBrush(col)) g.FillPath(b, gp);
                }
                using (SolidBrush hole = new SolidBrush(plate))
                    g.FillEllipse(hole, cx - R * 0.36f, cy - R * 0.36f, R * 0.72f, R * 0.72f);
            }

            private static PointF Pt(float cx, float cy, float r, float deg)
            {
                double t = deg * Math.PI / 180.0;
                return new PointF(cx + (float)(Math.Cos(t) * r), cy + (float)(Math.Sin(t) * r));
            }
        }

        public static NavItem NavButton(string text, int x, int y, int w, int h)
        {
            NavItem b = new NavItem();
            b.Text = text;
            b.SetBounds(x, y, w, h);
            return b;
        }

        public static void SetNavSelected(NavItem b, bool on)
        {
            if (b == null) return;
            b.Selected = on;
            b.ForeColor = on ? Color.White : NavText;
            b.Font = on ? FB(9.5f) : F(9.5f);
            b.Invalidate();
        }

        // ---------------- 开关 ----------------
        // 设置页用的滑块开关：圆角轨道 + 白色圆钮，打开是 Accent 红，关闭是浅色轨道 + 细描边。
        // 和按钮一样全自绘（不用 CheckBox），保证圆角边缘干净、配色跟界面一致。
        public class Switch : Control
        {
            private bool _on;
            private bool _hover;

            public event EventHandler CheckedChanged;

            public bool Checked
            {
                get { return _on; }
                set
                {
                    if (_on == value) return;
                    _on = value;
                    Invalidate();
                    if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                }
            }

            public Switch()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                    | ControlStyles.SupportsTransparentBackColor
                    | ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);
                SetStyle(ControlStyles.Selectable, false);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
                TabStop = false;
                Size = new Size(48, 26);
                MouseEnter += delegate { _hover = true; Invalidate(); };
                MouseLeave += delegate { _hover = false; Invalidate(); };
            }

            public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x00F5) { PerformClick(); return; }
                base.WndProc(ref m);
            }

            protected override void OnClick(EventArgs e)
            {
                Checked = !_on;
                base.OnClick(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;

                Color under = Parent != null ? Parent.BackColor : Surface;
                using (SolidBrush ub = new SolidBrush(under)) g.FillRectangle(ub, ClientRectangle);

                int W = Width, H = Height;
                RectangleF track = new RectangleF(0.5f, 0.5f + (H - 20) / 2f, W - 1f, 19f);
                using (GraphicsPath gp = Round(track, 9.5f))
                {
                    Color top = _on ? (_hover ? AccentHover : Accent) : (_hover ? Theme.Lighten(Theme.SwitchOffTop, 0.05) : Theme.SwitchOffTop);
                    Color bot = _on ? AccentDeep : Theme.SwitchOffBot;
                    using (LinearGradientBrush lb = new LinearGradientBrush(track, top, bot, LinearGradientMode.Vertical))
                        g.FillPath(lb, gp);
                    using (Pen bp = new Pen(_on ? Color.FromArgb(80, Theme.AccentDeep) : Color.FromArgb(90, Theme.CardShadow), 1f))
                        g.DrawPath(bp, gp);
                }
                float kd = 15f;
                float kx = _on ? W - kd - 2.5f : 2.5f;
                float ky = track.Y + 2f;
                using (SolidBrush sh = new SolidBrush(Color.FromArgb(45, Theme.CardShadow)))
                    g.FillEllipse(sh, kx + 0.3f, ky + 1f, kd, kd);
                using (SolidBrush kb = new SolidBrush(Color.White))
                    g.FillEllipse(kb, kx, ky, kd, kd);
            }
        }

        // ---------------- 窗口按钮 ----------------
        // 缩小 / 关闭：底色 #D82800 的圆角矩形 + 白色符号。
        // 符号不用字形：— / ✕ 交给 TextRenderer 居中时，受字体行高和基线影响会明显偏上偏左，
        // 34px 的方块里一眼就能看出来。这里直接按控件中心用线条画，横平竖直、绝对居中。
        public class ChromeButton : Control
        {
            public bool CloseStyle;

            private bool _isHover;
            private bool _isDown;

            public ChromeButton()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                    | ControlStyles.SupportsTransparentBackColor
                    | ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);
                SetStyle(ControlStyles.Selectable, false);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
                TabStop = false;
                Size = new Size(34, 34);
                MouseEnter += delegate { _isHover = true; Invalidate(); };
                MouseLeave += delegate { _isHover = false; _isDown = false; Invalidate(); };
                MouseDown += delegate { _isDown = true; Invalidate(); };
                MouseUp += delegate { _isDown = false; Invalidate(); };
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;

                if (Theme.Retro)
                {
                    // 与 V2.1.4 的窗口按钮完全一致：米灰键面/红色符号，悬停或按下切到红底白符号。
                    Color rfill = (_isDown || _isHover) ? Accent : RetroButtonFace;
                    RetroPixelBox(g, ClientRectangle, rfill, RetroButtonInk, _isDown);
                    float rcx = Width / 2f, rcy = Height / 2f;
                    Color rsym = (_isDown || _isHover) ? Color.White : Accent;
                    if (CloseStyle)
                    {
                        using (Pen pen = new Pen(rsym, 2f))
                        {
                            pen.StartCap = LineCap.Square;
                            pen.EndCap = LineCap.Square;
                            float d = 4.5f;
                            g.DrawLine(pen, rcx - d, rcy - d, rcx + d, rcy + d);
                            g.DrawLine(pen, rcx + d, rcy - d, rcx - d, rcy + d);
                        }
                    }
                    else
                    {
                        using (SolidBrush w = new SolidBrush(rsym))
                            g.FillRectangle(w, rcx - 5.5f, rcy - 1f, 11f, 2f);
                    }
                    return;
                }

                int W = Width, H = Height;
                RectangleF rf = new RectangleF(1.5f, 1.5f + (_isDown ? 1f : 0f), W - 3f, H - 3f);
                float corner = 10f;
                Color hoverFill = CloseStyle ? Accent : HoverSoft;
                Color fill = _isDown ? (CloseStyle ? AccentDeep : HoverStrong)
                    : (_isHover ? hoverFill : InputBg);
                using (GraphicsPath gp = Round(rf, corner))
                {
                    using (LinearGradientBrush lb = new LinearGradientBrush(rf,
                        Theme.Lighten(fill, 0.08), Theme.Darken(fill, 0.04), LinearGradientMode.Vertical))
                        g.FillPath(lb, gp);
                    using (Pen bp = new Pen(_isHover && CloseStyle ? Color.FromArgb(90, Theme.AccentDeep) : FieldBorder, 1f))
                        g.DrawPath(bp, gp);
                }

                float cx = W / 2f, cy = H / 2f + (_isDown ? 1f : 0f);
                Color sym = (_isHover || _isDown) && CloseStyle ? Color.White : (_isHover ? Theme.Text : Theme.Sub);
                if (CloseStyle)
                {
                    using (Pen pen = new Pen(sym, 1.8f))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        float d = 4.4f;
                        g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d);
                        g.DrawLine(pen, cx + d, cy - d, cx - d, cy + d);
                    }
                }
                else
                {
                    using (Pen pen = new Pen(sym, 1.8f))
                    {
                        pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                        g.DrawLine(pen, cx - 5f, cy, cx + 5f, cy);
                    }
                }
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x00F5) { if (Enabled) OnClick(EventArgs.Empty); return; }
                base.WndProc(ref m);
            }
        }

        /// <summary>弹出式窗口右上角的关闭键：与主窗口关闭键共用 ChromeButton 外观，位置按 34×34 对齐卡片右缘。</summary>
        public static ChromeButton DialogCloseButton(int x, int y)
        {
            ChromeButton b = new ChromeButton();
            b.CloseStyle = true;
            b.SetBounds(x, y, 34, 34);
            b.Click += delegate(object s, EventArgs e)
            {
                Control c = s as Control;
                Form f = c == null ? null : c.FindForm();
                if (f == null) return;
                if (f.Modal) f.DialogResult = DialogResult.Cancel;
                f.Close();
            };
            return b;
        }

        // ---------------- 列表 ----------------
        /// <summary>把系统 ListBox 改成无边框自绘：圆角选中胶囊 + 左侧强调条，去系统蓝底。</summary>
        public static void ModernListBox(ListBox lb)
        {
            if (lb == null) return;
            lb.BorderStyle = BorderStyle.None;
            lb.BackColor = Surface;
            lb.ForeColor = Text;
            lb.DrawMode = DrawMode.OwnerDrawFixed;
            lb.ItemHeight = 26;
            lb.IntegralHeight = false;
            Theme.RoundControl(lb, 10);
            lb.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                using (SolidBrush bg = new SolidBrush(Surface))
                    g.FillRectangle(bg, e.Bounds);
                if (e.Index < 0 || e.Index >= lb.Items.Count) return;
                bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                RectangleF row = new RectangleF(3, e.Bounds.Y + 2, e.Bounds.Width - 6, e.Bounds.Height - 4);
                if (sel)
                {
                    using (GraphicsPath gp = Round(row, 7f))
                    using (SolidBrush sb = new SolidBrush(AccentSoft))
                        g.FillPath(sb, gp);
                    using (GraphicsPath bp = Round(new RectangleF(row.X + 2.5f, row.Y + 4.5f, 3f, row.Height - 9f), 1.5f))
                    using (SolidBrush b = new SolidBrush(Accent))
                        g.FillPath(b, bp);
                }
                object item = lb.Items[e.Index];
                string text = lb.GetItemText(item);
                // 宏对象没有重写 ToString，优先取它自己的显示名
                if (item != null && text == item.GetType().FullName)
                {
                    System.Reflection.FieldInfo fi = item.GetType().GetField("Name");
                    if (fi != null) text = Convert.ToString(fi.GetValue(item));
                }
                Rectangle tr = new Rectangle(e.Bounds.X + (sel ? 12 : 10), e.Bounds.Y,
                    Math.Max(10, e.Bounds.Width - 20), e.Bounds.Height);
                TextRenderer.DrawText(g, text ?? "", lb.Font, tr, sel ? AccentDeep : Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding
                    | TextFormatFlags.EndEllipsis);
            };
        }

        // ---------------- 表格 ----------------
        public static void Modernize(ListView lv)
        {
            lv.BorderStyle = BorderStyle.None;
            lv.OwnerDraw = true;
            lv.GridLines = false;
            lv.FullRowSelect = true;
            lv.HideSelection = false;
            lv.MultiSelect = false;
            lv.BackColor = Surface;
            lv.ForeColor = Theme.Text;
            lv.Font = F(9f);
            lv.HeaderStyle = ColumnHeaderStyle.Nonclickable;

            lv.DrawColumnHeader += delegate(object s, DrawListViewColumnHeaderEventArgs e)
            {
                using (SolidBrush b = new SolidBrush(SurfaceAlt))
                    e.Graphics.FillRectangle(b, e.Bounds);
                using (SolidBrush b2 = new SolidBrush(Sub))
                using (Font f = F(8.5f))
                using (StringFormat sf = TextFormat())
                    e.Graphics.DrawString(e.Header.Text, f, b2,
                        new RectangleF(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height), sf);
                using (Pen p = new Pen(LineSoft))
                    e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            };

            lv.DrawItem += delegate(object s, DrawListViewItemEventArgs e) { e.DrawDefault = false; };

            lv.DrawSubItem += delegate(object s, DrawListViewSubItemEventArgs e)
            {
                if (e.SubItem == null) { e.DrawDefault = true; return; }
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                bool sel = e.Item.Selected;
                using (SolidBrush b = new SolidBrush(Surface))
                    g.FillRectangle(b, e.Bounds);
                if (sel)
                {
                    RectangleF rr = new RectangleF(e.Bounds.X + 4, e.Bounds.Y + 1.5f, e.Bounds.Width - 8, e.Bounds.Height - 3);
                    using (GraphicsPath gp = Round(rr, 8f))
                    using (SolidBrush sb = new SolidBrush(AccentSoft))
                        g.FillPath(sb, gp);
                    using (SolidBrush line = new SolidBrush(Accent))
                        g.FillRectangle(line, rr.X + 2.5f, rr.Y + 6f, 3f, Math.Max(4f, rr.Height - 12f));
                }
                else if (e.ItemIndex % 2 == 1)
                {
                    using (SolidBrush b = new SolidBrush(Theme.Mix(Surface, SurfaceAlt, 0.55)))
                        g.FillRectangle(b, e.Bounds);
                }
                using (SolidBrush b2 = new SolidBrush(sel ? AccentDeep : Text))
                using (StringFormat sf = TextFormat())
                    g.DrawString(e.SubItem.Text, lv.Font, b2,
                        new RectangleF(e.Bounds.X + 14, e.Bounds.Y, e.Bounds.Width - 18, e.Bounds.Height), sf);
            };
            RoundControl(lv, 10);
        }

        private static StringFormat TextFormat()
        {
            StringFormat sf = new StringFormat();
            sf.LineAlignment = StringAlignment.Center;
            sf.Trimming = StringTrimming.EllipsisCharacter;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            return sf;
        }

        // ---------------- 指示灯色 → 屏幕色 ----------------
        public static Color LedToScreen(Color led)
        {
            return Color.FromArgb(Gamma(led.R), Gamma(led.G), Gamma(led.B));
        }

        private static int Gamma(int v)
        {
            if (v <= 0) return 0;
            double x = v > 250 ? 1.0 : v / 250.0;
            int n = (int)Math.Round(Math.Pow(x, 1.0 / 2.2) * 255.0);
            if (n < 0) return 0;
            if (n > 255) return 255;
            return n;
        }

        // ---------------- 直角容器（深色日志块，复古风） ----------------
        public class RoundPanel : Panel
        {
            public Color BorderColor = Theme.Ink;
            public int Radius = 0;

            public RoundPanel()
            {
                BorderColor = Theme.Line;
                Radius = 12;
                Theme.RoundControl(this, Radius);
            }
        }

        // ---------------- 无边框窗体：拖动 ----------------
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hWnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;
        private const int DWMWCP_DONOTROUND = 1;

        /// <summary>
        /// 拖动窗口。
        /// 以前是 ReleaseCapture + SendMessage(WM_NCLBUTTONDOWN, HTCAPTION) 交给系统去拖，于是拖到屏幕边缘会触发
        /// Aero Snap（边缘半屏吸附 / 顶到边就最大化）。这套界面是固定布局，一被拉成半屏就全挤乱了。
        /// 现在自己按鼠标位移挪窗口，系统那套吸附完全不参与，也就不会再有"拖到左边自动放大"。
        /// </summary>
        /// <summary>
        /// 弹出窗口统一收口：Win11 DWM 原生圆角是固定的 8px，弹窗内部的卡片、输入框、
        /// 下拉框、按钮也统一成 8px，避免外圆角和内圆角曲率不一致；同时给标题、卡片和空白区
        /// 加上自绘拖动（按钮/输入框/下拉列表保持原有点击行为）。
        /// </summary>
        public static void EnableDialogInteraction(Form f)
        {
            if (f == null) return;
            DragWindow(f);
            ApplyDialogChrome(f, DialogCornerRadius);
        }

        private static void ApplyDialogChrome(Control parent, int radius)
        {
            if (parent == null) return;
            foreach (Control c in parent.Controls)
            {
                if (c == null) continue;
                CardPanel card = c as CardPanel;
                RoundedField field = c as RoundedField;
                NumberBox number = c as NumberBox;
                PixelCombo combo = c as PixelCombo;
                Chip chip = c as Chip;
                if (card != null)
                {
                    card.CornerRadius = radius;
                    DragWindow(card);
                }
                else if (field != null)
                {
                    field.CornerRadius = radius;
                }
                else if (number != null)
                {
                    number.CornerRadius = radius;
                }
                else if (combo != null)
                {
                    combo.CornerRadius = radius;
                }
                else if (chip != null)
                {
                    // 0 是颜色调色板方块，保留直角；其余按钮/关闭键与窗口同曲率。
                    if (!chip.StepSign && chip.Radius != 0) chip.Radius = radius;
                }
                else if (c is Label || c is Panel)
                {
                    if (!(c is RoundedField) && !(c is NumberBox))
                        DragWindow(c);
                }
                ApplyDialogChrome(c, radius);
            }
        }

        public static void DragWindow(Control c)
        {
            Point grab = Point.Empty;
            Point origin = Point.Empty;
            bool dragging = false;
            MouseEventHandler move = null;
            MouseEventHandler up = null;

            c.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                Form f = c.FindForm();
                if (f == null) return;

                grab = Cursor.Position;
                origin = f.Location;
                dragging = true;

                move = delegate
                {
                    if (!dragging) return;
                    Point p = Cursor.Position;
                    int nx = origin.X + (p.X - grab.X);
                    int ny = origin.Y + (p.Y - grab.Y);
                    // 拖到屏幕边缘时留一部分在屏幕里，别整扇窗被拖没了
                    Rectangle wa = Screen.FromPoint(p).WorkingArea;
                    int minX = wa.Left - (f.Width - 260);
                    int maxX = wa.Right - 260;
                    int minY = wa.Top;
                    int maxY = wa.Bottom - 60;
                    if (nx < minX) nx = minX;
                    if (nx > maxX) nx = maxX;
                    if (ny < minY) ny = minY;
                    if (ny > maxY) ny = maxY;
                    f.Location = new Point(nx, ny);
                };
                up = delegate
                {
                    dragging = false;
                    c.MouseMove -= move;
                    c.MouseUp -= up;
                    c.Capture = false;
                };
                c.MouseMove += move;
                c.MouseUp += up;
                c.Capture = true;
            };
        }

        public static void ApplyRoundRegion(Form f, int radius)
        {
            if (f.Width <= 0 || f.Height <= 0) return;
            using (GraphicsPath p = Round(new RectangleF(0, 0, f.Width, f.Height), radius))
                f.Region = new Region(p);
        }

        /// <summary>
        /// 把整个窗口做成圆角：Win11 走 DWM 原生圆角（有抗锯齿，边缘干净）；
        /// 老系统退回到 Region 裁切（边缘会有台阶，但至少是圆的）。
        /// 设 M42_ROUND=region 可强制用 Region 对比效果。
        /// </summary>
        /// <summary>把系统标题栏染成深色（Win11 22H2+），让独立小窗跟主界面同一套配色。</summary>
        public static void SetTitleColors(Form f, Color caption, Color text)
        {
            try
            {
                if (Environment.OSVersion.Version.Build < 22000) return;
                int c = ColorTranslator.ToWin32(caption);
                DwmSetWindowAttribute(f.Handle, 35, ref c, 4);   // DWMWA_CAPTION_COLOR
                int t = ColorTranslator.ToWin32(text);
                DwmSetWindowAttribute(f.Handle, 36, ref t, 4);   // DWMWA_TEXT_COLOR
            }
            catch { }
        }

        /// <summary>
        /// 弹窗的"卡片外面那圈"：纯白底 + 1px #DAD5C6 描边。桌面弹窗背后就是同样是浅色的卡片，
        /// 两者同色会糊成一片，所以弹窗要比卡片更白一档，并且描一圈边把边界说清楚。
        /// </summary>
        public static void PopupChrome(Form f, int radius)
        {
            f.BackColor = Bg;
            Glass.Enable(f);
            f.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                RectangleF r = new RectangleF(0.5f, 0.5f, f.ClientSize.Width - 1f, f.ClientSize.Height - 1f);
                using (GraphicsPath gp = Round(r, Math.Max(Theme.WindowCornerRadius, radius)))
                using (Pen p = new Pen(Color.FromArgb(200, CardBorder), 1.2f))
                    e.Graphics.DrawPath(p, gp);
            };
        }

        public static void RoundWindow(Form f)
        {
            // 现代圆角窗体：Win11 直接启用 DWM 原生圆角（带回抗锯齿与系统阴影），
            // 旧系统才退回 16px Region 圆角。
            // 注意不能依赖 Environment.OSVersion：未声明 Win10/11 manifest 的 .NET Framework
            // 程序会固定返回 6.x，导致明明在 Win11 上也错走 Region 分支；这里直接以 DWM 调用返回值判断。
            EventHandler apply = delegate
            {
                if (f == null || f.IsDisposed) return;
                bool rounded = false;
                if (f.IsHandleCreated)
                {
                    try
                    {
                        int pref = Theme.Retro ? DWMWCP_DONOTROUND : DWMWCP_ROUND;
                        if (DwmSetWindowAttribute(f.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, 4) == 0)
                        {
                            rounded = true;
                            // 旧 Region 会盖掉 DWM 原生圆角或直角设置，成功走 DWM 时清除它。
                            if (f.Region != null) f.Region = null;
                            SetWindowRgn(f.Handle, IntPtr.Zero, true);
                        }
                        int noBorder = unchecked((int)0xFFFFFFFE);
                        DwmSetWindowAttribute(f.Handle, 34, ref noBorder, 4);
                    }
                    catch { }
                }
                if (!rounded && !Theme.Retro && f.Width > 0 && f.Height > 0)
                {
                    try { ApplyRoundRegion(f, Theme.WindowCornerRadius); } catch { }
                }
            };
            f.HandleCreated += apply;
            f.Load += apply;
            f.Shown += apply;
            if (f.IsHandleCreated) apply(null, EventArgs.Empty);
        }
    }
}













