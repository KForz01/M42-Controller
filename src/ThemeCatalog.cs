using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace M42Tool
{
    /// <summary>一套完整的界面主题参数（调色板 + 圆角/复古风格标志 + Acrylic 罩染色）。</summary>
    public sealed class ThemePreset
    {
        public string Id;
        public string Name;
        public string Desc;

        public Color Bg;
        public Color Surface;
        public Color SurfaceAlt;
        public Color Line;
        public Color LineSoft;
        public Color Text;
        public Color Sub;
        public Color Muted;

        public Color Accent;
        public Color AccentDeep;
        public Color AccentHover;
        public Color AccentSoft;
        public Color AccentEdge;

        public Color Teal;
        public Color TealSoft;
        public Color Ok;
        public Color Warn;
        public Color Danger;
        public Color DangerSoft;

        public Color NavBg;
        public Color NavHover;
        public Color NavText;
        public Color NavDim;

        public Color LogBg;
        public Color LogText;

        public Color Ink;
        public Color InkOnDark;

        public Color InputBg;
        public Color HoverSoft;
        public Color HoverStrong;
        public Color FieldBorder;
        public Color CardBorder;
        public Color CardShadow;
        public Color BrandText;
        public Color NavLine;
        public Color NavEdge;
        public Color NavStatusBg;
        public Color NavStatusBorder;
        public Color SwitchOffTop;
        public Color SwitchOffBot;
        public Color ThumbIdle;
        public Color TrackIdle;
        public Color WireColor;
        public Color GlassTint;

        public int GlassAlpha;
        public bool Retro;
        public int CardCornerRadius;
        public int ControlCornerRadius;
        public int DialogCornerRadius;
        public int WindowCornerRadius;

        /// <summary>WCA_ACCENT_POLICY 需要 0xAABBGGRR 顺序的渐变颜色。</summary>
        public int AcrylicGradient
        {
            get
            {
                int a = Math.Max(0, Math.Min(255, GlassAlpha));
                return (a << 24) | (GlassTint.B << 16) | (GlassTint.G << 8) | GlassTint.R;
            }
        }
    }

    public static class ThemeCatalog
    {
        private static Color C(int rgb)
        {
            return Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }

        private static Color C(int a, int rgb)
        {
            return Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }

        public static readonly ThemePreset[] All = Build();

        public static ThemePreset Default
        {
            get { return All[0]; }
        }

        public static ThemePreset Find(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                string key = id.Trim().ToLowerInvariant();
                for (int i = 0; i < All.Length; i++)
                {
                    if (All[i].Id == key) return All[i];
                }
            }
            return Default;
        }

        private static ThemePreset[] Build()
        {
            List<ThemePreset> list = new List<ThemePreset>();

            // 1. 冷雾白：V2.3.0/2.3.1 的默认现代圆角玻璃风。
            list.Add(new ThemePreset
            {
                Id = "frost", Name = "冷雾白", Desc = "清透冷白 · 珊瑚红",
                Bg = C(0xE8EEF6), Surface = C(0xF7FAFD), SurfaceAlt = C(0xECF2F9),
                Line = C(0xCBD7E6), LineSoft = C(0xE1E9F2),
                Text = C(0x172033), Sub = C(0x546278), Muted = C(0x8A98AC),
                Accent = C(0xE9453D), AccentDeep = C(0xC22E36), AccentHover = C(0xFF5C4E),
                AccentSoft = C(0xFDE8EA), AccentEdge = C(0xF7C8CD),
                Teal = C(0x3370E6), TealSoft = C(0xE4EEFF),
                Ok = C(0x189E6E), Warn = C(0xD99216), Danger = C(0xC82E36), DangerSoft = C(0xFCE8EA),
                NavBg = C(0x151D2E), NavHover = C(0x263147), NavText = C(0xC5D0E2), NavDim = C(0x7A88A3),
                LogBg = C(0x0F1625), LogText = C(0xD2DDEE),
                Ink = C(0xBBC9DB), InkOnDark = C(0x33415B),
                InputBg = C(0xFFFFFF), HoverSoft = C(0xECF3FB), HoverStrong = C(0xDFE8F4),
                FieldBorder = C(0xC5D2E2), CardBorder = C(0xC7D5E7), CardShadow = C(0x1A2B48),
                BrandText = C(0xFF6B5E), NavLine = C(0x2A364D), NavEdge = C(0x303E58),
                NavStatusBg = C(0x1D273B), NavStatusBorder = C(0x344460),
                SwitchOffTop = C(0xDAE3F0), SwitchOffBot = C(0xCDD9EA),
                ThumbIdle = C(0xA8B8CC), TrackIdle = C(0xD9E3F0), WireColor = C(0x7D8EAA),
                GlassTint = C(0xEBF2FA), GlassAlpha = 0x52,
                Retro = false, CardCornerRadius = 16, ControlCornerRadius = 10,
                DialogCornerRadius = 8, WindowCornerRadius = 8
            });

            // 2. 复古 NES：沿用早期 V2.1.x 的米白纸张、墨黑描边、任天堂红与直角像素按钮。
            list.Add(new ThemePreset
            {
                Id = "nes", Name = "复古主机", Desc = "米白纸张 · 红黑像素",
                Bg = C(0xDDD7C5), Surface = C(0xFBFAF5), SurfaceAlt = C(0xE4DECF),
                Line = C(0x6B6252), LineSoft = C(0xD4CDBB),
                Text = C(0x232327), Sub = C(0x5C564A), Muted = C(0x8A8172),
                Accent = C(0xD82800), AccentDeep = C(0xA81C00), AccentHover = C(0xF04020),
                AccentSoft = C(0xF4E3DC), AccentEdge = C(0xD82800),
                Teal = C(0x3A6EA5), TealSoft = C(0xE3E7EE),
                Ok = C(0x2E7D32), Warn = C(0xB26A00), Danger = C(0xC82800), DangerSoft = C(0xF4D8D4),
                NavBg = C(0x17171B), NavHover = C(0x2C2A30), NavText = C(0xD5CFC0), NavDim = C(0x8A8172),
                LogBg = C(0x17171B), LogText = C(0xE4DECF),
                Ink = C(0x231F20), InkOnDark = C(0x3B3734),
                InputBg = C(0xFFFDF5), HoverSoft = C(0xEEE8DA), HoverStrong = C(0xE0D9C8),
                FieldBorder = C(0x231F20), CardBorder = C(0x231F20), CardShadow = C(0x231F20),
                BrandText = C(0xF04A32), NavLine = C(0x3A3835), NavEdge = C(0x3A3835),
                NavStatusBg = C(0x222228), NavStatusBorder = C(0x4B463F),
                SwitchOffTop = C(0xD8D1BF), SwitchOffBot = C(0xC7BFAE),
                ThumbIdle = C(0x70695C), TrackIdle = C(0xD2CCBB), WireColor = C(0x6B6252),
                GlassTint = C(0xE6DCC7), GlassAlpha = 0x42,
                Retro = true, CardCornerRadius = 4, ControlCornerRadius = 3,
                DialogCornerRadius = 0, WindowCornerRadius = 0
            });

            // 3. 薄荷青
            list.Add(new ThemePreset
            {
                Id = "mint", Name = "薄荷青", Desc = "清新薄荷 · 翠绿强调",
                Bg = C(0xDDF1E8), Surface = C(0xF7FCFA), SurfaceAlt = C(0xE6F5EF),
                Line = C(0xB9DCCD), LineSoft = C(0xD7ECE3),
                Text = C(0x142A24), Sub = C(0x47645B), Muted = C(0x819B92),
                Accent = C(0x17A673), AccentDeep = C(0x0C7D55), AccentHover = C(0x2FC28C),
                AccentSoft = C(0xE0F6EC), AccentEdge = C(0xBBEBD8),
                Teal = C(0x0E8796), TealSoft = C(0xDCF1F3),
                Ok = C(0x128A58), Warn = C(0xC58A12), Danger = C(0xC63A3A), DangerSoft = C(0xFBE5E5),
                NavBg = C(0x0F2822), NavHover = C(0x1D4037), NavText = C(0xC8E2D8), NavDim = C(0x71958A),
                LogBg = C(0x0B1E19), LogText = C(0xCFE7DE),
                Ink = C(0x9FC9B8), InkOnDark = C(0x2A574A),
                InputBg = C(0xFFFFFF), HoverSoft = C(0xE4F4EC), HoverStrong = C(0xD4EBE1),
                FieldBorder = C(0xB1D3C5), CardBorder = C(0xB5D9CA), CardShadow = C(0x163C31),
                BrandText = C(0x49E0AE), NavLine = C(0x21463B), NavEdge = C(0x2B584A),
                NavStatusBg = C(0x15362E), NavStatusBorder = C(0x2C5749),
                SwitchOffTop = C(0xD2E8DF), SwitchOffBot = C(0xC1DCD1),
                ThumbIdle = C(0x8CB4A6), TrackIdle = C(0xCBE5DA), WireColor = C(0x668E81),
                GlassTint = C(0xDDF2EA), GlassAlpha = 0x55,
                Retro = false, CardCornerRadius = 16, ControlCornerRadius = 10,
                DialogCornerRadius = 8, WindowCornerRadius = 8
            });

            // 4. 樱雾粉
            list.Add(new ThemePreset
            {
                Id = "sakura", Name = "樱雾粉", Desc = "柔和樱粉 · 莓红强调",
                Bg = C(0xF3E3EB), Surface = C(0xFEF9FB), SurfaceAlt = C(0xF7E9F0),
                Line = C(0xE6C2D3), LineSoft = C(0xF0DCE6),
                Text = C(0x331B28), Sub = C(0x6F4C5C), Muted = C(0xA58594),
                Accent = C(0xD84A78), AccentDeep = C(0xAE2F5B), AccentHover = C(0xF0638D),
                AccentSoft = C(0xFCE3EC), AccentEdge = C(0xF4BDD0),
                Teal = C(0x8B5FD1), TealSoft = C(0xEDE4FA),
                Ok = C(0x1E8F6B), Warn = C(0xC9871A), Danger = C(0xC93A54), DangerSoft = C(0xFBE2E7),
                NavBg = C(0x2B1622), NavHover = C(0x442535), NavText = C(0xE8D1DB), NavDim = C(0xA37E8F),
                LogBg = C(0x1F0F18), LogText = C(0xEDD8E2),
                Ink = C(0xD9B2C4), InkOnDark = C(0x5A3046),
                InputBg = C(0xFFFFFF), HoverSoft = C(0xF5E6EE), HoverStrong = C(0xEAD4E0),
                FieldBorder = C(0xDCB6C8), CardBorder = C(0xE2BCCE), CardShadow = C(0x4A2236),
                BrandText = C(0xFF8AA9), NavLine = C(0x4A2839), NavEdge = C(0x5B3346),
                NavStatusBg = C(0x3A1E2C), NavStatusBorder = C(0x5B3346),
                SwitchOffTop = C(0xEBD7E2), SwitchOffBot = C(0xDCC3D1),
                ThumbIdle = C(0xB58DA0), TrackIdle = C(0xE8D3DF), WireColor = C(0x947080),
                GlassTint = C(0xF5E6EE), GlassAlpha = 0x50,
                Retro = false, CardCornerRadius = 16, ControlCornerRadius = 10,
                DialogCornerRadius = 8, WindowCornerRadius = 8
            });

            // 5. 海盐蓝
            list.Add(new ThemePreset
            {
                Id = "ocean", Name = "海盐蓝", Desc = "海盐浅蓝 · 钴蓝强调",
                Bg = C(0xDCE9F5), Surface = C(0xF8FBFF), SurfaceAlt = C(0xE5EFF9),
                Line = C(0xB3CCE3), LineSoft = C(0xD3E2F1),
                Text = C(0x13233A), Sub = C(0x49617F), Muted = C(0x8599B2),
                Accent = C(0x2563EB), AccentDeep = C(0x1746B8), AccentHover = C(0x447CFF),
                AccentSoft = C(0xE1EBFF), AccentEdge = C(0xB9CEFF),
                Teal = C(0x0E8FA8), TealSoft = C(0xDDF3F8),
                Ok = C(0x158C6B), Warn = C(0xCC8C1A), Danger = C(0xC93646), DangerSoft = C(0xFAE3E6),
                NavBg = C(0x0F1C30), NavHover = C(0x1C3250), NavText = C(0xC9D8EC), NavDim = C(0x7690AE),
                LogBg = C(0x0B1524), LogText = C(0xD3E1F2),
                Ink = C(0x9AB8D8), InkOnDark = C(0x294565),
                InputBg = C(0xFFFFFF), HoverSoft = C(0xE4EEF9), HoverStrong = C(0xD4E4F4),
                FieldBorder = C(0xADC8E1), CardBorder = C(0xAFCBE5), CardShadow = C(0x143058),
                BrandText = C(0x6FB7FF), NavLine = C(0x243C5C), NavEdge = C(0x2E4B70),
                NavStatusBg = C(0x152A45), NavStatusBorder = C(0x304C6E),
                SwitchOffTop = C(0xD5E4F2), SwitchOffBot = C(0xC4D7E9),
                ThumbIdle = C(0x88A6C4), TrackIdle = C(0xCFE0F0), WireColor = C(0x6F89A6),
                GlassTint = C(0xDCEAF8), GlassAlpha = 0x55,
                Retro = false, CardCornerRadius = 16, ControlCornerRadius = 10,
                DialogCornerRadius = 8, WindowCornerRadius = 8
            });

            // 6. 暖阳琥珀
            list.Add(new ThemePreset
            {
                Id = "amber", Name = "暖阳琥珀", Desc = "暖阳浅杏 · 琥珀橙",
                Bg = C(0xF5E9D6), Surface = C(0xFFFBF5), SurfaceAlt = C(0xF7EDDD),
                Line = C(0xE2C7A4), LineSoft = C(0xF0DFCA),
                Text = C(0x342517), Sub = C(0x765A3D), Muted = C(0xA58B6F),
                Accent = C(0xD9771C), AccentDeep = C(0xAE5910), AccentHover = C(0xF08E3A),
                AccentSoft = C(0xFCEBD8), AccentEdge = C(0xF2CE9F),
                Teal = C(0x3E7FA0), TealSoft = C(0xE0EFF5),
                Ok = C(0x278A57), Warn = C(0xC58A12), Danger = C(0xC44B30), DangerSoft = C(0xFAE4DC),
                NavBg = C(0x2A1F14), NavHover = C(0x443322), NavText = C(0xE8D7C2), NavDim = C(0xA88E75),
                LogBg = C(0x1F160D), LogText = C(0xEBD9C4),
                Ink = C(0xD6B995), InkOnDark = C(0x5A4530),
                InputBg = C(0xFFFFFF), HoverSoft = C(0xF5EBDD), HoverStrong = C(0xEADBC8),
                FieldBorder = C(0xD8B994), CardBorder = C(0xDCC19F), CardShadow = C(0x4A3520),
                BrandText = C(0xFFA860), NavLine = C(0x473524), NavEdge = C(0x57432F),
                NavStatusBg = C(0x38291B), NavStatusBorder = C(0x57432F),
                SwitchOffTop = C(0xEEDFCB), SwitchOffBot = C(0xE0CDB6),
                ThumbIdle = C(0xB59B7D), TrackIdle = C(0xEBDAC5), WireColor = C(0x937B60),
                GlassTint = C(0xF5EADB), GlassAlpha = 0x52,
                Retro = false, CardCornerRadius = 16, ControlCornerRadius = 10,
                DialogCornerRadius = 8, WindowCornerRadius = 8
            });

            return list.ToArray();
        }
    }

    public static partial class Theme
    {
        public static ThemePreset Current;

        static Theme()
        {
            if (Current == null) Current = ThemeCatalog.Default;
        }

        public static void ApplyTheme(string id)
        {
            Current = ThemeCatalog.Find(id);
        }

        public static Color Bg { get { return Current.Bg; } }
        public static Color Surface { get { return Current.Surface; } }
        public static Color SurfaceAlt { get { return Current.SurfaceAlt; } }
        public static Color Line { get { return Current.Line; } }
        public static Color LineSoft { get { return Current.LineSoft; } }
        public static Color Text { get { return Current.Text; } }
        public static Color Sub { get { return Current.Sub; } }
        public static Color Muted { get { return Current.Muted; } }

        public static Color Accent { get { return Current.Accent; } }
        public static Color AccentDeep { get { return Current.AccentDeep; } }
        public static Color AccentHover { get { return Current.AccentHover; } }
        public static Color AccentSoft { get { return Current.AccentSoft; } }
        public static Color AccentEdge { get { return Current.AccentEdge; } }

        public static Color Teal { get { return Current.Teal; } }
        public static Color TealSoft { get { return Current.TealSoft; } }
        public static Color Ok { get { return Current.Ok; } }
        public static Color Warn { get { return Current.Warn; } }
        public static Color Danger { get { return Current.Danger; } }
        public static Color DangerSoft { get { return Current.DangerSoft; } }

        public static Color NavBg { get { return Current.NavBg; } }
        public static Color NavHover { get { return Current.NavHover; } }
        public static Color NavText { get { return Current.NavText; } }
        public static Color NavDim { get { return Current.NavDim; } }

        public static Color LogBg { get { return Current.LogBg; } }
        public static Color LogText { get { return Current.LogText; } }

        public static Color Ink { get { return Current.Ink; } }
        public static Color InkOnDark { get { return Current.InkOnDark; } }

        public static Color InputBg { get { return Current.InputBg; } }
        public static Color HoverSoft { get { return Current.HoverSoft; } }
        public static Color HoverStrong { get { return Current.HoverStrong; } }
        public static Color FieldBorder { get { return Current.FieldBorder; } }
        public static Color CardBorder { get { return Current.CardBorder; } }
        public static Color CardShadow { get { return Current.CardShadow; } }
        public static Color BrandText { get { return Current.BrandText; } }
        public static Color NavLine { get { return Current.NavLine; } }
        public static Color NavEdge { get { return Current.NavEdge; } }
        public static Color NavStatusBg { get { return Current.NavStatusBg; } }
        public static Color NavStatusBorder { get { return Current.NavStatusBorder; } }
        public static Color SwitchOffTop { get { return Current.SwitchOffTop; } }
        public static Color SwitchOffBot { get { return Current.SwitchOffBot; } }
        public static Color ThumbIdle { get { return Current.ThumbIdle; } }
        public static Color TrackIdle { get { return Current.TrackIdle; } }
        public static Color WireColor { get { return Current.WireColor; } }

        public static Color CardBg { get { return Current.Surface; } }
        public static Color NavSelBg { get { return Current.AccentSoft; } }

        public static bool Retro { get { return Current.Retro; } }
        public static int CardCornerRadius { get { return Current.CardCornerRadius; } }
        public static int ControlCornerRadius { get { return Current.ControlCornerRadius; } }
        public static int DialogCornerRadius { get { return Current.DialogCornerRadius; } }
        public static int WindowCornerRadius { get { return Current.WindowCornerRadius; } }
        public static int AcrylicGradient { get { return Current.AcrylicGradient; } }
        public static string CurrentThemeId { get { return Current.Id; } }
    }

    /// <summary>设置页里的主题预览卡片：点一下立即切换整套主题。</summary>
    public sealed class ThemeTile : Control
    {
        private readonly ThemePreset _preset;
        private bool _selected;
        private bool _hover;

        public ThemePreset Preset { get { return _preset; } }

        public bool Selected
        {
            get { return _selected; }
            set { if (_selected != value) { _selected = value; Invalidate(); } }
        }

        public ThemeTile(ThemePreset preset)
        {
            _preset = preset;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Cursor = Cursors.Hand;
            TabStop = false;
            Font = Theme.F(8.5f);
            MouseEnter += delegate { _hover = true; Invalidate(); };
            MouseLeave += delegate { _hover = false; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            RectangleF bounds = new RectangleF(1.2f, 1.2f, Width - 2.4f, Height - 2.4f);
            float outerR = _preset.Retro ? 4f : 12f;
            Color body = _preset.Surface;
            if (_hover && !_selected) body = Theme.Mix(_preset.Surface, _preset.AccentSoft, 0.35);

            using (GraphicsPath bp = Theme.Round(bounds, outerR))
            using (SolidBrush bb = new SolidBrush(body))
                g.FillPath(bb, bp);

            // 上半部分是主题的微缩界面预览：背景、卡片、强调色一次看全。
            RectangleF prev = new RectangleF(9f, 9f, Width - 18f, 44f);
            using (GraphicsPath pp = Theme.Round(prev, _preset.Retro ? 2f : 7f))
            using (SolidBrush pb = new SolidBrush(_preset.Bg))
                g.FillPath(pb, pp);

            RectangleF mini = new RectangleF(prev.X + 7f, prev.Y + 8f, prev.Width - 14f, prev.Height - 16f);
            using (GraphicsPath mp = Theme.Round(mini, _preset.Retro ? 1f : 4f))
            {
                using (SolidBrush mb = new SolidBrush(_preset.Surface))
                    g.FillPath(mb, mp);
                using (Pen mpn = new Pen(Color.FromArgb(205, _preset.CardBorder), 1f))
                    g.DrawPath(mpn, mp);
            }
            using (SolidBrush ab = new SolidBrush(_preset.Accent))
                g.FillRectangle(ab, mini.X + 5f, mini.Y + 5f, 22f, 5f);
            using (SolidBrush lb = new SolidBrush(_preset.Sub))
            {
                g.FillRectangle(lb, mini.X + 32f, mini.Y + 6f, Math.Max(8f, mini.Width - 42f), 3f);
                g.FillRectangle(lb, mini.X + 5f, mini.Y + 14f, Math.Max(12f, mini.Width - 26f), 3f);
            }
            using (SolidBrush nb = new SolidBrush(_preset.NavBg))
                g.FillRectangle(nb, prev.X + 1f, prev.Y + 1f, 4f, prev.Height - 2f);

            // 名称与说明
            using (Font nf = new Font(Theme.FamilyName, 9.3f, FontStyle.Bold, GraphicsUnit.Point))
                TextRenderer.DrawText(g, _preset.Name, nf,
                    new Rectangle(10, 57, Width - 20, 20), _preset.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            using (Font df = new Font(Theme.FamilyName, 7.3f, FontStyle.Regular, GraphicsUnit.Point))
                TextRenderer.DrawText(g, _preset.Desc, df,
                    new Rectangle(10, 77, Width - 20, 16), _preset.Sub,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            Color border = _selected ? _preset.Accent : (_hover ? Theme.Mix(_preset.Line, _preset.Accent, 0.45) : _preset.Line);
            using (GraphicsPath bp = Theme.Round(bounds, outerR))
            using (Pen bpPen = new Pen(border, _selected ? 2.2f : 1.1f))
                g.DrawPath(bpPen, bp);

            if (_selected)
            {
                float cx = Width - 17f, cy = 17f;
                using (SolidBrush cb = new SolidBrush(_preset.Accent))
                    g.FillEllipse(cb, cx - 8f, cy - 8f, 16f, 16f);
                using (Pen tp = new Pen(Color.White, 1.8f))
                {
                    tp.StartCap = LineCap.Round; tp.EndCap = LineCap.Round; tp.LineJoin = LineJoin.Round;
                    g.DrawLines(tp, new PointF[] {
                        new PointF(cx - 3.6f, cy + 0.2f),
                        new PointF(cx - 1.0f, cy + 2.8f),
                        new PointF(cx + 4.0f, cy - 2.8f)
                    });
                }
            }
        }
    }
}