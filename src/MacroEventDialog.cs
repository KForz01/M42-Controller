using System;
using System.Drawing;
using System.Windows.Forms;

namespace M42Tool
{
    /// <summary>
    /// 宏单条事件编辑器：键盘/鼠标按下抬起、前置延时、独立延时都可手工修改，
    /// 不依赖录制器。视觉与 PixelDialog 保持同一套 NES 外壳。
    /// </summary>
    public class MacroEventDialog : Form
    {
        private readonly Theme.PixelCombo _type;
        private readonly Theme.PixelCombo _action;
        private readonly Theme.PixelCombo _phase;
        private readonly Theme.NumberBox _delay;
        private readonly Label _actionLabel;
        private readonly Label _phaseLabel;
        private readonly Label _delayLabel;
        private readonly Label _unitLabel;
        private readonly Theme.CardPanel _card;
        private readonly Theme.Chip _ok;
        private readonly Theme.Chip _cancel;
        private readonly string[] _keyboardKeys;
        private bool _mouseMode;
        private MacroEventItem _result;

        internal MacroEventDialog(MacroEventItem initial, string[] keyboardKeys)
        {
            _keyboardKeys = keyboardKeys ?? new string[0];
            Text = "编辑宏事件";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(380, 288);
            BackColor = Theme.Bg;
            Glass.Enable(this);
            Font = Theme.F(9f);
            ShowInTaskbar = false;
            DoubleBuffered = true;

            Label title = new Label();
            title.Text = "编辑宏事件";
            title.SetBounds(18, 13, 260, 22);
            title.Font = Theme.FB(10.5f);
            title.ForeColor = Theme.Text;
            title.BackColor = Color.Transparent;
            Controls.Add(title);

            Controls.Add(Theme.DialogCloseButton(330, 7));

            _card = Theme.Card(null, 16, 44, 348, 184, "");
            _card.ShowMark = false;
            Controls.Add(_card);
            Control card = _card;

            AddRowLabel(card, "类型", 22);
            _type = Theme.Select(104, 16, 210, 30);
            _type.Items.AddRange(new object[] { "键盘按键", "鼠标按键", "延时" });
            _type.SelectedIndex = 0;
            _type.SelectedIndexChanged += delegate { UpdateMode(); };
            card.Controls.Add(_type);

            _actionLabel = AddRowLabel(card, "按键", 62);
            _action = Theme.Select(104, 56, 210, 30);
            card.Controls.Add(_action);

            _phaseLabel = AddRowLabel(card, "动作", 102);
            _phase = Theme.Select(104, 96, 210, 30);
            _phase.Items.AddRange(new object[] { "按下", "抬起" });
            _phase.SelectedIndex = 0;
            card.Controls.Add(_phase);

            _delayLabel = AddRowLabel(card, "前置延时", 142);
            _delay = Theme.Number(card, 104, 136, 112, 30);
            _delay.Minimum = 0;
            _delay.Maximum = 65535;
            _delay.Value = 0;
            _unitLabel = Theme.Hint("ms", 224, 142, 40);
            card.Controls.Add(_unitLabel);

            _ok = Theme.Primary("确定", 196, 242, 76, 30);
            _ok.Click += Confirm;
            Controls.Add(_ok);
            AcceptButton = _ok;

            _cancel = Theme.Ghost("取消", 280, 242, 76, 30);
            _cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(_cancel);
            CancelButton = _cancel;

            LoadInitial(initial, keyboardKeys);
            UpdateMode();
            Theme.EnableDialogInteraction(this);
        }

        public static MacroEventItem Edit(IWin32Window owner, MacroEventItem initial, string[] keyboardKeys)
        {
            using (MacroEventDialog dlg = new MacroEventDialog(initial, keyboardKeys))
            {
                DialogResult r = owner == null ? dlg.ShowDialog() : dlg.ShowDialog(owner);
                return r == DialogResult.OK ? dlg._result : null;
            }
        }

        private static Label AddRowLabel(Control parent, string text, int y)
        {
            Label l = Theme.FieldLabel(text, 20, y + 5, 72);
            l.Font = Theme.F(9f);
            parent.Controls.Add(l);
            return l;
        }

