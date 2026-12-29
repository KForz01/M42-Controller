using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace M42Tool
{
    /// <summary>
    /// 系统实时 Acrylic + WinForms 色键底板。
    ///
    /// V2.3.4 起不再截屏模拟磨砂：
    /// - 顶层窗口通过未公开但稳定的 SetWindowCompositionAttribute 打开 DWM Acrylic；
    /// - 页面/卡片等大块底板使用与窗口 TransparencyKey 相同的米色，DWM 合成时抠除，
    ///   Acrylic 因而能透过这些独立 WinForms 子 HWND 显示，并随后方窗口实时变化；
    /// - 列表、输入框、按钮、鼠标示意图等信息密集控件继续保留实色表面。
    ///
    /// 色键是二值透明，不能给单个卡片做 70% alpha；卡片与页面使用同一 Acrylic 层，
    /// 靠原有 1px 描边和控件本身的白色输入区维持层次。
    /// </summary>
    internal static class Glass
    {
        // 与 Theme.Bg 完全一致（跟随当前主题）。文字抗锯齿边缘会自然向这个颜色混合，
        // 即使色键只抠除精确像素，也不会出现明显毛边。
        private static Color KeyColor
        {
            get { return Theme.Bg; }
        }

        private const int WcaAccentPolicy = 19;
        private const int AccentEnabledAcrylicBlurBehind = 4;

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public int AccentState;
            public int AccentFlags;
            public int GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public IntPtr SizeOfData;
        }

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        public static void Enable(Form form)
        {
            if (form == null || form.IsDisposed) return;

            form.BackColor = KeyColor;
            form.TransparencyKey = KeyColor;

            form.HandleCreated -= FormHandleCreated;
            form.HandleCreated += FormHandleCreated;
            form.Load -= FormLoad;
            form.Load += FormLoad;
            form.Shown -= FormShown;
            form.Shown += FormShown;

            if (form.IsHandleCreated)
            {
                ApplyAcrylic(form);
                ApplyGlassTree(form);
            }

            try { Theme.RoundWindow(form); } catch { }
            form.Paint -= GlassPaintBorder;
            form.Paint += GlassPaintBorder;
        }

        private static void GlassPaintBorder(object sender, PaintEventArgs e)
        {
            Form form = sender as Form;
            if (form == null || form.IsDisposed || form.ClientSize.Width < 8 || form.ClientSize.Height < 8) return;
            Graphics g = e.Graphics;
            System.Drawing.Drawing2D.SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            float w = form.ClientSize.Width, h = form.ClientSize.Height;
            float rad = Theme.WindowCornerRadius;
            using (System.Drawing.Drawing2D.GraphicsPath gp = Theme.Round(new RectangleF(0.8f, 0.8f, w - 1.6f, h - 1.6f), rad))
            using (Pen p = new Pen(Color.FromArgb(Theme.Retro ? 120 : 150, Theme.Lighten(Theme.Bg, Theme.Retro ? 0.55 : 0.9)), 1.4f))
                g.DrawPath(p, gp);
            using (System.Drawing.Drawing2D.GraphicsPath gp2 = Theme.Round(new RectangleF(1.6f, 1.6f, w - 3.2f, h - 3.2f), Math.Max(0f, rad - 1f)))
            using (Pen p2 = new Pen(Color.FromArgb(Theme.Retro ? 95 : 90, Theme.Line), 1f))
                g.DrawPath(p2, gp2);
            g.SmoothingMode = old;
        }

        public static void UseGlassSurface(Control control)
        {
            if (control == null || control.IsDisposed) return;
            MakeGlassSurface(control);
        }

        /// <summary>
        /// 旧版本在托盘恢复前重新采样桌面；实时 Acrylic 由 DWM 维护，这里只需确保
        /// 窗口句柄重新显示后效果仍在。
        /// </summary>
        public static void Refresh(Form form)
        {
            if (form == null || form.IsDisposed) return;
            if (form.IsHandleCreated) ApplyAcrylic(form);
        }

        private static void FormHandleCreated(object sender, EventArgs e)
        {
            Form form = sender as Form;
            if (form == null) return;
            ApplyAcrylic(form);
        }

        private static void FormLoad(object sender, EventArgs e)
        {
            Form form = sender as Form;
            if (form == null) return;
            ApplyAcrylic(form);
            ApplyGlassTree(form);
        }

        private static void FormShown(object sender, EventArgs e)
        {
            Form form = sender as Form;
            if (form == null || form.IsDisposed) return;

            // 部分弹窗在 Enable 之后才继续加控件；Shown 后再补扫一次。
            try
            {
                form.BeginInvoke((MethodInvoker)delegate
                {
                    if (form.IsDisposed) return;
                    ApplyGlassTree(form);
                    ApplyAcrylic(form);
                });
            }
            catch (InvalidOperationException) { }
        }

        private static void ApplyAcrylic(Form form)
        {
            if (form == null || form.IsDisposed || !form.IsHandleCreated) return;

            try
            {
                AccentPolicy accent = new AccentPolicy();
                accent.AccentState = AccentEnabledAcrylicBlurBehind;
                accent.AccentFlags = 2;
                accent.GradientColor = Theme.AcrylicGradient;
                accent.AnimationId = 0;

                int size = Marshal.SizeOf(accent);
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(accent, ptr, false);

                    WindowCompositionAttributeData data = new WindowCompositionAttributeData();
                    data.Attribute = WcaAccentPolicy;
                    data.Data = ptr;
                    data.SizeOfData = (IntPtr)size;

                    SetWindowCompositionAttribute(form.Handle, ref data);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch
            {
                // 旧系统或特殊远程会话不支持该未公开接口时，保留色键底板。
                // 不影响 HID、按键和刷写等核心功能。
            }
        }

        private static void ApplyGlassTree(Control parent)
        {
            if (parent == null || parent.IsDisposed) return;

            foreach (Control c in parent.Controls)
            {
                if (c == null || c.IsDisposed) continue;

                MakeGlassSurface(c);
                ApplyGlassTree(c);
            }
        }

        private static void MakeGlassSurface(Control c)
        {
            // 只接管大块容器和静态文字标签。按钮、输入框、列表、滑条、开关等
            // 自绘控件继承自 Control 或使用 SurfaceAlt/White，不会被这里误透明化。
            bool supported = c is Panel || c is Label;
            if (!supported) return;

            if (c.BackColor == Theme.Bg || c.BackColor == Theme.Surface)
                c.BackColor = KeyColor;

            c.BackColorChanged -= SurfaceBackColorChanged;
            c.BackColorChanged += SurfaceBackColorChanged;
        }

        private static void SurfaceBackColorChanged(object sender, EventArgs e)
        {
            Control c = sender as Control;
            if (c == null || c.IsDisposed) return;

            // 某些悬停/选中逻辑会把背景重置为旧的 Bg/Surface；重新色键化。
            // 重置为 SurfaceAlt、AccentSoft 等交互态颜色时保留实色反馈。
            if (c.BackColor == Theme.Bg || c.BackColor == Theme.Surface)
                c.BackColor = KeyColor;
        }
    }
}
