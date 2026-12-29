using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace M42Tool
{
    /// <summary>
    /// 与主窗口同一套 NES 像素语言的模态对话框。
    /// 不使用系统 MessageBox：系统对话框的标题栏、字体、按钮和主界面反差太大。
    /// </summary>
    public class PixelDialog : Form
    {
        private const int DialogWidth = 430;
        private readonly Theme.RoundedField _input;
        private string _inputValue;

        internal PixelDialog(string title, string message, MessageBoxButtons buttons,
            MessageBoxIcon icon, string initialInput)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            Text = title ?? "M42 Controller";
            ClientSize = new Size(DialogWidth, 180);
            BackColor = Theme.Bg;
            Glass.Enable(this);
            Font = Theme.F(9f);
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            DoubleBuffered = true;

            Label titleLabel = new Label();
            titleLabel.Text = title ?? "M42 Controller";
            titleLabel.SetBounds(18, 13, 330, 22);
            titleLabel.Font = Theme.FB(10.5f);
            titleLabel.ForeColor = Theme.Text;
            titleLabel.BackColor = Color.Transparent;
            Controls.Add(titleLabel);

            Controls.Add(Theme.DialogCloseButton(DialogWidth - 50, 7));

            Theme.CardPanel card = Theme.Card(null, 16, 44, DialogWidth - 32, 90, "");
            card.ShowMark = false;
            Controls.Add(card);

            int textX = 20;
            int textWidth = card.Width - 40;
            if (icon != MessageBoxIcon.None)
            {
                IconBadge badge = new IconBadge(icon);
                badge.SetBounds(20, 18, 34, 34);
                card.Controls.Add(badge);
                textX = 68;
                textWidth = card.Width - textX - 20;
            }

            Size textSize = TextRenderer.MeasureText(message ?? "", Theme.F(9.5f),
                new Size(textWidth, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding);
            int textHeight = textSize.Height + 2;
            if (icon != MessageBoxIcon.None) textHeight = Math.Max(34, textHeight);

            Label body = new Label();
            body.Text = message ?? "";
            body.SetBounds(textX, 18, textWidth, textHeight);
            body.Font = Theme.F(9.5f);
            body.ForeColor = Theme.Text;
            body.BackColor = Color.Transparent;
            card.Controls.Add(body);

            int cardHeight = 18 + textHeight + 18;
            int inputY = 0;
            if (initialInput != null)
            {
                inputY = 18 + textHeight + 14;
                _input = Theme.Field(card, 20, inputY, card.Width - 40, 30);
                _input.Text = initialInput;
                _input.Box.SelectAll();
                cardHeight = inputY + 30 + 18;
            }
            card.Height = cardHeight;

            int buttonY = 44 + cardHeight + 14;
            ClientSize = new Size(DialogWidth, buttonY + 32 + 16);

            DialogResult[] results = ButtonResults(buttons);
            string[] labels = ButtonLabels(buttons);
            int buttonWidth = buttons == MessageBoxButtons.YesNoCancel ? 82 : 88;
            int gap = 10;
            int totalWidth = results.Length * buttonWidth + (results.Length - 1) * gap;
            int x = DialogWidth - 16 - totalWidth;

            for (int i = 0; i < results.Length; i++)
            {
                bool primary = i == 0;
                Theme.Chip b = primary
                    ? Theme.Primary(labels[i], x, buttonY, buttonWidth, 30)
                    : Theme.Ghost(labels[i], x, buttonY, buttonWidth, 30);
                b.DialogResult = results[i];
                Controls.Add(b);
                x += buttonWidth + gap;

                if (i == 0) AcceptButton = b;
                if (results[i] == DialogResult.Cancel || results[i] == DialogResult.No)
                    CancelButton = b;
            }

            if (_input != null)
            {
                _input.Box.Focus();
                AcceptButton = FindPrimaryButton();
            }
            Theme.EnableDialogInteraction(this);
        }

        private Theme.Chip FindPrimaryButton()
        {
            foreach (Control c in Controls)
            {
                Theme.Chip chip = c as Theme.Chip;
                if (chip != null && chip.DialogResult == DialogResult.OK) return chip;
                if (chip != null && chip.DialogResult == DialogResult.Yes) return chip;
            }
            return null;
        }

        private static string[] ButtonLabels(MessageBoxButtons buttons)
        {
            switch (buttons)
            {
                case MessageBoxButtons.OKCancel: return new[] { "确定", "取消" };
                case MessageBoxButtons.YesNo: return new[] { "是", "否" };
                case MessageBoxButtons.YesNoCancel: return new[] { "是", "否", "取消" };
                default: return new[] { "确定" };
            }
        }

        private static DialogResult[] ButtonResults(MessageBoxButtons buttons)
        {
            switch (buttons)
            {
                case MessageBoxButtons.OKCancel: return new[] { DialogResult.OK, DialogResult.Cancel };
                case MessageBoxButtons.YesNo: return new[] { DialogResult.Yes, DialogResult.No };
                case MessageBoxButtons.YesNoCancel: return new[] { DialogResult.Yes, DialogResult.No, DialogResult.Cancel };
                default: return new[] { DialogResult.OK };
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (DialogResult == DialogResult.OK && _input != null)
                _inputValue = _input.Text.Trim();
            else if (DialogResult == DialogResult.Yes && _input != null)
                _inputValue = _input.Text.Trim();
        }

        public static DialogResult Show(IWin32Window owner, string text)
        {
            return Show(owner, text, "M42 Controller", MessageBoxButtons.OK, MessageBoxIcon.None);
        }

        public static DialogResult Show(IWin32Window owner, string text, string caption)
        {
            return Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.None);
        }

        public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons)
        {
            return Show(owner, text, caption, buttons, MessageBoxIcon.None);
        }

        public static DialogResult Show(IWin32Window owner, string text, string caption,
            MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            using (PixelDialog dlg = new PixelDialog(caption, text, buttons, icon, null))
            {
                return owner == null ? dlg.ShowDialog() : dlg.ShowDialog(owner);
            }
        }

        public static string Prompt(IWin32Window owner, string title, string label, string initial)
        {
            using (PixelDialog dlg = new PixelDialog(title, label, MessageBoxButtons.OKCancel,
                MessageBoxIcon.None, initial ?? ""))
            {
                DialogResult r = owner == null ? dlg.ShowDialog() : dlg.ShowDialog(owner);
                if (r != DialogResult.OK && r != DialogResult.Yes) return null;
                return dlg._inputValue ?? "";
            }
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private void EnableDrag(Control c)
        {
            c.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                ReleaseCapture();
                SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            };
        }

        private sealed class IconBadge : Control
        {
            private readonly MessageBoxIcon _icon;

            public IconBadge(MessageBoxIcon icon)
            {
                _icon = icon;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                Color fill = Theme.Accent;
                string glyph = "!";
                if (_icon == MessageBoxIcon.Error || _icon == MessageBoxIcon.Stop)
                {
                    fill = Theme.Danger;
                    glyph = "×";
                }
                else if (_icon == MessageBoxIcon.Warning)
                {
                    fill = Theme.Warn;
                    glyph = "!";
                }
                else if (_icon == MessageBoxIcon.Question)
                {
                    fill = Theme.Teal;
                    glyph = "?";
                }
                else if (_icon == MessageBoxIcon.Information)
                {
                    fill = Theme.Teal;
                    glyph = "i";
                }

                Theme.PixelBox(g, ClientRectangle, fill, Theme.Ink, false, Theme.DialogCornerRadius);
                using (Font f = Theme.FB(15f))
                {
                    TextRenderer.DrawText(g, glyph, f, ClientRectangle, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                        | TextFormatFlags.NoPadding);
                }
            }
        }
    }

    /// <summary>右键菜单也使用米色底、墨边和红色悬停块。</summary>
    public class PixelMenuRenderer : ToolStripProfessionalRenderer
    {
        public static void Style(ContextMenuStrip menu)
        {
            if (menu == null) return;
            menu.Renderer = new PixelMenuRenderer();
            menu.BackColor = Theme.Surface;
            menu.ForeColor = Theme.Text;
            menu.Font = Theme.F(9f);
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = false;
            menu.Padding = new Padding(5);
            menu.Margin = Padding.Empty;
            foreach (ToolStripItem item in menu.Items)
            {
                item.Padding = new Padding(10, 6, 14, 6);
                item.Margin = new Padding(1, 1, 1, 1);
            }
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Theme.Surface))
                e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Rectangle r = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            using (Pen p = new Pen(Theme.Ink))
                e.Graphics.DrawRectangle(p, r);
            using (Pen p = new Pen(Theme.Lighten(Theme.Surface, 0.7f)))
            {
                e.Graphics.DrawLine(p, 2, 2, e.ToolStrip.Width - 3, 2);
                e.Graphics.DrawLine(p, 2, 2, 2, e.ToolStrip.Height - 3);
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            ToolStripMenuItem item = e.Item as ToolStripMenuItem;
            if (item == null) return;
            Graphics g = e.Graphics;
            Rectangle r = new Rectangle(2, 0, item.Width - 4, item.Height - 1);
            bool active = item.Enabled && (item.Selected || item.Pressed);
            Color fill = active ? Theme.Accent : Theme.Surface;
            using (SolidBrush b = new SolidBrush(fill))
                g.FillRectangle(b, r);
            if (active)
            {
                using (Pen p = new Pen(Theme.AccentDeep))
                    g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (e.Item.Selected || e.Item.Pressed)
                e.TextColor = Color.White;
            else if (!e.Item.Enabled)
                e.TextColor = Theme.Muted;
            else
                e.TextColor = Theme.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen p = new Pen(Theme.Line))
                e.Graphics.DrawLine(p, 8, y, e.Item.Width - 8, y);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = (e.Item.Selected || e.Item.Pressed) ? Color.White : Theme.Text;
            base.OnRenderArrow(e);
        }
    }

    /// <summary>
    /// 简单的 NES 风文件选择器。只覆盖本程序用到的备份/导入/导出场景，
    /// 避免系统文件对话框突然切换成另一套视觉。
    /// </summary>
    public class PixelFileDialog : Form
    {
        private readonly bool _save;
        private readonly string[] _extensions;
        private readonly string _defaultExt;
        private readonly ListBox _list;
        private readonly Theme.RoundedField _name;
        private readonly Label _dirLabel;
        private string _dir;
        private bool _suppressNameEvent;

        public string FileName { get; private set; }
        public string[] FileNames { get; private set; }

        internal PixelFileDialog(bool save, string title, string filter, string initialName)
        {
            _save = save;
            _extensions = ParseExtensions(filter);
            _defaultExt = FirstExtension(filter);
            _dir = AppDomain.CurrentDomain.BaseDirectory;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(620, 448);
            BackColor = Theme.Bg;
            Glass.Enable(this);
            Font = Theme.F(9f);
            ShowInTaskbar = false;
            DoubleBuffered = true;
            Text = title;

            Label titleLabel = new Label();
            titleLabel.Text = title;
            titleLabel.SetBounds(18, 13, 420, 22);
            titleLabel.Font = Theme.FB(10.5f);
            titleLabel.ForeColor = Theme.Text;
            titleLabel.BackColor = Color.Transparent;
            Controls.Add(titleLabel);

            Controls.Add(Theme.DialogCloseButton(570, 7));

            _dirLabel = new Label();
            _dirLabel.SetBounds(18, 48, 470, 20);
            _dirLabel.ForeColor = Theme.Sub;
            _dirLabel.BackColor = Color.Transparent;
            _dirLabel.Font = Theme.F(8.5f);
            Controls.Add(_dirLabel);

            Theme.Chip up = Theme.Ghost("上一级", 500, 42, 104, 28);
            up.Click += delegate { GoUp(); };
            Controls.Add(up);

            Theme.CardPanel listCard = Theme.Card(null, 16, 76, 588, 286, "");
            listCard.ShowMark = false;
            Controls.Add(listCard);

            _list = new ListBox();
            _list.SetBounds(14, 14, 560, 258);
            _list.BorderStyle = BorderStyle.None;
            _list.BackColor = Theme.Surface;
            _list.ForeColor = Theme.Text;
            _list.Font = Theme.F(9f);
            _list.IntegralHeight = false;
            _list.ItemHeight = 22;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.SelectionMode = _save ? SelectionMode.One : SelectionMode.MultiExtended;
            _list.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color bg = selected ? Theme.Accent : Theme.Surface;
                Color fg = selected ? Color.White : Theme.Text;
                using (SolidBrush b = new SolidBrush(bg))
                    e.Graphics.FillRectangle(b, e.Bounds);
                FileEntry en = _list.Items[e.Index] as FileEntry;
                string text = en != null ? en.Display : Convert.ToString(_list.Items[e.Index]);
                TextRenderer.DrawText(e.Graphics, text, Theme.F(9f),
                    new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height),
                    fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };
            _list.DoubleClick += delegate { ActivateSelected(); };
            _list.SelectedIndexChanged += delegate
            {
                if (_suppressNameEvent || _save) return;
                FileEntry en = _list.SelectedItem as FileEntry;
                if (en != null && !en.IsDirectory) SetName(Path.GetFileName(en.FullPath));
            };
            listCard.Controls.Add(_list);

            Label nameLabel = Theme.FieldLabel("文件名", 18, 382, 56);
            Controls.Add(nameLabel);

            _name = Theme.Field(this, 76, 374, 342, 30);
            _name.Text = initialName ?? "";

            Theme.Chip ok = Theme.Primary(_save ? "保存" : "打开", 430, 374, 82, 30);
            ok.Click += delegate { Confirm(); };
            Controls.Add(ok);
            AcceptButton = ok;

            Theme.Chip cancel = Theme.Ghost("取消", 520, 374, 84, 30);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);
            CancelButton = cancel;

            Label hint = Theme.Hint(_save
                ? "可输入完整文件名；已存在文件时会再次确认覆盖。"
                : "可按住 Ctrl 多选宏文件；双击文件夹进入。", 18, 414, 588);
            Controls.Add(hint);

            Reload();
            Theme.EnableDialogInteraction(this);
        }

        public static string Open(IWin32Window owner, string title, string filter)
        {
            using (PixelFileDialog dlg = new PixelFileDialog(false, title, filter, ""))
            {
                DialogResult r = owner == null ? dlg.ShowDialog() : dlg.ShowDialog(owner);
                return r == DialogResult.OK ? dlg.FileName : null;
            }
        }

        public static string[] OpenMultiple(IWin32Window owner, string title, string filter)
        {
            using (PixelFileDialog dlg = new PixelFileDialog(false, title, filter, ""))
            {
                DialogResult r = owner == null ? dlg.ShowDialog() : dlg.ShowDialog(owner);
                return r == DialogResult.OK ? dlg.FileNames : null;
            }
        }

        public static string Save(IWin32Window owner, string title, string filter, string initialName)
        {
            using (PixelFileDialog dlg = new PixelFileDialog(true, title, filter, initialName))
            {
                DialogResult r = owner == null ? dlg.ShowDialog() : dlg.ShowDialog(owner);
                return r == DialogResult.OK ? dlg.FileName : null;
            }
        }

        private void EnableDrag(Control c)
        {
            c.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                ReleaseCapture();
                SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            };
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private static string[] ParseExtensions(string filter)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrEmpty(filter)) return new[] { "*" };
            string[] parts = filter.Split('|');
            for (int i = 1; i < parts.Length; i += 2)
            {
                string[] patterns = parts[i].Split(';');
                foreach (string p in patterns)
                {
                    string q = p.Trim();
                    if (q.Length == 0 || q == "*.*" || q == "*") continue;
                    if (q.StartsWith("*.", StringComparison.OrdinalIgnoreCase)) q = q.Substring(1);
                    if (!q.StartsWith(".", StringComparison.Ordinal)) q = "." + q;
                    if (!result.Contains(q)) result.Add(q.ToLowerInvariant());
                }
            }
            if (result.Count == 0) result.Add("*");
            return result.ToArray();
        }

        private static string FirstExtension(string filter)
        {
            string[] exts = ParseExtensions(filter);
            return exts.Length > 0 && exts[0] != "*" ? exts[0] : "";
        }

        private void SetName(string value)
        {
            _suppressNameEvent = true;
            try { _name.Text = value; }
            finally { _suppressNameEvent = false; }
        }

        private void GoUp()
        {
            try
            {
                DirectoryInfo di = Directory.GetParent(_dir);
                if (di != null) _dir = di.FullName;
                Reload();
            }
            catch (Exception ex)
            {
                PixelDialog.Show(this, ex.Message, "无法进入目录");
            }
        }

        private void Reload()
        {
            _dirLabel.Text = _dir;
            _list.BeginUpdate();
            _list.Items.Clear();
            try
            {
                if (Directory.GetParent(_dir) != null)
                    _list.Items.Add(new FileEntry { FullPath = "..", IsDirectory = true, Display = "[ .. ]" });

                List<FileEntry> dirs = new List<FileEntry>();
                foreach (string d in Directory.GetDirectories(_dir))
                {
                    dirs.Add(new FileEntry { FullPath = d, IsDirectory = true, Display = "[ " + Path.GetFileName(d) + " ]" });
                }
                dirs.Sort(delegate(FileEntry a, FileEntry b) { return string.Compare(a.Display, b.Display, StringComparison.OrdinalIgnoreCase); });

                List<FileEntry> files = new List<FileEntry>();
                foreach (string f in Directory.GetFiles(_dir))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    bool match = _extensions.Length == 0 || Array.IndexOf(_extensions, "*") >= 0
                        || Array.IndexOf(_extensions, ext) >= 0;
                    if (!match) continue;
                    files.Add(new FileEntry { FullPath = f, IsDirectory = false, Display = Path.GetFileName(f) });
                }
                files.Sort(delegate(FileEntry a, FileEntry b) { return string.Compare(a.Display, b.Display, StringComparison.OrdinalIgnoreCase); });

                foreach (FileEntry en in dirs) _list.Items.Add(en);
                foreach (FileEntry en in files) _list.Items.Add(en);
                if (_list.Items.Count > 0) _list.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                PixelDialog.Show(this, ex.Message, "无法读取目录");
            }
            finally { _list.EndUpdate(); }
        }

        private void ActivateSelected()
        {
            FileEntry en = _list.SelectedItem as FileEntry;
            if (en == null) return;
            if (en.IsDirectory)
            {
                if (en.FullPath == "..") GoUp();
                else { _dir = en.FullPath; Reload(); }
            }
            else if (!_save)
            {
                Confirm();
            }
        }

        private void Confirm()
        {
            try
            {
                if (_save) ConfirmSave();
                else ConfirmOpen();
            }
            catch (Exception ex)
            {
                PixelDialog.Show(this, ex.Message, "文件选择失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ConfirmOpen()
        {
            List<string> result = new List<string>();
            foreach (object o in _list.SelectedItems)
            {
                FileEntry en = o as FileEntry;
                if (en != null && !en.IsDirectory && File.Exists(en.FullPath))
                    result.Add(en.FullPath);
            }

            string typed = (_name.Text ?? "").Trim().Trim('"');
            if (result.Count == 0 && typed.Length > 0)
            {
                string path = Path.IsPathRooted(typed) ? typed : Path.Combine(_dir, typed);
                if (Directory.Exists(path)) { _dir = path; Reload(); return; }
                if (File.Exists(path)) result.Add(path);
            }

            if (result.Count == 0)
            {
                PixelDialog.Show(this, "请选择一个或多个文件。", "打开文件");
                return;
            }

            FileNames = result.ToArray();
            FileName = result[0];
            DialogResult = DialogResult.OK;
            Close();
        }

        private void ConfirmSave()
        {
            string typed = (_name.Text ?? "").Trim().Trim('"');
            if (typed.Length == 0)
            {
                PixelDialog.Show(this, "请输入文件名。", "保存文件");
                return;
            }

            string path = Path.IsPathRooted(typed) ? typed : Path.Combine(_dir, typed);
            if (Directory.Exists(path))
            {
                _dir = path;
                Reload();
                return;
            }

            if (string.IsNullOrEmpty(Path.GetExtension(path)) && !string.IsNullOrEmpty(_defaultExt))
                path += _defaultExt;

            if (File.Exists(path) && PixelDialog.Show(this,
                "文件已存在：\n" + path + "\n\n确定覆盖？", "覆盖确认",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
                return;

            FileName = path;
            DialogResult = DialogResult.OK;
            Close();
        }

        private sealed class FileEntry
        {
            public string FullPath;
            public bool IsDirectory;
            public string Display;
            public override string ToString() { return Display; }
        }
    }

    /// <summary>灯效颜色选择：常用色块 + HEX 输入，避免系统颜色对话框风格跳脱。</summary>
    public class PixelColorDialog : Form
    {
        private static readonly int[] Palette = new int[]
        {
            0x17171B, 0x3A3A44, 0x6B6B76, 0x9C988C, 0xD3CEC0, 0xEFEBE0, 0xFBFAF5, 0xFFFFFF,
            0x7A0F00, 0xA81C00, 0xD82800, 0xF03000, 0xFF5A36, 0xFF8A3D, 0xFFC24B, 0xFFE08A,
            0x5C3A00, 0x8A5A00, 0xC88A00, 0xF2B51D, 0x7A8C1E, 0x4C9A2A, 0x0E9A3C, 0x55D66B,
            0x0B4F3A, 0x127A5B, 0x16A085, 0x4FD6C2, 0x123A7A, 0x1F5FD0, 0x2C4BC8, 0x6EA8FF,
            0x3B1E7A, 0x6A2CC8, 0x9B59D0, 0xD39BFF, 0x7A1F4D, 0xB02060, 0xE84D8A, 0xFF9EC4
        };

        private readonly Theme.RoundedField _hex;
        private readonly PreviewBox _preview;
        private Color _color;

        internal PixelColorDialog(Color initial)
        {
            _color = initial;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            Text = "选择灯效颜色";
            ClientSize = new Size(372, 360);
            BackColor = Theme.Bg;
            Glass.Enable(this);
            Font = Theme.F(9f);
            ShowInTaskbar = false;
            DoubleBuffered = true;

            Label title = new Label();
            title.Text = "选择灯效颜色";
            title.SetBounds(18, 13, 260, 22);
            title.Font = Theme.FB(10.5f);
            title.ForeColor = Theme.Text;
            title.BackColor = Color.Transparent;
            Controls.Add(title);

            Controls.Add(Theme.DialogCloseButton(322, 7));

            Theme.CardPanel card = Theme.Card(null, 16, 44, 340, 256, "");
            card.ShowMark = false;
            Controls.Add(card);

            int size = 30;
            int gap = 8;
            int startX = 20;
            int startY = 18;
            for (int i = 0; i < Palette.Length; i++)
            {
                int row = i / 8;
                int col = i % 8;
                int rgb = Palette[i];
                Color c = Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
                Theme.Chip swatch = Theme.Ghost("", startX + col * (size + gap), startY + row * (size + gap), size, size);
                swatch.Radius = 0;
                swatch.RawColor = true;
                swatch.BackColor = c;
                swatch.HoverBack = c;
                swatch.DownBack = Theme.Darken(c, 0.12);
                swatch.Click += delegate { SetColor(c, true); };
                card.Controls.Add(swatch);
            }

            Label hexLabel = Theme.FieldLabel("HEX", 20, 216, 34);
            card.Controls.Add(hexLabel);
            _hex = Theme.Field(card, 58, 210, 120, 30);
            _hex.Text = ColorToHex(_color);
            _hex.Box.TextChanged += delegate
            {
                Color? parsed = TryParseHex(_hex.Text);
                if (parsed.HasValue)
                {
                    _color = parsed.Value;
                    _preview.SetColor(_color);
                }
            };

            _preview = new PreviewBox();
            _preview.SetBounds(204, 210, 116, 30);
            _preview.SetColor(_color);
            card.Controls.Add(_preview);

            Theme.Chip ok = Theme.Primary("确定", 188, 314, 82, 30);
            ok.Click += delegate
            {
                Color? parsed = TryParseHex(_hex.Text);
                if (!parsed.HasValue)
                {
                    PixelDialog.Show(this, "请输入 6 位十六进制颜色，例如 D82800。", "颜色格式错误",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _color = parsed.Value;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(ok);
            AcceptButton = ok;

            Theme.Chip cancel = Theme.Ghost("取消", 276, 314, 80, 30);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);
            CancelButton = cancel;
            Theme.EnableDialogInteraction(this);
        }

        public static Color? Pick(IWin32Window owner, Color initial)
        {
            using (PixelColorDialog dlg = new PixelColorDialog(initial))
            {
                DialogResult r = owner == null ? dlg.ShowDialog() : dlg.ShowDialog(owner);
                return r == DialogResult.OK ? dlg._color : (Color?)null;
            }
        }

        private void SetColor(Color c, bool updateText)
        {
            _color = c;
            _preview.SetColor(c);
            if (updateText) _hex.Text = ColorToHex(c);
        }

        private static string ColorToHex(Color c)
        {
            return c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        private static Color? TryParseHex(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string s = text.Trim().TrimStart('#');
            if (s.Length != 6) return null;
            try
            {
                int v = Convert.ToInt32(s, 16);
                return Color.FromArgb((v >> 16) & 0xFF, (v >> 8) & 0xFF, v & 0xFF);
            }
            catch { return null; }
        }

        private sealed class PreviewBox : Control
        {
            private Color _color = Color.Red;

            public PreviewBox()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            public void SetColor(Color c)
            {
                _color = c;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Theme.PixelBox(e.Graphics, ClientRectangle, _color, Theme.Ink, false, Theme.DialogCornerRadius);
            }
        }
    }
}