        private void LoadInitial(MacroEventItem ev, string[] keyboardKeys)
        {
            string[] keys = keyboardKeys ?? new string[0];
            if (ev == null)
            {
                PopulateKeyboard(keys, null);
                return;
            }

            if (ev.Device == "D" || ev.Phase == "delay")
            {
                _type.SelectedIndex = 2;
                int ms;
                if (!int.TryParse(ev.Arg, out ms)) ms = ev.DelayBefore;
                _delay.Value = Math.Max(0, Math.Min(65535, ms));
                return;
            }

            bool mouse = ev.Device == "M";
            _type.SelectedIndex = mouse ? 1 : 0;
            if (mouse)
            {
                _mouseMode = true;
                _action.Items.AddRange(new object[] { "左键", "右键", "中键" });
                string arg = (ev.Arg ?? "L").ToUpperInvariant();
                _action.SelectedIndex = arg == "R" ? 1 : (arg == "M" ? 2 : 0);
            }
            else
            {
                _mouseMode = false;
                PopulateKeyboard(keys, ev.Arg);
            }
            _phase.SelectedIndex = ev.Phase == "up" ? 1 : 0;
            _delay.Value = Math.Max(0, Math.Min(65535, ev.DelayBefore));
        }

        private void PopulateKeyboard(string[] keys, string selected)
        {
            _action.Items.Clear();
            foreach (string k in keys)
                _action.Items.Add(k);

            if (!string.IsNullOrEmpty(selected))
            {
                bool exists = false;
                foreach (string k in keys)
                    if (string.Equals(k, selected, StringComparison.OrdinalIgnoreCase)) { exists = true; break; }
                if (!exists) _action.Items.Add(selected);
            }

            if (_action.Items.Count > 0)
            {
                int idx = 0;
                if (!string.IsNullOrEmpty(selected))
                {
                    for (int i = 0; i < _action.Items.Count; i++)
                        if (string.Equals(Convert.ToString(_action.Items[i]), selected, StringComparison.OrdinalIgnoreCase))
                        { idx = i; break; }
                }
                _action.SelectedIndex = idx;
            }
        }

        private void UpdateMode()
        {
            if (_type == null || _action == null || _phase == null) return;
            int type = _type.SelectedIndex;
            bool delay = type == 2;
            bool mouse = type == 1;

            _actionLabel.Visible = !delay;
            _phaseLabel.Visible = !delay;
            _action.Visible = !delay;
            _phase.Visible = !delay;
            _delayLabel.Text = delay ? "延时时长" : "前置延时";

            int delayY = delay ? 56 : 136;
            _delayLabel.Top = delayY + 5;
            _delay.Top = delayY;
            _unitLabel.Top = delayY + 6;
            _card.Height = delay ? 104 : 184;

            int buttonY = 44 + _card.Height + 14;
            _ok.Top = buttonY;
            _cancel.Top = buttonY;
            ClientSize = new Size(380, buttonY + 46);

            if (delay) return;

            if (mouse)
            {
                if (!_mouseMode)
                {
                    _action.Items.Clear();
                    _action.Items.AddRange(new object[] { "左键", "右键", "中键" });
                    _action.SelectedIndex = 0;
                    _mouseMode = true;
                }
            }
            else if (_mouseMode || _action.Items.Count == 0)
            {
                PopulateKeyboard(_keyboardKeys, null);
                _mouseMode = false;
            }
        }

        private void Confirm(object sender, EventArgs e)
        {
            int type = _type.SelectedIndex;
            int timing = (int)_delay.Value;

            if (type == 2)
            {
                if (timing <= 0)
                {
                    PixelDialog.Show(this, "延时必须大于 0 ms。", "宏事件",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _result = new MacroEventItem("D", "delay", timing.ToString(), 0);
            }
            else
            {
                if (_action.SelectedItem == null)
                {
                    PixelDialog.Show(this, "请选择一个按键。", "宏事件",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                bool up = _phase.SelectedIndex == 1;
                string phase = up ? "up" : "down";
                if (type == 1)
                {
                    int idx = _action.SelectedIndex;
                    string arg = idx == 1 ? "R" : (idx == 2 ? "M" : "L");
                    _result = new MacroEventItem("M", phase, arg, timing);
                }
                else
                {
                    string arg = Convert.ToString(_action.SelectedItem);
                    if (string.IsNullOrEmpty(arg))
                    {
                        PixelDialog.Show(this, "请选择一个键盘按键。", "宏事件",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    _result = new MacroEventItem("K", phase, arg, timing);
                }
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
