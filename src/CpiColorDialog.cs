using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace M42Tool
{
    /// <summary>
    /// CPI 单挡指示灯颜色选择窗。只提供原厂预设、HEX 和 RGB 输入，
    /// 视觉沿用 V2.1.x 的 NES 卡片/按钮，不引入旧版色环依赖。
    /// </summary>
    public class CpiColorDialog : Form
    {
        private readonly Theme.SwatchButton _preview;
        private readonly Theme.NumberBox[] _rgb = new Theme.NumberBox[3];
        private readonly Theme.RoundedField _hex;
        private bool _sync;
        private Color _result;

        private CpiColorDialog(int slot, Color initial)
        {
            _result = initial;
            Text = "第 " + (slot + 1) + " 挡指示灯颜色";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(420, 318);
            BackColor = Theme.Bg;
            Glass.Enable(this);
            Font = Theme.F(9f);
            ShowInTaskbar = false;
            DoubleBuffered = true;

            Label title = new Label();
            title.Text = Text;
            title.SetBounds(18, 13, 300, 22);
            title.Font = Theme.FB(10.5f);
            title.ForeColor = Theme.Text;
            title.BackColor = Color.Transparent;
            Controls.Add(title);

            Controls.Add(Theme.DialogCloseButton(370, 7));

            Theme.CardPanel card = Theme.Card(null, 16, 44, 388, 218, "");
            card.ShowMark = false;
            Controls.Add(card);

            _preview = new Theme.SwatchButton();
            _preview.SetBounds(20, 20, 86, 64);
            _preview.Enabled = false;
            card.Controls.Add(_preview);

            Label hexLabel = Theme.FieldLabel("HEX", 126, 24, 42);
            card.Controls.Add(hexLabel);
            _hex = Theme.Field(card, 170, 20, 178, 30);
            _hex.Font = Theme.FB(10f);
            _hex.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { TryApplyHex(); e.SuppressKeyPress = true; }
            };
            _hex.Box.Leave += delegate { TryApplyHex(); };
            card.Controls.Add(_hex);

            string[] names = { "R", "G", "B" };
            for (int i = 0; i < 3; i++)
            {
                int x = 126 + i * 82;
                Label l = Theme.FieldLabel(names[i], x, 62, 20);
                card.Controls.Add(l);
                _rgb[i] = Theme.Number(card, x + 20, 56, 58, 28);
                _rgb[i].Minimum = 0;
                _rgb[i].Maximum = CpiColorFirmware.ChannelMax;
                _rgb[i].Increment = 1;
                _rgb[i].ValueChanged += delegate { OnRgbChanged(); };
            }

            Label presetLabel = Theme.Hint("原厂预设", 20, 104, 80);
            card.Controls.Add(presetLabel);
            Color[] presets = CpiColorFirmware.StockColors();
            for (int i = 0; i < presets.Length; i++)
            {
                Color raw = presets[i];
                Theme.SwatchButton b = new Theme.SwatchButton();
                b.SetBounds(20 + i * 42, 128, 34, 30);
                b.BackColor = Theme.LedToScreen(raw);
                b.BorderColor = Theme.Line;
                b.Click += delegate { SetColor(raw); };
                card.Controls.Add(b);
            }

            Label note = Theme.Hint("单通道上限 250；亮度将按设置统一缩放。", 20, 174, 348);
            note.Height = 38;
            card.Controls.Add(note);

            Theme.Chip ok = Theme.Primary("确定", 236, 278, 76, 30);
            ok.Click += delegate
            {
                TryApplyHex();
                DialogResult = DialogResult.OK;
            };
            Controls.Add(ok);
            AcceptButton = ok;

            Theme.Chip cancel = Theme.Ghost("取消", 320, 278, 76, 30);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);
            CancelButton = cancel;

            SetColor(initial);
            Theme.EnableDialogInteraction(this);
        }

        public static bool Pick(IWin32Window owner, int slot, Color initial, out Color result)
        {
            using (CpiColorDialog dlg = new CpiColorDialog(slot, initial))
            {
                DialogResult r = owner == null ? dlg.ShowDialog() : dlg.ShowDialog(owner);
                result = r == DialogResult.OK ? dlg._result : initial;
                return r == DialogResult.OK;
            }
        }

        private void SetColor(Color c)
        {
            _result = Color.FromArgb(CpiColorFirmware.ClampChannel(c.R),
                                     CpiColorFirmware.ClampChannel(c.G),
                                     CpiColorFirmware.ClampChannel(c.B));
            _sync = true;
            _preview.BackColor = Theme.LedToScreen(_result);
            _hex.Text = CpiColorFirmware.Hex(_result);
            _rgb[0].Value = _result.R;
            _rgb[1].Value = _result.G;
            _rgb[2].Value = _result.B;
            _sync = false;
        }

        private void OnRgbChanged()
        {
            if (_sync) return;
            SetColor(Color.FromArgb((int)_rgb[0].Value, (int)_rgb[1].Value, (int)_rgb[2].Value));
        }

        private void TryApplyHex()
        {
            if (_sync) return;
            string s = (_hex.Text ?? "").Trim().TrimStart('#');
            int v;
            if (s.Length == 6 && int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v))
                SetColor(Color.FromArgb((v >> 16) & 0xFF, (v >> 8) & 0xFF, v & 0xFF));
            else
                _hex.Text = CpiColorFirmware.Hex(_result);
        }
    }
}
