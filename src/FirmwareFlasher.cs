using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace M42Tool
{
    /// <summary>
    /// 调用 x86 M42DfuWorker.exe 直接执行 OTA 刷写，并显示与主程序一致的进度窗。
    /// 这里不启动官方 M42_firmware_update.exe 窗口。
    /// </summary>
    public static class FirmwareFlasher
    {
        public static string WorkerPath
        {
            get { return Path.Combine(CpiColorFirmware.AppDir, "M42DfuWorker.exe"); }
        }

        public static bool IsWorkerAvailable(out string error)
        {
            error = null;
            if (!File.Exists(WorkerPath))
            {
                error = "找不到内置刷写进程：" + WorkerPath;
                return false;
            }
            if (!File.Exists(Path.Combine(CpiColorFirmware.AppDir,
                    CpiColorFirmware.OutDirName, CpiColorFirmware.OtaDllName)))
            {
                // 包通常在点击时刚生成；这里只做辅助进程自身检查，不把尚未生成当成永久错误。
            }
            return true;
        }

        public static int? Run(IWin32Window owner, string packageDir)
        {
            FlashDialog dialog = new FlashDialog(packageDir);
            using (Process process = new Process())
            {
                process.StartInfo.FileName = WorkerPath;
                process.StartInfo.Arguments = "--dir \"" + (packageDir ?? "").Replace("\"", "\\\"") + "\"";
                process.StartInfo.WorkingDirectory = packageDir;
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.CreateNoWindow = true;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.RedirectStandardError = true;
                process.StartInfo.StandardOutputEncoding = System.Text.Encoding.UTF8;
                process.StartInfo.StandardErrorEncoding = System.Text.Encoding.UTF8;
                process.EnableRaisingEvents = true;

                process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (!string.IsNullOrEmpty(e.Data)) dialog.PostLine(e.Data);
                };
                process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (!string.IsNullOrEmpty(e.Data)) dialog.PostLine("ERROR " + e.Data);
                };
                process.Exited += delegate(object sender, EventArgs e)
                {
                    int code = -1;
                    try
                    {
                        process.WaitForExit();
                        code = process.ExitCode;
                    }
                    catch { }
                    dialog.PostFinished(code);
                };

                dialog.Shown += delegate
                {
                    try
                    {
                        if (!process.Start())
                        {
                            dialog.PostError("刷写进程未能启动。");
                            dialog.PostFinished(-1);
                            return;
                        }
                        process.BeginOutputReadLine();
                        process.BeginErrorReadLine();
                    }
                    catch (Exception ex)
                    {
                        dialog.PostError(ex.Message);
                        dialog.PostFinished(-1);
                    }
                };

                dialog.ShowDialog(owner);
                return dialog.ExitCode;
            }
        }

        private sealed class FlashDialog : Form
        {
            private readonly string _packageDir;
            private readonly Label _state;
            private readonly Label _detail;
            private readonly Label _percent;
            private readonly Panel _bar;
            private readonly Timer _timer;
            private readonly Theme.Chip _close;
            private int _progress = -1;
            private int _marqueeOffset;
            private bool _finished;
            private bool _success;
            private int? _exitCode;

            public int? ExitCode { get { return _exitCode; } }

            public FlashDialog(string packageDir)
            {
                _packageDir = packageDir;
                Text = "固件刷写";
                FormBorderStyle = FormBorderStyle.None;
                MaximizeBox = false;
                MinimizeBox = false;
                ControlBox = false;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.CenterParent;
                ClientSize = new Size(500, 246);
                BackColor = Theme.Bg;
                Glass.Enable(this);
                Font = Theme.F(9F);
                DoubleBuffered = true;

                Label title = new Label();
                title.Text = "固件刷写";
                title.SetBounds(18, 13, 330, 22);
                title.Font = Theme.FB(10.5F);
                title.ForeColor = Theme.Text;
                title.BackColor = Color.Transparent;
                Controls.Add(title);

                Theme.CardPanel card = Theme.Card(this, 16, 44, 468, 150, "正在刷写鼠标固件");

                _state = Theme.Label("正在准备刷写…", 20, 46, 424);
                card.Controls.Add(_state);

                _detail = Theme.Hint("请勿拔插鼠标或关闭程序。", 20, 70, 424);
                card.Controls.Add(_detail);

                _bar = new Panel();
                _bar.SetBounds(20, 100, 424, 22);
                _bar.BackColor = T.Ink;
                _bar.Paint += PaintBar;
                card.Controls.Add(_bar);

                _percent = Theme.Hint("", 20, 128, 424);
                card.Controls.Add(_percent);

                Label warning = Theme.Hint("刷写期间鼠标可能短暂消失并重新枚举；若长时间无响应，请保持连接后重试。", 18, 202, 350);
                warning.Height = 34;
                Controls.Add(warning);

                _close = Theme.Ghost("关闭", 382, 204, 102, 30);
                _close.Enabled = false;
                _close.Click += delegate
                {
                    DialogResult = _success ? DialogResult.OK : DialogResult.Cancel;
                    Close();
                };
                Controls.Add(_close);

                _timer = new Timer();
                _timer.Interval = 30;
                _timer.Tick += delegate
                {
                    _marqueeOffset = (_marqueeOffset + 8) % (_bar.Width + 120);
                    _bar.Invalidate();
                };
                _timer.Start();
                Theme.EnableDialogInteraction(this);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
            }

            [DllImport("user32.dll")]
            private static extern bool ReleaseCapture();

            [DllImport("user32.dll")]
            private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

            private void EnableDrag(Control c)
            {
                c.MouseDown += delegate(object sender, MouseEventArgs e)
                {
                    if (e.Button != MouseButtons.Left) return;
                    ReleaseCapture();
                    SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
                };
            }

            private void PaintBar(object sender, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Rectangle full = new Rectangle(0, 0, _bar.Width - 1, _bar.Height - 1);
                g.Clear(T.Ink);
                using (SolidBrush fill = new SolidBrush(_finished && !_success ? T.Amber : T.Red))
                {
                    if (_progress >= 0)
                    {
                        int maxWidth = _bar.Width - 4;
                        int w = (int)Math.Round(maxWidth * (_progress / 100.0));
                        if (w > 0) g.FillRectangle(fill, 2, 2, w, _bar.Height - 4);
                    }
                    else
                    {
                        int blockWidth = 92;
                        int x = _marqueeOffset - blockWidth;
                        g.FillRectangle(fill, x, 2, blockWidth, _bar.Height - 4);
                    }
                }
                using (Pen p = new Pen(T.Ink)) g.DrawRectangle(p, full);
            }

            public void PostLine(string line)
            {
                if (IsDisposed) return;
                if (InvokeRequired)
                {
                    try { BeginInvoke((MethodInvoker)delegate { HandleLine(line); }); } catch { }
                    return;
                }
                HandleLine(line);
            }

            public void PostError(string message)
            {
                PostLine("ERROR " + message);
            }

            public void PostFinished(int code)
            {
                if (IsDisposed) return;
                if (InvokeRequired)
                {
                    try { BeginInvoke((MethodInvoker)delegate { Finish(code); }); } catch { }
                    return;
                }
                Finish(code);
            }

            private void HandleLine(string line)
            {
                if (string.IsNullOrEmpty(line)) return;
                line = line.Trim();

                if (line.StartsWith("RESET SENT", StringComparison.OrdinalIgnoreCase))
                {
                    _progress = -1;
                    _state.Text = "正在进入刷写模式…";
                    _detail.Text = "请保持鼠标连接。";
                    _percent.Text = "";
                    return;
                }

                if (line.StartsWith("BOOTLOADER", StringComparison.OrdinalIgnoreCase))
                {
                    _progress = -1;
                    _state.Text = "已进入刷写模式";
                    _detail.Text = "正在准备写入固件。";
                    _percent.Text = "";
                    return;
                }

                if (line.StartsWith("RESET_WRITE_EXCEPTION", StringComparison.OrdinalIgnoreCase))
                {
                    _detail.Text = "鼠标正在重新连接，请稍候。";
                    return;
                }

                if (line.StartsWith("CALLBACK ", StringComparison.OrdinalIgnoreCase))
                {
                    string[] parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    int state = 0;
                    int value = 0;
                    if (parts.Length >= 2) int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out state);
                    if (parts.Length >= 3) int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

                    if (state == 0)
                    {
                        _progress = -1;
                        _state.Text = "正在连接刷写模式…";
                        _detail.Text = "请保持鼠标连接。";
                        _percent.Text = "";
                    }
                    else if (state == 1)
                    {
                        _progress = -1;
                        _state.Text = "已连接刷写模式";
                        _detail.Text = "正在准备写入固件。";
                        _percent.Text = "";
                    }
                    else if (state == 2)
                    {
                        _progress = Math.Max(0, Math.Min(100, value));
                        _state.Text = "正在写入固件…";
                        _detail.Text = "请保持鼠标连接，勿操作或拔插鼠标。";
                        _percent.Text = _progress.ToString(CultureInfo.InvariantCulture) + "%";
                        _bar.Invalidate();
                    }
                    else if (state == 3)
                    {
                        _state.Text = "正在写入固件…";
                        _detail.Text = "一道写入已完成，正在继续；请保持鼠标连接。";
                    }
                    else if (state == 4)
                    {
                        _state.Text = "正在完成刷写…";
                        _detail.Text = "正在等待鼠标重新连接。";
                    }
                    else if (state == 5 && value >= 100)
                    {
                        _state.Text = "正在重启鼠标…";
                        _detail.Text = "固件已写入，正在等待鼠标重新连接。";
                    }
                    else if (state == 5)
                    {
                        _state.Text = "刷写结束";
                        _detail.Text = "刷写未能完成，请重试。";
                    }
                    else
                    {
                        _detail.Text = "刷写模块状态码 " + state.ToString(CultureInfo.InvariantCulture) +
                            "，参数 " + value.ToString(CultureInfo.InvariantCulture) + "。";
                    }
                    return;
                }

                if (line.StartsWith("ERROR ", StringComparison.OrdinalIgnoreCase))
                {
                    string msg = line.Substring(6);
                    _progress = 0;
                    _state.Text = "刷写失败";
                    _detail.Text = msg.Length > 110 ? msg.Substring(0, 110) : msg;
                    _percent.Text = "";
                    _bar.Invalidate();
                    return;
                }

                if (line.StartsWith("RESULT ", StringComparison.OrdinalIgnoreCase))
                {
                    int code;
                    if (int.TryParse(line.Substring(7), NumberStyles.Integer, CultureInfo.InvariantCulture, out code))
                        _exitCode = code;
                }
            }

            private void Finish(int code)
            {
                if (_finished) return;
                _finished = true;
                _exitCode = _exitCode ?? code;
                _success = (_exitCode ?? code) == 0;
                _timer.Stop();

                if (_success)
                {
                    _progress = 100;
                    _state.Text = "刷写完成";
                    _detail.Text = "鼠标正在重新连接；如未恢复，请等待几秒或拔插一次。";
                    _percent.Text = "100%";
                }
                else
                {
                    _progress = 0;
                    _state.Text = "刷写失败";
                    int finalCode = _exitCode ?? code;
                    string detail = _detail.Text ?? "";
                    if (string.IsNullOrEmpty(detail) || detail.StartsWith("请勿拔插", StringComparison.Ordinal))
                    {
                        if (finalCode == 2)
                            detail = "等待鼠标进入刷写模式超时，请重试。";
                        else if (finalCode == 3 || finalCode == 4)
                            detail = "固件传输失败，请保持鼠标连接后重试。";
                        else if (finalCode == 5)
                            detail = "未能进入刷写模式，请重试。";
                        else
                            detail = "刷写失败，请保持鼠标连接后重试。";
                        _detail.Text = detail;
                    }
                    _percent.Text = "";
                }

                _bar.Invalidate();
                _close.Enabled = true;
                try { _close.Focus(); } catch { }
            }

            protected override void OnFormClosing(FormClosingEventArgs e)
            {
                if (!_finished && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    return;
                }
                try { _timer.Stop(); } catch { }
                base.OnFormClosing(e);
            }
        }
    }
}
