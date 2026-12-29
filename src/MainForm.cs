using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace M42Tool
{
    public sealed class MainForm : Form
    {
        private const int W = 1120;
        private const int H = 752;
        private const int NavW = 212;
        private const int ContentW = W - NavW;

        private readonly DeviceSession _dev = new DeviceSession();
        private readonly AppSettings _settings = AppSettings.Load();
        private M42Snapshot _snap;
        private bool _working;
        private bool _flashingFirmware;
        private bool _startHidden;
        private bool _allowVisible;
        private bool _reallyExit;
        private NotifyIcon _tray;
        private ContextMenuStrip _trayMenu;

        // 设备在位检测与 USB 插拔通知（与原厂一致：SetupAPI HID 枚举 + USB WM_DEVICECHANGE）
        private const int WM_DEVICECHANGE = 0x0219;
        private const int DBT_DEVICEARRIVAL = 0x8000;
        private const int DBT_DEVICEREMOVECOMPLETE = 0x8004;
        private IntPtr _usbNotify;
        private System.Windows.Forms.Timer _presenceTimer;
        private System.Windows.Forms.Timer _presencePollTimer;
        private int _presenceAttemptsLeft;
        private bool _presenceBusy;
        private bool _presenceStarted;
        private bool _presenceReady;
        private bool _presenceConnected;
        private bool _readAfterConnect;
        private bool _startupPromptPending;
        private static bool _startupPromptShown;

        private readonly List<Panel> _pages = new List<Panel>();
        private readonly List<Theme.NavItem> _navs = new List<Theme.NavItem>();
        private readonly List<ThemeTile> _themeTiles = new List<ThemeTile>();
        private bool _themeReload;

        public bool ThemeReloadRequested { get; private set; }
        public string ReloadPage { get; private set; }
        public Rectangle ReloadBounds { get; private set; }
        public bool ReloadWasVisible { get; private set; }

        private Label _stDevice;
        private Label _stRead;
        private Label _stCpi;
        private Label _stLed;

        // 按键页
        private ListView _keyList;
        private Theme.PixelCombo _keyFunc;
        private Theme.PixelCombo _keyValue;
        private Label _keyValueCaption;
        private CheckBox _modCtrl, _modShift, _modAlt, _modWin;
        private Label _modCaption;
        private Label _keyHint;
        private Label _keyFlashDot;
        private Label _keyFlashStatus;
        private MouseMapPanel _mouseMap;
        private byte[] _keyPayload;
        private int _editingSlot = -1;
        private bool _keyFilling;
        private Dictionary<int, int> _deviceMacroToLocal = new Dictionary<int, int>();
        private readonly HashSet<int> _unresolvedMacroSlots = new HashSet<int>();

        // CPI
        private readonly Theme.NumberBox[] _cpiNums = new Theme.NumberBox[8];
        private readonly CheckBox[] _cpiEn = new CheckBox[8];
        private Theme.PixelCombo _cpiActive;
        private Label _cpiSummary;
        private bool _cpiFilling;
        private bool _cpiDirty;
        private System.Windows.Forms.Timer _cpiApplyTimer;
        private readonly Theme.SwatchButton[] _cpiColorButtons = new Theme.SwatchButton[8];
        private Theme.NumberBox _cpiBright;
        private Label _cpiColorState;
        private bool _cpiColorsDirty;

        // 鼠标参数
        private Theme.PixelCombo _lodCombo;
        private TickSlider _responseSlider;
        private Label _responseValue;
        private Theme.PixelCheck _smoothCheck;
        private Theme.PixelCheck _lineCheck;
        private bool _paramFilling;

        // 宏
        private ListBox _macroList;
        private ListBox _eventList;
        private Theme.NumberBox _mcCount;
        private Theme.NumberBox _delayMs;
        private Theme.PixelCheck _autoDelay;
        private Theme.PixelCheck _loopRelease;
        private Theme.PixelCheck _loopAgain;
        private Theme.PixelCheck _loopCount;
        private Theme.Chip _recordButton;
        private Label _mcStatus;
        private List<MacroEventItem> _macroEvents = new List<MacroEventItem>();
        private readonly List<MacroDocument> _macroDocs = new List<MacroDocument>();
        private readonly MacroRecorder _recorder = new MacroRecorder();
        private bool _macroLoading;
        private string _macroDir;

        // 灯效
        private readonly Theme.Chip[] _ledTiles = new Theme.Chip[10];
        private Theme.PixelCombo _ledSpeed;
        private TickSlider _ledBright;
        private Label _ledBrightText;
        private Theme.SwatchButton _ledColor;
        private int _ledRgb = CpiProto.LedColorDefault;
        private int _ledEffect;

        // 软件设置/调试
        private Theme.PixelCheck _autoStartCheck;
        private Theme.PixelCheck _readOnStartCheck;
        private Theme.PixelCheck _minimizeToTrayCheck;
        private ListView _hidList;
        private Theme.RoundedField _rawInput;
        private TextBox _debugLog;

        private sealed class KeyUi
        {
            public M42HotKey Hot;
            public int Slot;
            public string Name;
        }

        private static readonly KeyUi[] KeyUis = new KeyUi[]
        {
            new KeyUi { Hot = M42HotKey.Left,      Slot = 0, Name = "按键 1 · 左键" },
            new KeyUi { Hot = M42HotKey.Right,     Slot = 1, Name = "按键 2 · 右键" },
            new KeyUi { Hot = M42HotKey.Middle,    Slot = 2, Name = "按键 3 · 中键" },
            new KeyUi { Hot = M42HotKey.X2,        Slot = 4, Name = "按键 4 · 侧键（前进）" },
            new KeyUi { Hot = M42HotKey.X1,        Slot = 3, Name = "按键 5 · 侧键（后退）" },
            new KeyUi { Hot = M42HotKey.WheelUp,   Slot = 5, Name = "滚轮上" },
            new KeyUi { Hot = M42HotKey.WheelDown, Slot = 6, Name = "滚轮下" },
            new KeyUi { Hot = M42HotKey.Led,       Slot = 9, Name = "灯效键" }
        };

        private static readonly string[] KeyboardKeys = new string[]
        {
            "A","B","C","D","E","F","G","H","I","J","K","L","M","N","O","P","Q","R","S","T","U","V","W","X","Y","Z",
            "1","2","3","4","5","6","7","8","9","0",
            "ENTER","ESC","TAB","SPACE","BACKSPACE","DELETE","INSERT","HOME","END","PAGEUP","PAGEDOWN",
            "UP","DOWN","LEFT","RIGHT","F1","F2","F3","F4","F5","F6","F7","F8","F9","F10","F11","F12"
        };

        public MainForm(string startPage, bool startHidden)
        {
            _startHidden = startHidden;
            Text = "M42 Controller V2.3.4";
            ClientSize = new Size(W, H);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Theme.Bg;
            Glass.Enable(this);
            Font = Theme.F(9f);
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _macroDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "macros");
            try { Directory.CreateDirectory(_macroDir); } catch { }
            _recorder.EventRecorded += MacroRecordedEvent;
            _recorder.StateChanged += delegate { UpdateRecordButton(); };

            _cpiApplyTimer = new System.Windows.Forms.Timer();
            _cpiApplyTimer.Interval = 420;
            _cpiApplyTimer.Tick += CpiApplyTimerTick;

            _dev.Log += DeviceLog;

            BuildSidebar();
            BuildChrome();
            BuildTray();
            Theme.RoundWindow(this);

            int idx = 0;
            if (!string.IsNullOrEmpty(startPage))
            {
                switch (startPage.TrimStart('-', '=').ToLowerInvariant())
                {
                    case "macro": idx = 1; break;
                    case "cpi": idx = 2; break;
                    case "params":
                    case "sensor": idx = 3; break;
                    case "led": idx = 4; break;
                    case "settings":
                    case "data": idx = 5; break;
                    case "debug": idx = 6; break;
                }
            }
            ShowPage(idx);
            _readAfterConnect = _settings.ReadOnStart;
            _startupPromptPending = !startHidden && !_startupPromptShown;
            StartPresenceMonitor();
        }

        protected override void SetVisibleCore(bool value)
        {
            if (_startHidden && !_allowVisible)
            {
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        private void ShowFromTray(int page)
        {
            _allowVisible = true;
            _startHidden = false;
            Glass.Refresh(this);
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            try { ShowWindowAsync(Handle, SwRestore); } catch { }
            ShowPage(page);
            Activate();
            BringToFront();
            try { SetForegroundWindow(Handle); } catch { }
        }

        /// <summary>第二个普通启动进程通过命名事件请求已有实例显示主窗口。</summary>
        public void RequestExternalShow()
        {
            if (IsDisposed) return;
            try
            {
                BeginInvoke((MethodInvoker)delegate { ShowFromTray(CurrentPageIndex()); });
            }
            catch (InvalidOperationException) { }
        }

        private const int SwRestore = 9;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        // ------------------------------------------------------------
        // 框架
        // ------------------------------------------------------------
        private void BuildSidebar()
        {
            Panel nav = new Panel();
            nav.SetBounds(0, 0, NavW, H);
            nav.BackColor = Theme.NavBg;
            Controls.Add(nav);
            Theme.DragWindow(nav);

            PictureBox logo = new PictureBox();
            logo.SetBounds(26, 30, 122, 41);
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.BackColor = Theme.NavBg;
            try
            {
                using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream("XtrfyLogo.png"))
                    if (st != null) logo.Image = Image.FromStream(st);
            }
            catch { }
            nav.Controls.Add(logo);

            Label brand = new Label();
            brand.Text = "M42 CONTROL";
            brand.SetBounds(27, 82, 170, 20);
            brand.Font = Theme.FB(9f);
            brand.ForeColor = Theme.BrandText;
            brand.BackColor = Color.Transparent;
            nav.Controls.Add(brand);

            Label ver = new Label();
            ver.Text = "V2.3.4 · NATIVE HID";
            ver.SetBounds(27, 102, 170, 18);
            ver.Font = Theme.F(8f);
            ver.ForeColor = Theme.NavDim;
            ver.BackColor = Color.Transparent;
            nav.Controls.Add(ver);

            Panel sep = new Panel();
            sep.SetBounds(24, 128, 164, 1);
            sep.BackColor = Theme.NavLine;
            nav.Controls.Add(sep);

            // 侧栏右缘一道细亮线，暗玻璃与内容区毛玻璃之间形成简洁的分界
            Panel edge = new Panel();
            edge.SetBounds(NavW - 1, 0, 1, H);
            edge.BackColor = Theme.NavEdge;
            nav.Controls.Add(edge);

            string[][] items = new string[][]
            {
                new[] { "按键设置", Theme.NavItem.GlyphKeyMap.ToString() },
                new[] { "鼠标宏", Theme.NavItem.GlyphMacro.ToString() },
                new[] { "CPI 挡位", Theme.NavItem.GlyphCpi.ToString() },
                new[] { "鼠标参数", Theme.NavItem.GlyphParam.ToString() },
                new[] { "灯效 RGB", Theme.NavItem.GlyphLed.ToString() },
                new[] { "驱动软件设置", Theme.NavItem.GearGlyph.ToString() },
                new[] { "设备与调试", Theme.NavItem.GlyphDevice.ToString() }
            };

            for (int i = 0; i < items.Length; i++)
            {
                Theme.NavItem b = new Theme.NavItem();
                b.Text = items[i][0];
                b.Glyph = int.Parse(items[i][1]);
                b.SetBounds(12, 142 + i * 48, 188, 42);
                int page = i;
                b.Click += delegate { ShowPage(page); };
                nav.Controls.Add(b);
                _navs.Add(b);
            }

            Panel stBox = new Panel();
            stBox.SetBounds(14, 594, 184, 136);
            stBox.BackColor = Theme.NavStatusBg;
            int statusRadius = Theme.Retro ? 3 : 14;
            Theme.RoundControl(stBox, statusRadius);
            stBox.Paint += delegate(object s, PaintEventArgs pe)
            {
                pe.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                pe.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                using (System.Drawing.Drawing2D.GraphicsPath gp = Theme.Round(new RectangleF(0.5f, 0.5f, stBox.Width - 1f, stBox.Height - 1f), statusRadius))
                using (Pen p = new Pen(Theme.NavStatusBorder, 1f))
                    pe.Graphics.DrawPath(p, gp);
            };
            nav.Controls.Add(stBox);

            Panel sep2 = new Panel();
            sep2.SetBounds(14, 14, 156, 1);
            sep2.BackColor = Theme.NavStatusBorder;
            stBox.Controls.Add(sep2);

            _stDevice = StatusLabel("设备 · 连接中", 16, 24);
            _stRead = StatusLabel("配置 · 未读取", 16, 46);
            _stCpi = StatusLabel("挡位 · —", 16, 68);
            _stLed = StatusLabel("灯效 · —", 16, 90);
            stBox.Controls.Add(_stDevice);
            stBox.Controls.Add(_stRead);
            stBox.Controls.Add(_stCpi);
            stBox.Controls.Add(_stLed);

            Label v = StatusLabel("2.3.4 · NATIVE", 16, 112);
            v.ForeColor = Theme.NavDim;
            stBox.Controls.Add(v);
        }

        private Label StatusLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.SetBounds(x, y, 160, 18);
            l.Font = Theme.F(8f);
            l.ForeColor = Theme.NavText;
            l.BackColor = Color.Transparent;
            return l;
        }

        private void BuildChrome()
        {
            Panel content = new Panel();
            content.SetBounds(NavW, 0, ContentW, H);
            content.BackColor = Theme.Bg;
            Glass.UseGlassSurface(content);
            Controls.Add(content);
            Theme.DragWindow(content);

            _pages.Add(BuildKeysPage());
            _pages.Add(BuildMacroPage());
            _pages.Add(BuildCpiPage());
            _pages.Add(BuildParametersPage());
            _pages.Add(BuildLedPage());
            _pages.Add(BuildSettingsPage());
            _pages.Add(BuildDebugPage());

            foreach (Panel p in _pages)
            {
                p.Dock = DockStyle.Fill;
                content.Controls.Add(p);
            }

            Theme.ChromeButton min = new Theme.ChromeButton();
            min.SetBounds(W - 98, 16, 34, 34);
            min.Click += delegate { WindowState = FormWindowState.Minimized; };
            Controls.Add(min);
            min.BringToFront();

            Theme.ChromeButton close = new Theme.ChromeButton();
            close.CloseStyle = true;
            close.SetBounds(W - 56, 16, 34, 34);
            close.Click += delegate { Close(); };
            Controls.Add(close);
            close.BringToFront();
        }

        private void ShowPage(int index)
        {
            if (index < 0 || index >= _pages.Count) return;
            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Visible = i == index;
                Theme.SetNavSelected(_navs[i], i == index);
            }
            _pages[index].BringToFront();
            _pages[index].Invalidate(true);
            _pages[index].Update();
        }

        private Panel NewPage()
        {
            Panel p = new Panel();
            p.BackColor = Theme.Bg;
            Glass.UseGlassSurface(p);
            return p;
        }

        private void AddTitle(Panel p, string title, string hint)
        {
            p.Controls.Add(Theme.PageTitle(title, 24, 16, 600));
            p.Controls.Add(Theme.PageHint(hint, 24, 54, 820));
        }

        // ------------------------------------------------------------
        // 按键页
        // ------------------------------------------------------------
        private Panel BuildKeysPage()
        {
            Panel page = NewPage();
            AddTitle(page, "按键设置", "选择按键并设置功能，完成后点击“保存到鼠标”。");

            Theme.CardPanel listCard = Theme.Card(page, 24, 84, 380, 258, "按键设置");
            _keyList = new ListView();
            _keyList.SetBounds(16, 42, 348, 198);
            _keyList.View = View.Details;
            _keyList.FullRowSelect = true;
            _keyList.MultiSelect = false;
            _keyList.Columns.Add("按键", 338);
            _keyList.HeaderStyle = ColumnHeaderStyle.None;
            _keyList.SelectedIndexChanged += delegate { OnKeySelected(); };
            Theme.Modernize(_keyList);
            _keyList.HeaderStyle = ColumnHeaderStyle.None;
            listCard.Controls.Add(_keyList);

            Theme.CardPanel funcCard = Theme.Card(page, 24, 354, 380, 326, "功能");
            funcCard.Controls.Add(Theme.FieldLabel("功能分类", 20, 50, 76));
            _keyFunc = Theme.Select(104, 44, 260, 30);
            _keyFunc.Items.AddRange(new object[] { "原厂功能", "鼠标按键", "键盘组合键", "鼠标宏", "灯光切换" });
            _keyFunc.SelectedIndex = 0;
            _keyFunc.SelectedIndexChanged += delegate { SyncKeyEditor(); ApplyEditorToWorkingSlot(true); };
            funcCard.Controls.Add(_keyFunc);

            _keyValueCaption = Theme.FieldLabel("功能值", 20, 90, 76);
            funcCard.Controls.Add(_keyValueCaption);
            _keyValue = Theme.Select(104, 84, 260, 30);
            _keyValue.SelectedIndexChanged += delegate { ApplyEditorToWorkingSlot(true); };
            funcCard.Controls.Add(_keyValue);

            _modCaption = Theme.FieldLabel("组合键", 20, 130, 60);
            funcCard.Controls.Add(_modCaption);
            _modCtrl = Theme.Check("Ctrl", 104, 126, 58);
            _modShift = Theme.Check("Shift", 164, 126, 64);
            _modAlt = Theme.Check("Alt", 230, 126, 54);
            _modWin = Theme.Check("Win", 286, 126, 58);
            funcCard.Controls.Add(_modCtrl);
            funcCard.Controls.Add(_modShift);
            funcCard.Controls.Add(_modAlt);
            funcCard.Controls.Add(_modWin);
            _modCtrl.CheckedChanged += delegate { ApplyEditorToWorkingSlot(true); };
            _modShift.CheckedChanged += delegate { ApplyEditorToWorkingSlot(true); };
            _modAlt.CheckedChanged += delegate { ApplyEditorToWorkingSlot(true); };
            _modWin.CheckedChanged += delegate { ApplyEditorToWorkingSlot(true); };

            _keyHint = Theme.Hint("保持原厂默认功能。", 20, 166, 344);
            _keyHint.Height = 54;
            funcCard.Controls.Add(_keyHint);

            Panel footLine = new Panel();
            footLine.SetBounds(16, 250, 348, 1);
            footLine.BackColor = Theme.LineSoft;
            funcCard.Controls.Add(footLine);

            Theme.Chip clear = Theme.Ghost("恢复此键为原厂默认", 104, 262, 260, 32);
            clear.Click += delegate { ResetCurrentKeyToDefault(); };
            funcCard.Controls.Add(clear);

            Theme.CardPanel mouseCard = Theme.Card(page, 416, 84, 468, 596, "");
            _mouseMap = new MouseMapPanel();
            _mouseMap.SetBounds(12, 12, 444, 572);
            _mouseMap.Pick = delegate(M42HotKey h) { PickMouseKey(h); };
            mouseCard.Controls.Add(_mouseMap);

            Theme.Chip save = Theme.Primary("保存到鼠标", 24, 688, 136, 34);
            save.Click += delegate { SaveKeyPageToDevice(); };
            page.Controls.Add(save);

            Theme.Chip read = Theme.Ghost("从鼠标读取", 172, 688, 124, 34);
            read.Click += delegate { RunRead(); };
            page.Controls.Add(read);

            Label note = Theme.Caption("修改后点击“保存到鼠标”；保存时会一并上传所用宏。",
                316, 696, 568, Theme.Muted, 8.6f);
            page.Controls.Add(note);

            _keyFlashDot = Theme.Caption("●", 24, 724, 12, Theme.Muted, 8f);
            _keyFlashStatus = Theme.Caption("尚未读取按键设置。", 40, 724, 844, Theme.Sub, 8.8f);
            page.Controls.Add(_keyFlashDot);
            page.Controls.Add(_keyFlashStatus);

            RefreshKeyList();
            if (_keyList.Items.Count > 0) _keyList.Items[0].Selected = true;
            return page;
        }

        private int FuncIndex()
        {
            return _keyFunc == null || _keyFunc.SelectedIndex < 0 ? 0 : _keyFunc.SelectedIndex;
        }

        private void SetFuncIndex(int i)
        {
            if (_keyFunc != null && i >= 0 && i < _keyFunc.Items.Count) _keyFunc.SelectedIndex = i;
        }

        private void SyncKeyEditor()
        {
            if (_keyValue == null) return;
            int f = FuncIndex();
            _keyValue.Visible = f == 1 || f == 2 || f == 3;
            if (_keyValueCaption != null)
            {
                _keyValueCaption.Visible = f == 1 || f == 2 || f == 3;
                _keyValueCaption.Text = f == 3 ? "宏名称" : "功能值";
            }
            Control[] mods = new Control[] { _modCaption, _modCtrl, _modShift, _modAlt, _modWin };
            foreach (Control c in mods) c.Visible = f == 2;

            // 程序化载入某个键时，具体选项由 LoadSlotToEditor 按设备记录填充；
            // 这里不能再清空并重置下拉，否则会和刚选中的宏名/键值互相覆盖。
            if (_keyFilling) return;

            PopulateEditorItems(f);
            SetEditorHint(f);
        }

        private void PopulateEditorItems(int f)
        {
            if (_keyValue == null) return;
            _keyValue.Items.Clear();

            if (f == 1)
            {
                _keyValue.Items.AddRange(new object[]
                {
                    "MOUSE_L|鼠标左键", "MOUSE_R|鼠标右键", "MOUSE_M|鼠标中键",
                    "MOUSE_X2|侧键前进", "MOUSE_X1|侧键后退",
                    "MOUSE_WU|滚轮上", "MOUSE_WD|滚轮下"
                });
                _keyValue.SelectedIndex = 0;
            }
            else if (f == 2)
            {
                _keyValue.Items.AddRange(KeyboardKeys);
                _keyValue.SelectedIndex = 0;
            }
            else if (f == 3)
            {
                PopulateMacroNameCombo(null);
            }
        }

        private void SetEditorHint(int f)
        {
            if (_keyHint == null) return;
            if (f == 1)
                _keyHint.Text = "设为指定鼠标按键。";
            else if (f == 2)
                _keyHint.Text = "设为键盘按键，可附加修饰键。";
            else if (f == 3)
                _keyHint.Text = "选择已创建的宏；可继续设置其它键，最后点击“保存到鼠标”。";
            else if (f == 4)
                _keyHint.Text = "切换灯效，建议仅用于灯效键。";
            else
                _keyHint.Text = "保持原厂默认功能。";

            if (_editingSlot == 9 && f != 3 && f != 4 && f != 0)
                _keyHint.Text = "灯效键建议使用原厂功能或鼠标宏，其它设置可能导致异常。";
        }

        private void RefreshKeyList()
        {
            if (_keyList == null) return;
            int keepSlot = _editingSlot;
            _keyList.BeginUpdate();
            _keyList.Items.Clear();
            foreach (KeyUi k in KeyUis)
            {
                string desc = "→ 原厂功能";
                if (_keyPayload != null)
                    desc = "→ " + DescribeKeySlot(k.Slot);
                ListViewItem it = new ListViewItem(k.Name + "    " + desc);
                it.Tag = k.Slot;
                _keyList.Items.Add(it);
                if (k.Slot == keepSlot) it.Selected = true;
            }
            _keyList.EndUpdate();
            if (_keyList.SelectedItems.Count == 0 && _keyList.Items.Count > 0)
                _keyList.Items[0].Selected = true;
        }

        private KeyUi FindKeyUi(int slot)
        {
            foreach (KeyUi k in KeyUis) if (k.Slot == slot) return k;
            return KeyUis[0];
        }

        private void OnKeySelected()
        {
            if (_keyFilling || _keyList.SelectedItems.Count == 0) return;
            _editingSlot = (int)_keyList.SelectedItems[0].Tag;
            KeyUi ui = FindKeyUi(_editingSlot);
            if (_mouseMap != null) _mouseMap.SetActive(ui.Hot);
            LoadSlotToEditor(_editingSlot);
        }

        private void PickMouseKey(M42HotKey hot)
        {
            int slot = -1;
            foreach (KeyUi k in KeyUis) if (k.Hot == hot) slot = k.Slot;
            if (slot < 0 || _keyList == null) return;
            foreach (ListViewItem it in _keyList.Items)
            {
                if ((int)it.Tag == slot)
                {
                    it.Selected = true;
                    it.Focused = true;
                    it.EnsureVisible();
                    break;
                }
            }
        }

        private void LoadSlotToEditor(int slot)
        {
            _keyFilling = true;
            try
            {
                _modCtrl.Checked = _modShift.Checked = _modAlt.Checked = _modWin.Checked = false;

                if (_keyPayload == null)
                {
                    SetFuncIndex(0);
                    SetEditorHint(0);
                    _keyHint.Text = "尚未读取；请先点击“从鼠标读取”。";
                    return;
                }

                int o = slot * KeyMacroProto.SlotSize;
                bool zero = true;
                for (int i = 0; i < KeyMacroProto.SlotSize; i++)
                    if (_keyPayload[o + i] != 0) zero = false;

                if (zero)
                {
                    SetFuncIndex(0);
                    SetEditorHint(0);
                    return;
                }

                byte t = _keyPayload[o];
                if (t >= KeyMacroProto.MouseLeft && t <= KeyMacroProto.MouseWheelDown)
                {
                    SetFuncIndex(1);
                    PopulateEditorItems(1);
                    SelectComboStartsWith(_keyValue, MouseCodeByType(t));
                    SetEditorHint(1);
                }
                else if (t == KeyMacroProto.TypeKeyboard)
                {
                    SetFuncIndex(2);
                    PopulateEditorItems(2);
                    byte mods = _keyPayload[o + 1];
                    _modCtrl.Checked = (mods & 1) != 0;
                    _modShift.Checked = (mods & 2) != 0;
                    _modAlt.Checked = (mods & 4) != 0;
                    _modWin.Checked = (mods & 8) != 0;
                    SelectComboExact(_keyValue, HidUsage.Name(_keyPayload[o + 2]));
                    SetEditorHint(2);
                }
                else if (t == KeyMacroProto.TypeMacro)
                {
                    int macroId = Math.Max(0, Math.Min(255, (int)_keyPayload[o + 1]));
                    SetFuncIndex(3);
                    if (_unresolvedMacroSlots.Contains(slot))
                    {
                        PopulateMacroNameCombo(null);
                        _keyHint.Text = "此宏未在本地找到，请重新选择宏并保存到鼠标。";
                    }
                    else
                    {
                        PopulateMacroNameCombo(macroId);
                        SetEditorHint(3);
                    }
                }
                else if (t == KeyMacroProto.TypeLed)
                {
                    SetFuncIndex(4);
                    SetEditorHint(4);
                }
                else
                {
                    SetFuncIndex(0);
                    SetEditorHint(0);
                    _keyHint.Text = "未识别的设置；直接重新选择功能即可替换。";
                }
            }
            finally
            {
                _keyFilling = false;
            }
        }

        private static string MouseCodeByType(byte t)
        {
            switch (t)
            {
                case KeyMacroProto.MouseLeft: return "MOUSE_L";
                case KeyMacroProto.MouseRight: return "MOUSE_R";
                case KeyMacroProto.MouseMiddle: return "MOUSE_M";
                case KeyMacroProto.MouseBack: return "MOUSE_X1";
                case KeyMacroProto.MouseForward: return "MOUSE_X2";
                case KeyMacroProto.MouseWheelUp: return "MOUSE_WU";
                case KeyMacroProto.MouseWheelDown: return "MOUSE_WD";
            }
            return "";
        }

        private static void SelectComboStartsWith(Theme.PixelCombo cb, string code)
        {
            for (int i = 0; i < cb.Items.Count; i++)
            {
                string s = Convert.ToString(cb.Items[i]);
                if (s.StartsWith(code + "|", StringComparison.OrdinalIgnoreCase) ||
                    s.Equals(code, StringComparison.OrdinalIgnoreCase)) { cb.SelectedIndex = i; return; }
            }
        }

        private static void SelectComboExact(Theme.PixelCombo cb, string text)
        {
            for (int i = 0; i < cb.Items.Count; i++)
                if (Convert.ToString(cb.Items[i]) == text) { cb.SelectedIndex = i; return; }
        }

        private byte[] BuildEditorRecord(out string error)
        {
            error = "";
            int f = FuncIndex();
            if (f == 0) return new byte[5];
            if (f == 4) return (byte[])KeyMacroProto.LedRecord.Clone();
            if (f == 3)
            {
                MacroDocument doc = SelectedMacroDocument();
                if (doc == null)
                {
                    error = "请选择宏；如列表为空，请先到“鼠标宏”页新建。";
                    return null;
                }
                return KeyMacroProto.MacroKeyRecord(doc.Id);
            }

            if (f == 1)
            {
                string item = Convert.ToString(_keyValue.SelectedItem) ?? "";
                string code = item.Split('|')[0];
                byte[] r = KeyMacroProto.MouseRecord(code);
                if (r == null) error = "不支持的鼠标按键。";
                return r;
            }

            if (f == 2)
            {
                StringBuilder spec = new StringBuilder();
                if (_modCtrl.Checked) spec.Append("CTRL+");
                if (_modShift.Checked) spec.Append("SHIFT+");
                if (_modAlt.Checked) spec.Append("ALT+");
                if (_modWin.Checked) spec.Append("WIN+");
                spec.Append(Convert.ToString(_keyValue.SelectedItem));
                byte[] r = KeyMacroProto.KeyboardRecord(spec.ToString(), out error);
                if (r == null) return new byte[5];
                return r;
            }

            error = "不支持的功能分类。";
            return null;
        }

        private string DescribeKeySlot(int slot)
        {
            int offset = slot * KeyMacroProto.SlotSize;
            if (_keyPayload != null && _keyPayload[offset] == KeyMacroProto.TypeMacro)
            {
                int macroId = _keyPayload[offset + 1];
                if (_unresolvedMacroSlots.Contains(slot))
                    return "宏（需重新选择）";

                MacroDocument doc = FindMacroById(macroId);
                if (doc != null) return doc.Name;
                return "宏（未找到）";
            }
            return KeyMacroProto.DescribeRecord(_keyPayload, offset);
        }

        /// <summary>
        /// 把设备回读键位页里的运行时宏槽号转换成本地稳定宏 Id。
        /// 没有映射或本地宏已删除时保留原始字节，并标记为未知槽，避免把槽号 1 误当成 Id=1。
        /// </summary>
        private byte[] ToEditableKeyPayload(byte[] devicePayload, string deviceKey)
        {
            byte[] localPayload = (byte[])devicePayload.Clone();
            _deviceMacroToLocal = MacroSlotMap.Load(deviceKey);
            _unresolvedMacroSlots.Clear();

            for (int slot = 0; slot < KeyMacroProto.SlotsPerFrame; slot++)
            {
                int offset = slot * KeyMacroProto.SlotSize;
                if (localPayload[offset] != KeyMacroProto.TypeMacro) continue;

                int deviceMacroId = localPayload[offset + 1];
                int localMacroId;
                if (_deviceMacroToLocal.TryGetValue(deviceMacroId, out localMacroId) &&
                    FindMacroById(localMacroId) != null)
                {
                    localPayload[offset + 1] = (byte)localMacroId;
                }
                else
                {
                    _unresolvedMacroSlots.Add(slot);
                }
            }
            return localPayload;
        }

        /// <summary>
        /// 编辑器里的每次有效选择都立即写入内存键位表；这里绝不写设备，
        /// 只有底部“保存到鼠标”才执行 A7/A8 与 Flash 写入。
        /// </summary>
        private void ApplyEditorToWorkingSlot(bool userInitiated)
        {
            if (!userInitiated || _keyFilling || _editingSlot < 0 || _keyPayload == null) return;

            string err;
            byte[] rec = BuildEditorRecord(out err);
            if (rec == null)
            {
                SetKeyStatus(err, Theme.Danger);
                return;
            }

            int offset = _editingSlot * KeyMacroProto.SlotSize;
            Array.Copy(rec, 0, _keyPayload, offset, KeyMacroProto.SlotSize);
            _unresolvedMacroSlots.Remove(_editingSlot);

            if (_keyList != null)
            {
                foreach (ListViewItem item in _keyList.Items)
                {
                    if ((int)item.Tag == _editingSlot)
                    {
                        KeyUi ui = FindKeyUi(_editingSlot);
                        item.Text = ui.Name + "    → " + DescribeKeySlot(_editingSlot);
                        break;
                    }
                }
            }

            SetKeyStatus("已修改；点击“保存到鼠标”生效。", Theme.Warn);
        }

        private void ResetCurrentKeyToDefault()
        {
            if (_editingSlot < 0) return;
            if (_keyPayload == null)
            {
                PixelDialog.Show(this, "请先点击“从鼠标读取”。", "M42 Controller");
                return;
            }

            SetFuncIndex(0);
            SyncKeyEditor();
            ApplyEditorToWorkingSlot(true);
        }

        private void SetKeyStatus(string text, Color color)
        {
            if (_keyFlashStatus != null) _keyFlashStatus.Text = text;
            if (_keyFlashDot != null) _keyFlashDot.ForeColor = color;
        }

        private void SaveKeyPageToDevice()
        {
            if (!EnsureMousePresent()) return;
            if (_keyPayload == null || _keyPayload.Length != KeyMacroProto.PayloadLength)
            {
                PixelDialog.Show(this, "请先点击“从鼠标读取”。", "M42 Controller");
                return;
            }

            string macroSummary, macroWarning, macroError;
            Dictionary<int, int> localToDevice;
            Dictionary<int, byte[]> macros = BuildReferencedMacroUploads(
                _keyPayload, out localToDevice, out macroSummary, out macroWarning, out macroError);
            if (macros == null)
            {
                PixelDialog.Show(this, macroError, "保存失败");
                return;
            }

            if (macros.Count > 0 && (_snap == null || !_snap.HasConfig || _snap.ConfigData57 == null ||
                _snap.ConfigData57.Length != 57))
            {
                PixelDialog.Show(this, "数据不完整，请重新点击“从鼠标读取”。", "M42 Controller");
                return;
            }

            string confirm = "将写入按键设置。是否继续？";
            if (macros.Count > 0)
                confirm = "将写入按键设置，并上传以下宏：\n" + macroSummary +
                          "\n\n是否继续？";
            if (!string.IsNullOrEmpty(macroWarning))
                confirm += "\n\n注意：" + macroWarning;

            if (PixelDialog.Show(this, confirm, "保存到鼠标", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            // UI 镜像继续使用本地稳定宏 ID；真正发给鼠标的帧使用本次顺序分配的设备槽号。
            byte[] localPayload = (byte[])_keyPayload.Clone();
            byte[] wirePayload = (byte[])localPayload.Clone();
            for (int slot = 0; slot < KeyMacroProto.SlotsPerFrame; slot++)
            {
                int offset = slot * KeyMacroProto.SlotSize;
                if (wirePayload[offset] != KeyMacroProto.TypeMacro) continue;

                int localId = wirePayload[offset + 1];
                int deviceId;
                if (localToDevice.TryGetValue(localId, out deviceId))
                    wirePayload[offset + 1] = (byte)deviceId;
            }

            byte[] configData57 = null;
            if (macros.Count > 0)
                configData57 = (byte[])_snap.ConfigData57.Clone();

            Run(macros.Count > 0 ? "保存按键并上传宏…" : "保存按键…", delegate(DeviceSession s)
            {
                if (macros.Count > 0)
                {
                    if (!s.ResetMacroStore())
                        throw new InvalidOperationException("宏上传失败，请重试。");

                    foreach (KeyValuePair<int, byte[]> item in macros)
                    {
                        if (!s.UploadMacro(item.Key, item.Value))
                            throw new InvalidOperationException("宏上传失败，请重试。");
                    }

                    if (!s.CommitFullConfig1(configData57))
                        throw new InvalidOperationException("保存按键设置失败，请重试。");
                }

                if (!s.SaveKeyPage(wirePayload))
                    throw new InvalidOperationException("保存按键设置失败，请重试。");
            }, delegate
            {
                Dictionary<int, int> deviceToLocal = new Dictionary<int, int>();
                Dictionary<int, string> deviceNames = new Dictionary<int, string>();
                foreach (KeyValuePair<int, int> pair in localToDevice)
                {
                    int localId = pair.Key;
                    int deviceId = pair.Value;
                    deviceToLocal[deviceId] = localId;
                    MacroDocument doc = FindMacroById(localId);
                    deviceNames[deviceId] = doc != null ? doc.Name : ("宏 #" + localId);
                }
                MacroSlotMap.Save(MacroSlotMap.DeviceKey(_dev != null ? _dev.Info : null),
                    deviceToLocal, deviceNames);
                _deviceMacroToLocal = deviceToLocal;
                _unresolvedMacroSlots.Clear();

                if (_snap != null)
                {
                    _snap.HasKeys = true;
                    _snap.KeyPayload = (byte[])localPayload.Clone();
                }
                SetKeyStatus(macros.Count > 0
                    ? "按键设置和宏已保存。"
                    : "按键设置已保存。", Theme.Ok);
            });
        }

        // ------------------------------------------------------------
        // CPI 页
        // ------------------------------------------------------------
        private Panel BuildCpiPage()
        {
            Panel page = NewPage();
            AddTitle(page, "CPI 挡位", "设置 8 个挡位的 CPI，并选择当前生效挡。");

            Theme.CardPanel c = Theme.Card(page, 24, 88, 860, 330, "CPI 设置");
            c.Caption = "修改后自动保存";

            for (int i = 0; i < 8; i++)
            {
                int y = 48 + i * 30;
                Label tag = Theme.Label("第 " + (i + 1) + " 挡", 20, y + 4, 54);
                c.Controls.Add(tag);

                Theme.NumberBox n = Theme.Number(c, 78, y, 96, 26);
                n.Minimum = 0;
                n.Maximum = 16000;
                n.Increment = 50;
                n.Value = CpiProto.DefaultCpiValues[i];
                n.ValueChanged += delegate { ScheduleCpiApply(); };
                _cpiNums[i] = n;

                CheckBox en = Theme.Check("启用", 184, y + 1, 70);
                en.Checked = true;
                en.CheckedChanged += delegate { ScheduleCpiApply(); };
                c.Controls.Add(en);
                _cpiEn[i] = en;
            }

            c.Controls.Add(Theme.FieldLabel("生效挡", 300, 52, 60));
            _cpiActive = Theme.Select(360, 46, 120, 30);
            for (int i = 1; i <= 8; i++) _cpiActive.Items.Add("第 " + i + " 挡");
            _cpiActive.SelectedIndex = 1;
            _cpiActive.SelectedIndexChanged += delegate { ScheduleCpiApply(); };
            c.Controls.Add(_cpiActive);

            _cpiSummary = Theme.Hint("读取鼠标后显示当前设置。", 300, 92, 520);
            _cpiSummary.Height = 44;
            c.Controls.Add(_cpiSummary);

            c.Controls.Add(Theme.Hint("至少启用一个挡位。", 300, 142, 520));
            c.Controls.Add(Theme.Hint("每个挡位可单独设置 CPI 并启用或禁用。", 300, 164, 520));
            c.Controls.Add(Theme.Hint("停止操作约 0.4 秒后自动写入。", 300, 186, 520));

            Theme.Chip read = Theme.Ghost("从鼠标读取", 300, 270, 124, 34);
            read.Click += delegate { RunRead(); };
            c.Controls.Add(read);

            Label autoHint = Theme.Hint("写入期间请勿切换页面或拔插鼠标。", 438, 278, 390);
            autoHint.Height = 24;
            c.Controls.Add(autoHint);

            Theme.CardPanel colorCard = Theme.Card(page, 24, 424, 860, 112, "CPI 指示灯颜色");
            for (int i = 0; i < CpiColorFirmware.SlotCount; i++)
            {
                int slot = i;
                Theme.SwatchButton b = new Theme.SwatchButton();
                b.SetBounds(20 + i * 48, 44, 36, 32);
                b.Text = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                b.Font = Theme.FB(8.5f);
                b.Click += delegate { EditCpiColor(slot); };
                colorCard.Controls.Add(b);
                _cpiColorButtons[i] = b;
            }

            Label brightCaption = Theme.FieldLabel("整体亮度", 424, 53, 64);
            colorCard.Controls.Add(brightCaption);
            _cpiBright = Theme.Number(colorCard, 492, 47, 72, 28);
            _cpiBright.Minimum = 10;
            _cpiBright.Maximum = 100;
            _cpiBright.Increment = 5;
            _cpiFilling = true;
            _cpiBright.Value = _settings.SlotBright;
            _cpiFilling = false;
            _cpiBright.ValueChanged += delegate
            {
                if (_cpiFilling) return;
                _settings.SlotBright = AppSettings.ClampBright((int)_cpiBright.Value);
                _settings.Save();
                _cpiColorsDirty = true;
                UpdateCpiColorState();
            };

            Theme.Chip buildOnly = Theme.Ghost("生成固件包", 590, 45, 104, 32);
            buildOnly.Click += delegate { BuildCpiColorPackage(false); };
            colorCard.Controls.Add(buildOnly);

            Theme.Chip buildFlash = Theme.Primary("生成固件并刷写", 704, 45, 136, 32);
            buildFlash.Click += delegate { BuildCpiColorPackage(true); };
            colorCard.Controls.Add(buildFlash);

            _cpiColorState = Theme.Hint("", 20, 84, 820);
            colorCard.Controls.Add(_cpiColorState);
            RefreshCpiColorButtons();

            Theme.CardPanel warn = Theme.Card(page, 24, 544, 860, 178, "使用说明");
            Label text = new Label();
            text.SetBounds(20, 40, 820, 132);
            text.BackColor = Color.Transparent;
            text.ForeColor = Theme.Sub;
            text.Font = Theme.F(8.2f);
            text.Text =
                "1. CPI 设置修改后自动写入鼠标。\r\n" +
                "2. 指示灯颜色修改后，点击“生成固件并刷写”写入鼠标。\r\n" +
                "3. 仅需生成文件时点击“生成固件包”，不会写入鼠标。";
            warn.Controls.Add(text);
            return page;
        }

        private Color CpiConfiguredColor(int slot)
        {
            if (_settings.SlotColors != null && slot >= 0 && slot < _settings.SlotColors.Length)
                return Color.FromArgb(_settings.SlotColors[slot]);
            return CpiColorFirmware.StockColors()[slot];
        }

        private Color CpiWriteColor(int slot)
        {
            Color c = CpiConfiguredColor(slot);
            int scaled = AppSettings.ScaleColor(c.ToArgb() & 0xFFFFFF, _settings.SlotBright);
            return Color.FromArgb(scaled);
        }

        private void RefreshCpiColorButtons()
        {
            if (_cpiColorButtons == null) return;
            for (int i = 0; i < _cpiColorButtons.Length; i++)
            {
                if (_cpiColorButtons[i] == null) continue;
                Color c = Theme.LedToScreen(CpiConfiguredColor(i));
                _cpiColorButtons[i].BackColor = c;
                int luminance = (c.R * 299 + c.G * 587 + c.B * 114) / 1000;
                _cpiColorButtons[i].ForeColor = luminance > 145 ? Color.FromArgb(48, 48, 48) : Color.White;
                _cpiColorButtons[i].BorderColor = Theme.Line;
            }
            UpdateCpiColorState();
        }

        private void UpdateCpiColorState()
        {
            if (_cpiColorState == null) return;
            string state = _cpiColorsDirty ? "配色已修改，需生成并刷写。" : "配色已就绪。";
            _cpiColorState.Text = "点击色块编辑；亮度 " + AppSettings.ClampBright(_settings.SlotBright) +
                "%。" + state + " 输出：" + CpiColorFirmware.OutDir;
        }

        private void EditCpiColor(int slot)
        {
            Color result;
            if (!CpiColorDialog.Pick(this, slot, CpiConfiguredColor(slot), out result)) return;
            if (_settings.SlotColors == null || _settings.SlotColors.Length != CpiColorFirmware.SlotCount)
                _settings.SlotColors = AppSettings.DefaultSlotColors();
            _settings.SlotColors[slot] = result.ToArgb() & 0xFFFFFF;
            _settings.Save();
            _cpiColorsDirty = true;
            RefreshCpiColorButtons();
        }

        private void CommitCpiBrightnessInput()
        {
            if (_cpiBright == null || _settings == null) return;

            // “生成固件并刷写”是自定义按钮，点击它不一定让 NumericUpDown 失去焦点；
            // 用户键入数字后直接点按钮时，Box.Value 可能仍是旧值。生成前直接提交文本。
            decimal parsed;
            bool valid = decimal.TryParse(_cpiBright.Box.Text, NumberStyles.Integer,
                CultureInfo.CurrentCulture, out parsed);
            if (!valid)
                valid = decimal.TryParse(_cpiBright.Box.Text, NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out parsed);

            int brightness = valid
                ? AppSettings.ClampBright((int)Math.Round(parsed, MidpointRounding.AwayFromZero))
                : AppSettings.ClampBright(_settings.SlotBright);

            _cpiFilling = true;
            try { _cpiBright.Value = brightness; }
            finally { _cpiFilling = false; }

            if (_settings.SlotBright != brightness)
            {
                _settings.SlotBright = brightness;
                _settings.Save();
                _cpiColorsDirty = true;
                UpdateCpiColorState();
            }
        }

        private void BuildCpiColorPackage(bool flashNow)
        {
            // “生成固件并刷写”需要直接操作鼠标；未插入（或插入的是 Infinity One）时不要先生成/询问再失败。
            if (flashNow && !EnsureMousePresent()) return;

            CommitCpiBrightnessInput();

            string baseDir = CpiColorFirmware.FindBaseDir();
            if (baseDir == null)
            {
                PixelDialog.Show(this, "缺少固件文件，请确认软件目录完整。",
                    "CPI 颜色固件", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Color[] colors = new Color[CpiColorFirmware.SlotCount];
            for (int i = 0; i < colors.Length; i++) colors[i] = CpiWriteColor(i);

            string outDir = CpiColorFirmware.OutDir;
            string error;
            if (!CpiColorFirmware.Build(baseDir, outDir, colors, out error, _settings.SlotBright))
            {
                PixelDialog.Show(this, error, "生成失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _cpiColorsDirty = false;
            UpdateCpiColorState();

            if (!flashNow)
            {
                try { System.Diagnostics.Process.Start("explorer.exe", "\"" + outDir + "\""); } catch { }
                PixelDialog.Show(this, "固件包已生成：\n" + outDir + "\n\n需要写入鼠标时，请点击“生成固件并刷写”。",
                    "CPI 颜色固件", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string workerError;
            if (!FirmwareFlasher.IsWorkerAvailable(out workerError))
            {
                PixelDialog.Show(this, workerError, "内置刷写模块缺失", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (_working)
            {
                PixelDialog.Show(this, "当前正在读写鼠标，请稍后再刷写。",
                    "生成固件并刷写", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (PixelDialog.Show(this,
                "将按当前指示灯配色生成固件并写入鼠标。\n亮度：" + _settings.SlotBright.ToString(CultureInfo.InvariantCulture) +
                "%\n输出：" + outDir + "\n\n刷写期间请勿拔插鼠标、关闭驱动或让电脑休眠。是否继续？",
                "生成固件并刷写", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            _flashingFirmware = true;
            if (_cpiApplyTimer != null) _cpiApplyTimer.Stop();
            int? exitCode = null;
            try
            {
                // 刷写辅助进程需要独占完成“应用复位 → Bootloader 枚举 → OTA”流程；先释放本程序句柄。
                try { if (_dev.IsOpen) _dev.Close(); } catch { }
                try
                {
                    foreach (System.Diagnostics.Process p in
                        System.Diagnostics.Process.GetProcessesByName(CpiColorFirmware.UpdaterProcessName))
                    {
                        try { p.Kill(); } catch { }
                    }
                }
                catch { }

                if (_stRead != null) _stRead.Text = "配置 · 正在刷写固件";
                try
                {
                    exitCode = FirmwareFlasher.Run(this, outDir);
                }
                catch (Exception ex)
                {
                    PixelDialog.Show(this, "无法启动内置刷写模块：" + ex.Message, "CPI 颜色固件",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                _flashingFirmware = false;
            }

            if (_stRead != null)
            {
                _stRead.Text = exitCode == 0 ? "配置 · 固件刷写完成，等待设备重新连接" : "配置 · 固件刷写未完成";
            }
        }

        private void ScheduleCpiApply()
        {
            if (_flashingFirmware || _cpiFilling || _snap == null || !_snap.HasConfig) return;
            _cpiDirty = true;
            if (_cpiApplyTimer == null) return;
            _cpiApplyTimer.Stop();
            _cpiApplyTimer.Start();
        }

        private void CpiApplyTimerTick(object sender, EventArgs e)
        {
            _cpiApplyTimer.Stop();
            if (!_cpiDirty || _cpiFilling || _flashingFirmware) return;
            if (_working)
            {
                // 读取或上一次写入尚未结束，稍后复用同一批界面值再提交，避免 Run 直接丢请求。
                _cpiApplyTimer.Start();
                return;
            }
            ApplyCpi();
        }

        private void ApplyCpi()
        {
            if (_snap == null || !_snap.HasConfig)
            {
                // CPI 改动本身就是要自动写入鼠标的操作；未插入时同样统一提示。
                EnsureMousePresent();
                return;
            }
            int[] cpis = new int[8];
            byte mask = 0;
            for (int i = 0; i < 8; i++)
            {
                cpis[i] = (int)_cpiNums[i].Value;
                if (_cpiEn[i].Checked) mask |= (byte)(1 << i);
            }
            if (mask == 0)
            {
                _cpiDirty = false;
                PixelDialog.Show(this, "至少启用一个挡位，已恢复为读取时的设置。", "CPI 挡位",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                FillSnapshot();
                return;
            }
            int active = Math.Max(0, Math.Min(7, _cpiActive.SelectedIndex));
            M42Snapshot before = _snap;
            byte[] original = before.ConfigBlock;
            byte[] originalData57 = before.ConfigData57;
            int ledEffect = before.HasLed ? before.LedEffect : -1;
            int ledSpeed = before.HasLed ? before.LedSpeed : -1;
            int ledBrightness = before.HasLed ? before.LedBrightness : -1;
            byte[] ledPalette = before.LedPalette;
            _cpiDirty = false;
            Run("保存 CPI…", delegate(DeviceSession s)
            {
                _snap = s.ApplyCpi(cpis, active, mask, original,
                    originalData57, ledEffect, ledSpeed, ledBrightness, ledPalette);
            }, delegate { FillConfigUi(_snap, false); });
        }

        // ------------------------------------------------------------
        // 鼠标参数页
        // ------------------------------------------------------------
        private Panel BuildParametersPage()
        {
            Panel page = NewPage();
            AddTitle(page, "鼠标参数", "设置传感器、按键响应、平滑控制和直线修正。");

            // 卡片 1：传感器与算法开关
            Theme.CardPanel sensorCard = Theme.Card(page, 24, 88, 860, 316, "传感器");
            sensorCard.Caption = "保存后立即生效";

            sensorCard.Controls.Add(Theme.FieldLabel("静默高度", 34, 62, 90));
            _lodCombo = Theme.Select(130, 56, 170, 32);
            _lodCombo.Items.AddRange(new object[]
            {
                "低",
                "中",
                "高"
            });
            _lodCombo.SelectedIndex = 0;
            sensorCard.Controls.Add(_lodCombo);
            Label lodHint = Theme.Hint("选择感应高度。", 130, 92, 240);
            sensorCard.Controls.Add(lodHint);
            Label rateHint = Theme.Hint("回报率请通过鼠标实体开关切换。", 450, 62, 370);
            sensorCard.Controls.Add(rateHint);

            Panel sensorDivider = new Panel();
            sensorDivider.SetBounds(34, 134, 792, 1);
            sensorDivider.BackColor = Theme.Line;
            sensorCard.Controls.Add(sensorDivider);

            Label smoothTitle = Theme.FieldLabel("平滑控制", 34, 156, 300);
            smoothTitle.Font = Theme.FB(10f);
            smoothTitle.ForeColor = Theme.Text;
            sensorCard.Controls.Add(smoothTitle);
            Label smoothDesc = Theme.Hint("开启可减少小幅抖动。", 34, 184, 700);
            sensorCard.Controls.Add(smoothDesc);
            _smoothCheck = (Theme.PixelCheck)Theme.Check("", 812, 152, 28);
            sensorCard.Controls.Add(_smoothCheck);

            Label lineTitle = Theme.FieldLabel("直线修正", 34, 234, 300);
            lineTitle.Font = Theme.FB(10f);
            lineTitle.ForeColor = Theme.Text;
            sensorCard.Controls.Add(lineTitle);
            Label lineDesc = Theme.Hint("开启可改善横竖移动的直线度。", 34, 262, 700);
            sensorCard.Controls.Add(lineDesc);
            _lineCheck = (Theme.PixelCheck)Theme.Check("", 812, 230, 28);
            sensorCard.Controls.Add(_lineCheck);

            // 卡片 2：按键响应时间
            Theme.CardPanel algoCard = Theme.Card(page, 24, 426, 860, 220, "按键响应");
            algoCard.Caption = "保存后立即生效";

            algoCard.Controls.Add(Theme.FieldLabel("按键响应时间", 34, 78, 120));
            _responseSlider = new TickSlider();
            _responseSlider.SetBounds(170, 74, 470, 62);
            _responseSlider.Minimum = 0;
            _responseSlider.Maximum = CpiProto.ResponseLevelMax;
            _responseSlider.Value = 5;
            _responseSlider.TickLabelFormat = delegate(int level) { return CpiProto.ResponseLevelToMs(level).ToString(); };
            _responseSlider.ValueChanged += delegate { UpdateResponseText(); };
            algoCard.Controls.Add(_responseSlider);

            _responseValue = Theme.Hint("12 ms", 664, 78, 120);
            _responseValue.Font = Theme.FB(12f);
            _responseValue.ForeColor = Theme.Accent;
            algoCard.Controls.Add(_responseValue);
            Label responseHint = Theme.Hint("范围 2–16 ms，共 8 档。", 170, 142, 320);
            algoCard.Controls.Add(responseHint);

            // 页面底部操作区（卡片外，与“按键设置”页一致）
            Theme.Chip apply = Theme.Primary("保存到鼠标", 24, 688, 136, 34);
            apply.Click += delegate { ApplyMouseParameters(); };
            page.Controls.Add(apply);

            Theme.Chip read = Theme.Ghost("从鼠标读取", 172, 688, 124, 34);
            read.Click += delegate { RunRead(); };
            page.Controls.Add(read);

            Label writeHint = Theme.Caption("保存后可点击“从鼠标读取”核对。", 316, 696, 568, Theme.Muted, 8.6f);
            page.Controls.Add(writeHint);
            return page;
        }

        private void UpdateResponseText()
        {
            if (_responseValue != null && _responseSlider != null)
                _responseValue.Text = CpiProto.ResponseLevelToMs(_responseSlider.Value) + " ms";
        }

        private void ApplyMouseParameters()
        {
            if (!EnsureMousePresent()) return;
            if (_snap == null || !_snap.HasConfig || _snap.ConfigBlock == null)
            {
                PixelDialog.Show(this, "请先点击“从鼠标读取”。", "M42 Controller");
                return;
            }

            int[] lodCodes = { CpiProto.LodLowCode, CpiProto.LodMidCode, CpiProto.LodHighCode };
            int lodIndex = Math.Max(0, Math.Min(2, _lodCombo.SelectedIndex));
            bool smooth = _smoothCheck != null && _smoothCheck.Checked;
            bool line = _lineCheck != null && _lineCheck.Checked;
            int? report = null; // 回报率交给鼠标实体开关；null 表示读-改-写时保留原字节。
            int? lod = lodCodes[lodIndex];
            int? debounce = _responseSlider.Value;

            if (PixelDialog.Show(this,
                "将写入静默高度、按键响应时间、平滑控制和直线修正。是否继续？",
                "保存到鼠标", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            int active = Math.Max(0, Math.Min(7, _snap.ActiveSlot));
            int cpi = 0;
            if (_snap.Cpi != null && active < _snap.Cpi.Length) cpi = _snap.Cpi[active];

            M42Snapshot before = _snap;
            byte[] original = before.ConfigBlock;
            byte[] originalData57 = before.ConfigData57;
            int ledEffect = before.HasLed ? before.LedEffect : -1;
            int ledSpeed = before.HasLed ? before.LedSpeed : -1;
            int ledBrightness = before.HasLed ? before.LedBrightness : -1;
            byte[] ledPalette = before.LedPalette;
            Run("写入鼠标参数…", delegate(DeviceSession s)
            {
                _snap = s.ApplyMouseParameters(original, active, cpi, report, lod, debounce,
                    originalData57, ledEffect, ledSpeed, ledBrightness, ledPalette,
                    null, line, smooth);
            }, delegate
            {
                FillConfigUi(_snap, false);
            });
        }

        private void FillParameterUi(M42Snapshot x)
        {
            if (_lodCombo == null || x == null || x.ConfigBlock == null) return;
            _paramFilling = true;
            try
            {
                byte[] b = x.ConfigBlock;
                int lod = CpiProto.GetLodCode(b);
                if (lod == CpiProto.LodMidCode) _lodCombo.SelectedIndex = 1;
                else if (lod == CpiProto.LodHighCode) _lodCombo.SelectedIndex = 2;
                else _lodCombo.SelectedIndex = 0;

                int db = CpiProto.GetDebounceLevel(b);
                _responseSlider.Value = Math.Max(0, Math.Min(CpiProto.ResponseLevelMax, db));
                UpdateResponseText();

                bool smooth = CpiProto.GetRippleControl(b);
                bool line = CpiProto.GetLineCorrection(b);
                if (_smoothCheck != null) _smoothCheck.Checked = smooth;
                if (_lineCheck != null) _lineCheck.Checked = line;
            }
            finally { _paramFilling = false; }
        }

        // ------------------------------------------------------------
        // 宏页
        // ------------------------------------------------------------
        private Panel BuildMacroPage()
        {
            Panel page = NewPage();
            AddTitle(page, "鼠标宏", "创建、录制和编辑宏；在“按键设置”中选择宏并保存到鼠标。");

            // 左：宏列表
            Theme.CardPanel macroCard = Theme.Card(page, 24, 88, 212, 590, "宏列表");
            _macroList = new ListBox();
            _macroList.SetBounds(18, 44, 176, 430);
            Theme.ModernListBox(_macroList);
            _macroList.ForeColor = Theme.Text;
            _macroList.Font = Theme.F(9f);
            _macroList.FormattingEnabled = true;
            _macroList.Format += delegate(object s, ListControlConvertEventArgs fe)
            {
                MacroDocument d = fe.ListItem as MacroDocument;
                if (d != null) fe.Value = d.Name;
            };
            _macroList.SelectedIndexChanged += MacroListSelected;
            macroCard.Controls.Add(_macroList);

            Theme.Chip newMacro = Theme.Ghost("新建", 18, 482, 54, 28);
            newMacro.Click += delegate { CreateMacro(); };
            macroCard.Controls.Add(newMacro);
            Theme.Chip renameMacro = Theme.Ghost("重命名", 78, 482, 54, 28);
            renameMacro.Click += delegate { RenameMacro(); };
            macroCard.Controls.Add(renameMacro);
            Theme.Chip deleteMacro = Theme.Ghost("删除", 138, 482, 54, 28);
            deleteMacro.Click += delegate { DeleteMacro(); };
            macroCard.Controls.Add(deleteMacro);
            Label macroHint = Theme.Hint("右键宏条目可新建、重命名、删除、导入或导出。", 18, 520, 176);
            macroHint.Height = 42;
            macroCard.Controls.Add(macroHint);

            ContextMenuStrip macroMenu = new ContextMenuStrip();
            macroMenu.Items.Add("新建宏", null, delegate { CreateMacro(); });
            macroMenu.Items.Add("重命名", null, delegate { RenameMacro(); });
            macroMenu.Items.Add("删除", null, delegate { DeleteMacro(); });
            macroMenu.Items.Add(new ToolStripSeparator());
            macroMenu.Items.Add("批量导入…", null, delegate { ImportMacro(); });
            macroMenu.Items.Add("导出当前宏…", null, delegate { ExportMacro(); });
            PixelMenuRenderer.Style(macroMenu);
            _macroList.ContextMenuStrip = macroMenu;

            // 中：按键事件列表
            Theme.CardPanel eventCard = Theme.Card(page, 248, 88, 330, 590, "按键事件");
            _eventList = new ListBox();
            _eventList.SetBounds(18, 44, 294, 386);
            Theme.ModernListBox(_eventList);
            _eventList.ForeColor = Theme.Text;
            _eventList.Font = Theme.F(9f);
            _eventList.DoubleClick += delegate { EditSelectedEvent(); };
            eventCard.Controls.Add(_eventList);

            Theme.Chip addAction = Theme.Primary("新增", 18, 440, 68, 28);
            addAction.Click += delegate { AddEditedEvent(); };
            eventCard.Controls.Add(addAction);
            Theme.Chip editEvent = Theme.Ghost("编辑", 94, 440, 64, 28);
            editEvent.Click += delegate { EditSelectedEvent(); };
            eventCard.Controls.Add(editEvent);
            Theme.Chip deleteEvent = Theme.Ghost("删除", 166, 440, 64, 28);
            deleteEvent.Click += delegate { DeleteSelectedEvent(); };
            eventCard.Controls.Add(deleteEvent);
            Theme.Chip clearEvents = Theme.Ghost("清空", 238, 440, 74, 28);
            clearEvents.Click += delegate { ClearEvents(); };
            eventCard.Controls.Add(clearEvents);

            _delayMs = Theme.Number(eventCard, 18, 482, 72, 28);
            _delayMs.Minimum = 1;
            _delayMs.Maximum = 65535;
            _delayMs.Value = 50;
            Theme.Chip addDelay = Theme.Ghost("快速插延时", 98, 481, 96, 30);
            addDelay.Click += delegate { AddDelayEvent(); };
            eventCard.Controls.Add(addDelay);
            Label eventHint = Theme.Hint("双击事件可编辑；新增事件插入到选中项之后。", 18, 518, 294);
            eventHint.Height = 42;
            eventCard.Controls.Add(eventHint);

            // 右：录制与循环选项
            Theme.CardPanel optCard = Theme.Card(page, 592, 88, 292, 590, "录制 / 循环");
            AddOptionRow(optCard, "自动插入延时", 48, out _autoDelay);
            AddOptionRow(optCard, "循环直到按键松开", 88, out _loopRelease);
            AddOptionRow(optCard, "循环直到该按键再次按下", 128, out _loopAgain);
            AddOptionRow(optCard, "指定循环次数", 168, out _loopCount);

            _mcCount = Theme.Number(optCard, 20, 210, 118, 30);
            _mcCount.Minimum = 1;
            _mcCount.Maximum = 65535;
            _mcCount.Value = 1;
            optCard.Controls.Add(Theme.Hint("( 1 ~ 65535 )", 148, 216, 120));

            _recordButton = Theme.Primary("开始录制宏", 20, 258, 252, 38);
            _recordButton.Click += delegate { ToggleRecording(); };
            _recordButton.MouseDown += delegate(object s, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Left && _recorder.IsRunning)
                    _recorder.SuppressLeftClick();
            };
            optCard.Controls.Add(_recordButton);

            Label optHint = Theme.Hint(
                "点击“开始录制宏”后操作鼠标或键盘，完成后点击“停止录制宏”。\r\n\r\n" +
                "循环方式为单选，至少保留一种。",
                20, 314, 252);
            optHint.Height = 150;
            optCard.Controls.Add(optHint);

            Panel statusLine = new Panel();
            statusLine.SetBounds(20, 478, 252, 1);
            statusLine.BackColor = Theme.LineSoft;
            optCard.Controls.Add(statusLine);

            _mcStatus = Theme.Hint("宏自动保存在本地；请到“按键设置”中选择并保存到鼠标。", 20, 494, 252);
            _mcStatus.Height = 76;
            optCard.Controls.Add(_mcStatus);

            WireMacroOptions();
            ReloadMacroLibrary();
            return page;
        }

        private static void AddOptionRow(Control parent, string text, int y, out Theme.PixelCheck check)
        {
            Label label = Theme.FieldLabel(text, 20, y + 3, 218);
            label.Font = Theme.F(9f);
            parent.Controls.Add(label);
            check = (Theme.PixelCheck)Theme.Check("", 244, y - 2, 28);
            check.Text = "";
            parent.Controls.Add(check);
        }

        private MacroDocument CurrentMacro
        {
            get { return _macroList == null ? null : _macroList.SelectedItem as MacroDocument; }
        }

        private string MacroPath(MacroDocument doc)
        {
            return Path.Combine(_macroDir, doc.Name + ".m42macro");
        }

        private int AllocateMacroId()
        {
            HashSet<int> used = new HashSet<int>();
            foreach (MacroDocument d in _macroDocs)
                if (d != null && d.Id >= 1 && d.Id <= 254) used.Add(d.Id);
            for (int id = 1; id <= 254; id++)
                if (!used.Contains(id)) return id;
            throw new InvalidOperationException("宏数量已达上限。");
        }

        private void EnsureMacroIds()
        {
            HashSet<int> used = new HashSet<int>();
            foreach (MacroDocument doc in _macroDocs)
            {
                if (doc == null) continue;
                if (doc.Id < 1 || doc.Id > 254 || used.Contains(doc.Id))
                {
                    doc.Id = AllocateMacroId();
                    try { doc.Save(MacroPath(doc)); } catch { }
                }
                used.Add(doc.Id);
            }
        }

        private void EnsureMacroLibraryLoaded()
        {
            if (_macroDocs.Count > 0 || string.IsNullOrEmpty(_macroDir) ||
                !Directory.Exists(_macroDir))
                return;

            string[] files = Directory.GetFiles(_macroDir, "*.m42macro");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                try
                {
                    MacroDocument doc = MacroDocument.Load(file);
                    if (doc != null) _macroDocs.Add(doc);
                }
                catch { }
            }
        }

        private MacroDocument FindMacroById(int id)
        {
            EnsureMacroLibraryLoaded();
            foreach (MacroDocument d in _macroDocs)
                if (d != null && d.Id == id) return d;
            return null;
        }

        private MacroDocument FindMacroByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (MacroDocument d in _macroDocs)
                if (d != null && string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase)) return d;
            return null;
        }

        private void ReloadMacroLibrary()
        {
            if (_macroList == null) return;
            _macroLoading = true;
            try
            {
                _macroList.Items.Clear();
                _macroDocs.Clear();
                if (!Directory.Exists(_macroDir)) Directory.CreateDirectory(_macroDir);
                string[] files = Directory.GetFiles(_macroDir, "*.m42macro");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (string f in files)
                {
                    MacroDocument doc = null;
                    try { doc = MacroDocument.Load(f); }
                    catch { }
                    if (doc != null)
                    {
                        _macroDocs.Add(doc);
                        _macroList.Items.Add(doc);
                    }
                }

                EnsureMacroIds();

                if (_macroList.Items.Count == 0)
                {
                    MacroDocument sample = new MacroDocument();
                    sample.Name = "连点示例";
                    sample.Id = AllocateMacroId();
                    sample.AutoDelay = true;
                    sample.Trigger = "count";
                    sample.Count = 5;
                    sample.Events.Add(new MacroEventItem("M", "down", "L", 0));
                    sample.Events.Add(new MacroEventItem("M", "up", "L", 40));
                    sample.Events.Add(new MacroEventItem("D", "delay", "60", 0));
                    sample.Save(MacroPath(sample));
                    _macroDocs.Add(sample);
                    _macroList.Items.Add(sample);
                }
                _macroList.SelectedIndex = 0;
                LoadMacroToUi(CurrentMacro);
                RefreshMacroNameCombo();

                // 宏改名、导入或删除后，键位列表里的宏名称也要同步刷新。
                if (_keyPayload != null) RefreshKeyList();
            }
            finally { _macroLoading = false; }
        }

        private void MacroListSelected(object sender, EventArgs e)
        {
            if (_macroLoading) return;
            LoadMacroToUi(CurrentMacro);
        }

        private void LoadMacroToUi(MacroDocument doc)
        {
            _macroLoading = true;
            try
            {
                _macroEvents = doc == null ? new List<MacroEventItem>() : doc.Events;
                RefreshEventList();
                if (doc == null) return;
                _autoDelay.Checked = doc.AutoDelay;
                _loopRelease.Checked = doc.Trigger == "release";
                _loopAgain.Checked = doc.Trigger == "again";
                _loopCount.Checked = doc.Trigger == "count";
                _mcCount.Value = Math.Max(1, Math.Min(65535, doc.Count));
                _mcCount.Enabled = doc.Trigger == "count";
            }
            finally { _macroLoading = false; }
        }

        private void RefreshEventList()
        {
            if (_eventList == null) return;
            int selected = _eventList.SelectedIndex;
            _eventList.BeginUpdate();
            _eventList.Items.Clear();
            foreach (MacroEventItem ev in _macroEvents)
                _eventList.Items.Add(ev.Display);
            if (_eventList.Items.Count > 0)
                _eventList.SelectedIndex = Math.Max(0, Math.Min(_eventList.Items.Count - 1, selected));
            _eventList.EndUpdate();
        }

        private void SaveCurrentMacro()
        {
            MacroDocument doc = CurrentMacro;
            if (doc == null || string.IsNullOrEmpty(_macroDir)) return;
            try { doc.Save(MacroPath(doc)); }
            catch (Exception ex) { SetMacroStatus("宏保存失败：" + ex.Message, false); }
        }

        private void WireMacroOptions()
        {
            _autoDelay.CheckedChanged += delegate
            {
                if (_macroLoading || CurrentMacro == null) return;
                CurrentMacro.AutoDelay = _autoDelay.Checked;
                SaveCurrentMacro();
            };
            _loopRelease.CheckedChanged += delegate { OnTriggerChanged("release", _loopRelease); };
            _loopAgain.CheckedChanged += delegate { OnTriggerChanged("again", _loopAgain); };
            _loopCount.CheckedChanged += delegate { OnTriggerChanged("count", _loopCount); };
            _mcCount.ValueChanged += delegate
            {
                if (_macroLoading || CurrentMacro == null) return;
                CurrentMacro.Count = (int)_mcCount.Value;
                SaveCurrentMacro();
            };
        }

        private void OnTriggerChanged(string trigger, Theme.PixelCheck source)
        {
            if (_macroLoading || CurrentMacro == null) return;
            if (!source.Checked)
            {
                // 三种循环方式必须保留一个；用户点当前项时不允许全部为空。
                bool any = _loopRelease.Checked || _loopAgain.Checked || _loopCount.Checked;
                if (!any) source.Checked = true;
                return;
            }

            _macroLoading = true;
            try
            {
                _loopRelease.Checked = trigger == "release";
                _loopAgain.Checked = trigger == "again";
                _loopCount.Checked = trigger == "count";
                _mcCount.Enabled = trigger == "count";
                CurrentMacro.Trigger = trigger;
                if (trigger == "count") CurrentMacro.Count = (int)_mcCount.Value;
            }
            finally { _macroLoading = false; }
            SaveCurrentMacro();
        }

        private string PromptMacroName(string title, string initial)
        {
            return PixelDialog.Prompt(this, title, "请输入宏名：", initial);
        }

        private static string SafeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Trim();
        }

        private void CreateMacro()
        {
            string name = PromptMacroName("新建宏", "新宏");
            if (string.IsNullOrEmpty(name)) return;
            name = SafeFileName(name);
            if (name.Length == 0) return;
            string path = Path.Combine(_macroDir, name + ".m42macro");
            if (File.Exists(path))
            {
                PixelDialog.Show(this, "已存在同名宏。", "新建宏");
                return;
            }
            MacroDocument doc = new MacroDocument();
            doc.Id = AllocateMacroId();
            doc.Name = name;
            doc.Save(path);
            ReloadMacroLibrary();
            SelectMacroByName(name);
        }

        private void RenameMacro()
        {
            MacroDocument doc = CurrentMacro;
            if (doc == null) return;
            string name = PromptMacroName("重命名宏", doc.Name);
            if (string.IsNullOrEmpty(name)) return;
            name = SafeFileName(name);
            string oldPath = MacroPath(doc);
            string newPath = Path.Combine(_macroDir, name + ".m42macro");
            if (File.Exists(newPath))
            {
                PixelDialog.Show(this, "已存在同名宏。", "重命名");
                return;
            }
            doc.Name = name;
            doc.Save(newPath);
            try { if (File.Exists(oldPath) && !string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase)) File.Delete(oldPath); }
            catch { }
            ReloadMacroLibrary();
            SelectMacroByName(name);
        }

        private void DeleteMacro()
        {
            MacroDocument doc = CurrentMacro;
            if (doc == null) return;
            if (PixelDialog.Show(this, "删除本地宏“" + doc.Name + "”？",
                "删除宏", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            try { File.Delete(MacroPath(doc)); } catch { }
            ReloadMacroLibrary();
        }

        private void SelectMacroByName(string name)
        {
            for (int i = 0; i < _macroList.Items.Count; i++)
            {
                MacroDocument d = _macroList.Items[i] as MacroDocument;
                if (d != null && string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    _macroList.SelectedIndex = i;
                    break;
                }
            }
        }

        private void ImportMacro()
        {
            string[] files = PixelFileDialog.OpenMultiple(this, "批量导入宏",
                "M42 宏文件 (*.m42macro;*.txt)|*.m42macro;*.txt|所有文件 (*.*)|*.*");
            if (files == null) return;

            foreach (string src in files)
            {
                string name = SafeFileName(Path.GetFileNameWithoutExtension(src));
                string dst = Path.Combine(_macroDir, name + ".m42macro");
                int n = 1;
                while (File.Exists(dst)) dst = Path.Combine(_macroDir, name + "_" + (++n) + ".m42macro");
                File.Copy(src, dst, true);
            }
            ReloadMacroLibrary();
        }

        private void ExportMacro()
        {
            MacroDocument doc = CurrentMacro;
            if (doc == null) return;
            string file = PixelFileDialog.Save(this, "导出当前宏",
                "M42 宏文件 (*.m42macro)|*.m42macro", doc.Name + ".m42macro");
            if (file == null) return;
            SaveCurrentMacro();
            File.Copy(MacroPath(doc), file, true);
        }

        private void AddEditedEvent()
        {
            MacroDocument doc = CurrentMacro;
            if (doc == null)
            {
                PixelDialog.Show(this, "请先在左侧选择或新建一个宏。", "编辑宏事件");
                return;
            }

            MacroEventItem ev = MacroEventDialog.Edit(this, null, KeyboardKeys);
            if (ev == null) return;

            int index = _eventList.SelectedIndex;
            int insertAt = index >= 0 && index < doc.Events.Count ? index + 1 : doc.Events.Count;
            doc.Events.Insert(insertAt, ev);
            RefreshEventList();
            if (_eventList.Items.Count > insertAt) _eventList.SelectedIndex = insertAt;
            SaveCurrentMacro();
        }

        private void EditSelectedEvent()
        {
            MacroDocument doc = CurrentMacro;
            int index = _eventList.SelectedIndex;
            if (doc == null || index < 0 || index >= doc.Events.Count) return;

            MacroEventItem old = doc.Events[index];
            MacroEventItem copy = new MacroEventItem(old.Device, old.Phase, old.Arg, old.DelayBefore);
            MacroEventItem edited = MacroEventDialog.Edit(this, copy, KeyboardKeys);
            if (edited == null) return;

            doc.Events[index] = edited;
            RefreshEventList();
            if (_eventList.Items.Count > index) _eventList.SelectedIndex = index;
            SaveCurrentMacro();
        }

        private void AddDelayEvent()
        {
            MacroDocument doc = CurrentMacro;
            if (doc == null) return;
            int ms = (int)_delayMs.Value;
            int index = _eventList.SelectedIndex;
            MacroEventItem ev = new MacroEventItem("D", "delay", ms.ToString(), 0);
            int insertAt = index >= 0 && index < doc.Events.Count ? index + 1 : doc.Events.Count;
            doc.Events.Insert(insertAt, ev);
            RefreshEventList();
            if (_eventList.Items.Count > insertAt) _eventList.SelectedIndex = insertAt;
            SaveCurrentMacro();
        }

        private void DeleteSelectedEvent()
        {
            MacroDocument doc = CurrentMacro;
            int index = _eventList.SelectedIndex;
            if (doc == null || index < 0 || index >= doc.Events.Count) return;
            doc.Events.RemoveAt(index);
            RefreshEventList();
            SaveCurrentMacro();
        }

        private void ClearEvents()
        {
            MacroDocument doc = CurrentMacro;
            if (doc == null || doc.Events.Count == 0) return;
            if (PixelDialog.Show(this, "清空当前宏的全部事件？", "清空宏",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            doc.Events.Clear();
            RefreshEventList();
            SaveCurrentMacro();
        }

        private void ToggleRecording()
        {
            if (_recorder.IsRunning)
            {
                _recorder.Stop();
                SaveCurrentMacro();
                SetMacroStatus("录制完成，事件已保存。", true);
                return;
            }

            MacroDocument doc = CurrentMacro;
            if (doc == null)
            {
                CreateMacro();
                doc = CurrentMacro;
                if (doc == null) return;
            }

            if (doc.Events.Count > 0)
            {
                DialogResult r = PixelDialog.Show(this,
                    "当前宏已有事件。\n“是”追加录制，“否”清空后重新录制，“取消”返回。",
                    "开始录制宏", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.No)
                {
                    doc.Events.Clear();
                    RefreshEventList();
                }
            }

            _recorder.Start();
            SetMacroStatus("录制中：请操作鼠标或键盘；完成后点击“停止录制宏”。", true);
        }

        private void MacroRecordedEvent(MacroEventItem ev)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<MacroEventItem>(MacroRecordedEvent), ev); } catch { }
                return;
            }
            MacroDocument doc = CurrentMacro;
            if (doc == null) return;
            if (!_autoDelay.Checked) ev.DelayBefore = 0;
            doc.Events.Add(ev);
            RefreshEventList();
        }

        private void UpdateRecordButton()
        {
            if (_recordButton == null || IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(UpdateRecordButton)); } catch { }
                return;
            }
            _recordButton.Text = _recorder.IsRunning ? "停止录制宏" : "开始录制宏";
        }

        private void SetMacroStatus(string text, bool ok)
        {
            if (_mcStatus == null) return;
            _mcStatus.Text = text;
            _mcStatus.ForeColor = ok ? Theme.Ok : Theme.Danger;
        }

        private void PopulateMacroNameCombo(int? selectedId)
        {
            if (_keyValue == null) return;
            string keepName = null;
            if (!selectedId.HasValue && _keyValue.Items.Count > 0)
                keepName = Convert.ToString(_keyValue.SelectedItem);

            _keyValue.BeginUpdate();
            try
            {
                _keyValue.Items.Clear();
                foreach (MacroDocument doc in _macroDocs)
                    _keyValue.Items.Add(doc.Name);

                if (selectedId.HasValue)
                {
                    MacroDocument byId = FindMacroById(selectedId.Value);
                    if (byId != null)
                    {
                        SelectComboExact(_keyValue, byId.Name);
                    }
                    else
                    {
                        string unknown = "未找到的鼠标宏（编号 " + selectedId.Value + "）";
                        _keyValue.Items.Add(unknown);
                        SelectComboExact(_keyValue, unknown);
                    }
                }
                else if (!string.IsNullOrEmpty(keepName))
                {
                    SelectComboExact(_keyValue, keepName);
                }
                else if (_keyValue.Items.Count > 0)
                {
                    _keyValue.SelectedIndex = 0;
                }
            }
            finally { _keyValue.EndUpdate(); }
        }

        private void RefreshMacroNameCombo()
        {
            if (_keyFunc == null || FuncIndex() != 3) return;
            MacroDocument selected = SelectedMacroDocument();
            PopulateMacroNameCombo(selected == null ? (int?)null : selected.Id);
        }

        private void SelectMacroById(int macroId)
        {
            PopulateMacroNameCombo(macroId);
        }

        private MacroDocument SelectedMacroDocument()
        {
            if (_keyValue == null || _keyValue.SelectedItem == null) return null;
            string name = Convert.ToString(_keyValue.SelectedItem);
            if (name.StartsWith("未找到的鼠标宏", StringComparison.Ordinal)) return null;
            return FindMacroByName(name);
        }

        /// <summary>
        /// 保存键位前，把键位表中所有能在本地宏库找到的 F0 宏体重新编码。
        /// 这样用户修改宏后直接保存键位页，也会把最新宏内容同步到鼠标。
        /// </summary>
        private Dictionary<int, byte[]> BuildReferencedMacroUploads(
            byte[] payload,
            out Dictionary<int, int> localToDevice,
            out string summary,
            out string warning,
            out string error)
        {
            summary = "";
            warning = "";
            error = "";
            localToDevice = new Dictionary<int, int>();
            Dictionary<int, byte[]> result = new Dictionary<int, byte[]>();
            List<string> names = new List<string>();
            bool hasUnverifiedLoop = false;
            int nextDeviceId = 1;

            for (int slot = 0; slot < KeyMacroProto.SlotsPerFrame; slot++)
            {
                int o = slot * KeyMacroProto.SlotSize;
                if (payload[o] != KeyMacroProto.TypeMacro) continue;

                int localId = payload[o + 1];
                if (localId <= 0 || localToDevice.ContainsKey(localId)) continue;

                MacroDocument doc = FindMacroById(localId);
                if (doc == null || doc.Events.Count == 0) continue;

                string encodeError;
                byte[] body = KeyMacroProto.EncodeScript(doc.ToScript(), 1, out encodeError);
                if (body == null)
                {
                    error = "宏“" + doc.Name + "”无法保存，请检查事件设置。";
                    return null;
                }

                int deviceId = nextDeviceId++;
                localToDevice[localId] = deviceId;
                if (doc.Trigger == "release" || doc.Trigger == "again") hasUnverifiedLoop = true;
                result[deviceId] = body;
                names.Add(doc.Name);
            }

            summary = string.Join("、", names.ToArray());
            if (hasUnverifiedLoop)
                warning = "包含循环模式，本次仅按单次动作写入。";
            return result;
        }

        // ------------------------------------------------------------
        // 灯效页
        // ------------------------------------------------------------
        private Panel BuildLedPage()
        {
            Panel page = NewPage();
            AddTitle(page, "灯效 RGB", "选择灯效、速度和亮度，然后点击“应用灯效”。");

            Theme.CardPanel current = Theme.Card(page, 24, 88, 860, 72, "当前灯效");
            _ledSummary = Theme.Hint("尚未读取。", 20, 42, 820);
            _ledSummary.Font = Theme.FB(10f);
            _ledSummary.ForeColor = Theme.Accent;
            current.Controls.Add(_ledSummary);

            Theme.CardPanel pick = Theme.Card(page, 24, 172, 860, 176, "灯效选择");
            string[] names = CpiProto.LedEffectNames;
            for (int i = 0; i < names.Length; i++)
            {
                int col = i % 5, row = i / 5;
                Theme.Chip b = Theme.Tile(names[i], 20 + col * 164, 42 + row * 48, 156, 38);
                int idx = i;
                b.Click += delegate { SelectLedEffect(idx); };
                pick.Controls.Add(b);
                _ledTiles[i] = b;
            }

            _ledColor = new Theme.SwatchButton();
            _ledColor.SetBounds(20, 136, 42, 28);
            _ledColor.BackColor = OpaqueColor(_ledRgb);
            _ledColor.Click += delegate { PickLedColor(); };
            pick.Controls.Add(_ledColor);
            Theme.Chip colorBtn = Theme.Ghost("选择单色", 72, 134, 96, 30);
            colorBtn.Click += delegate { PickLedColor(); };
            pick.Controls.Add(colorBtn);
            pick.Controls.Add(Theme.Hint("选择灯效模式；单色类效果可点击“选择单色”设置颜色。", 184, 140, 650));

            Theme.CardPanel adjust = Theme.Card(page, 24, 360, 860, 150, "速度 / 亮度");
            adjust.Controls.Add(Theme.FieldLabel("速度", 20, 52, 44));
            _ledSpeed = Theme.Select(70, 46, 116, 30);
            _ledSpeed.Items.AddRange(new object[] { "快", "中", "慢" });
            _ledSpeed.SelectedIndex = 0;
            adjust.Controls.Add(_ledSpeed);

            adjust.Controls.Add(Theme.FieldLabel("亮度", 230, 52, 44));
            _ledBright = new TickSlider();
            _ledBright.SetBounds(280, 34, 330, 62);
            _ledBright.Minimum = 0;
            _ledBright.Maximum = 10;
            _ledBright.Value = 10;
            _ledBright.ValueChanged += delegate
            {
                _ledBrightText.Text = _ledBright.Value + " / 10";
            };
            adjust.Controls.Add(_ledBright);
            _ledBrightText = Theme.Label("10 / 10", 626, 52, 90);
            _ledBrightText.Font = Theme.FB(9.5f);
            _ledBrightText.ForeColor = Theme.Accent;
            adjust.Controls.Add(_ledBrightText);
            adjust.Controls.Add(Theme.Hint("选择“关闭”时亮度为 0。", 20, 112, 820));

            Theme.Chip read = Theme.Ghost("读取状态", 24, 522, 124, 34);
            read.Click += delegate { RunRead(); };
            page.Controls.Add(read);
            Theme.Chip apply = Theme.Primary("应用灯效", 160, 522, 136, 34);
            apply.Click += delegate { ApplyLed(); };
            page.Controls.Add(apply);

            Theme.CardPanel note = Theme.Card(page, 24, 572, 860, 148, "使用说明");
            Label text = Theme.Hint("点击“应用灯效”写入当前设置；点击“读取状态”读取鼠标当前灯效。",
                20, 44, 820);
            text.Height = 72;
            note.Controls.Add(text);
            return page;
        }

        private Label _ledSummary;

        private static Color OpaqueColor(int rgb)
        {
            return Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }

        private void SelectLedEffect(int idx)
        {
            _ledEffect = idx;
            for (int i = 0; i < _ledTiles.Length; i++) _ledTiles[i].Selected = i == idx;
            if (_ledSummary != null)
                _ledSummary.Text = "已选择：" + CpiProto.LedEffectName(idx) + "（点击“应用灯效”生效）";
        }

        private void PickLedColor()
        {
            Color? picked = PixelColorDialog.Pick(this, OpaqueColor(_ledRgb));
            if (!picked.HasValue) return;
            Color c = picked.Value;
            _ledRgb = c.R << 16 | c.G << 8 | c.B;
            _ledColor.BackColor = c;
        }

        private void ApplyLed()
        {
            if (!EnsureMousePresent()) return;
            int e = _ledEffect;
            int speed = Math.Max(0, Math.Min(2, _ledSpeed.SelectedIndex));
            int bright = _ledBright.Value;
            int rgb = _ledRgb;
            Run("应用灯效…", delegate(DeviceSession s)
            {
                s.ApplyLed(e, speed, bright, rgb);
            }, delegate
            {
                if (_snap != null)
                {
                    byte[] palette = CpiProto.PaletteWithColor(CpiProto.FactoryPalette(), rgb);
                    _snap.HasLed = true;
                    _snap.LedEffect = e;
                    _snap.LedSpeed = speed;
                    _snap.LedBrightness = bright;
                    _snap.LedPalette = palette;
                    if (_snap.ConfigData57 != null && _snap.ConfigData57.Length == 57)
                        CpiProto.WriteLedStateIntoData57(_snap.ConfigData57, e, speed, bright, palette);
                }
                if (_stLed != null) _stLed.Text = "灯效 · " + CpiProto.LedEffectName(e);
                if (_ledSummary != null)
                {
                    string[] speedNames = { "快", "中", "慢" };
                    string speedText = speedNames[Math.Max(0, Math.Min(speedNames.Length - 1, speed))];
                    _ledSummary.Text = "已应用灯效：" + CpiProto.LedEffectName(e) + "，亮度 " + bright + "，速度 " + speedText + "。";
                }
            });
        }

        // ------------------------------------------------------------
        // 驱动软件设置 / 托盘
        // ------------------------------------------------------------
        private Panel BuildSettingsPage()
        {
            Panel page = NewPage();
            AddTitle(page, "驱动软件设置", "设置界面主题、开机启动、启动读取和托盘行为。");

            Theme.CardPanel themeCard = Theme.Card(page, 24, 84, 860, 168, "界面主题");
            themeCard.Caption = "点击即切换 · 自动保存";
            _themeTiles.Clear();
            const int tileW = 128, tileH = 104, gap = 8, startX = 22, tileY = 48;
            for (int i = 0; i < ThemeCatalog.All.Length; i++)
            {
                ThemePreset preset = ThemeCatalog.All[i];
                ThemeTile tile = new ThemeTile(preset);
                tile.SetBounds(startX + i * (tileW + gap), tileY, tileW, tileH);
                tile.Selected = preset.Id == Theme.CurrentThemeId;
                string themeId = preset.Id;
                tile.Click += delegate { SwitchTheme(themeId); };
                themeCard.Controls.Add(tile);
                _themeTiles.Add(tile);
            }

            Theme.CardPanel card = Theme.Card(page, 24, 264, 860, 318, "启动与关闭");

            bool autoStartSyncing = false;
            _autoStartCheck = AddSettingsRow(card, 58,
                "开机启动", "登录 Windows 后自动启动并驻留任务栏托盘。",
                AppSettings.IsAutoStartEnabled());
            _autoStartCheck.CheckedChanged += delegate
            {
                if (autoStartSyncing) return;
                bool enabled = _autoStartCheck.Checked;
                if (!AppSettings.SetAutoStart(enabled))
                {
                    autoStartSyncing = true;
                    _autoStartCheck.Checked = !enabled;
                    autoStartSyncing = false;
                    PixelDialog.Show(this, "无法写入当前用户的开机启动注册表项。", "开机启动",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            _readOnStartCheck = AddSettingsRow(card, 142,
                "开启驱动时读取鼠标数据", "开启后启动时自动读取鼠标设置；关闭后需手动点击“从鼠标读取”。",
                _settings.ReadOnStart);
            _readOnStartCheck.CheckedChanged += delegate
            {
                _settings.ReadOnStart = _readOnStartCheck.Checked;
                _settings.Save();
            };

            _minimizeToTrayCheck = AddSettingsRow(card, 226,
                "关闭驱动时缩小至任务托盘", "开启后点击关闭按钮仅隐藏到任务栏托盘。",
                _settings.MinimizeToTray);
            _minimizeToTrayCheck.CheckedChanged += delegate
            {
                _settings.MinimizeToTray = _minimizeToTrayCheck.Checked;
                _settings.Save();
            };

            Theme.CardPanel trayCard = Theme.Card(page, 24, 594, 860, 142, "任务托盘");
            Label trayHint = Theme.Hint(
                "双击托盘图标打开主界面。\r\n" +
                "右键托盘图标可切换页面或退出程序。\r\n" +
                "选择“退出”即可完全关闭驱动。",
                34, 46, 792);
            trayHint.Height = 80;
            trayCard.Controls.Add(trayHint);
            return page;
        }

        private string PageKey(int index)
        {
            switch (index)
            {
                case 1: return "macro";
                case 2: return "cpi";
                case 3: return "params";
                case 4: return "led";
                case 5: return "settings";
                case 6: return "debug";
                default: return "keys";
            }
        }

        private void SwitchTheme(string themeId)
        {
            if (_themeReload) return;
            if (themeId == Theme.CurrentThemeId) return;

            _settings.Theme = themeId;
            _settings.Save();

            ThemeReloadRequested = true;
            ReloadPage = PageKey(CurrentPageIndex());
            ReloadBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            ReloadWasVisible = Visible && WindowState != FormWindowState.Minimized;
            _themeReload = true;
            _reallyExit = true;
            Cursor.Current = Cursors.Default;
            Close();
        }

        private Theme.PixelCheck AddSettingsRow(Theme.CardPanel card, int y, string title, string description, bool value)
        {
            Label name = Theme.FieldLabel(title, 34, y + 2, 300);
            name.Font = Theme.FB(10f);
            card.Controls.Add(name);

            Theme.PixelCheck check = (Theme.PixelCheck)Theme.Check("", 816, y - 4, 24);
            check.Text = "";
            check.Checked = value;
            card.Controls.Add(check);

            Label desc = Theme.Hint(description, 34, y + 28, 760);
            desc.Height = 30;
            card.Controls.Add(desc);
            return check;
        }

        private void BuildTray()
        {
            _trayMenu = new ContextMenuStrip();
            string[] items = new string[]
            {
                "按键设置", "鼠标宏", "CPI 挡位", "鼠标参数", "灯效 RGB", "驱动软件设置"
            };
            for (int i = 0; i < items.Length; i++)
            {
                int page = i;
                ToolStripItem item = _trayMenu.Items.Add(items[i]);
                item.Click += delegate { ShowFromTray(page); };
            }
            _trayMenu.Items.Add(new ToolStripSeparator());
            ToolStripItem exit = _trayMenu.Items.Add("退出");
            exit.Click += delegate
            {
                _reallyExit = true;
                _tray.Visible = false;
                Application.Exit();
            };
            PixelMenuRenderer.Style(_trayMenu);

            _tray = new NotifyIcon();
            try { _tray.Icon = Icon; } catch { }
            _tray.Text = "M42 Controller V2.3.4";
            _tray.Visible = true;
            _tray.ContextMenuStrip = _trayMenu;
            _tray.DoubleClick += delegate { ShowFromTray(CurrentPageIndex()); };
        }

        private int CurrentPageIndex()
        {
            for (int i = 0; i < _pages.Count; i++) if (_pages[i].Visible) return i;
            return 0;
        }

        // ------------------------------------------------------------
        // 调试页
        // ------------------------------------------------------------
        private Panel BuildDebugPage()
        {
            Panel page = NewPage();
            AddTitle(page, "设备与调试", "查看 HID 接口，发送和读取 64 字节十六进制数据。请勿发送未知写入命令。");

            Theme.CardPanel c1 = Theme.Card(page, 24, 88, 860, 178, "HID 接口");
            Theme.Chip refresh = Theme.Ghost("刷新设备", 736, 14, 104, 28);
            refresh.Click += RefreshHidList;
            c1.Controls.Add(refresh);

            _hidList = new ListView();
            _hidList.SetBounds(20, 44, 820, 118);
            _hidList.View = View.Details;
            _hidList.Columns.Add("接口", 250);
            _hidList.Columns.Add("用途页", 100);
            _hidList.Columns.Add("IN/OUT/FEA", 120);
            _hidList.Columns.Add("产品", 330);
            Theme.Modernize(_hidList);
            c1.Controls.Add(_hidList);

            Theme.CardPanel c2 = Theme.Card(page, 24, 278, 860, 444, "厂商配置通道");
            c2.Caption = "报告 ID 4 · 64 字节";
            c2.Controls.Add(Theme.FieldLabel("发送数据（十六进制，可省略 04 报告 ID）", 20, 40, 420));
            _rawInput = Theme.Field(c2, 20, 60, 500, 32);
            _rawInput.Text = "04 A0 01 01 00";
            Theme.Chip send = Theme.Primary("发送并接收", 536, 60, 120, 32);
            send.Click += RunRaw;
            c2.Controls.Add(send);
            Theme.Chip read = Theme.Ghost("读取全部", 668, 60, 100, 32);
            read.Click += delegate { RunRead(); };
            c2.Controls.Add(read);

            _debugLog = new TextBox();
            _debugLog.Multiline = true;
            _debugLog.ReadOnly = true;
            _debugLog.ScrollBars = ScrollBars.Vertical;
            _debugLog.BackColor = Theme.LogBg;
            _debugLog.ForeColor = Theme.LogText;
            _debugLog.Font = Theme.Mono(8.4f);
            _debugLog.BorderStyle = BorderStyle.None;
            _debugLog.SetBounds(28, 112, 804, 300);
            Theme.RoundControl(_debugLog, 10);
            c2.Controls.Add(_debugLog);

            if (_hidList != null) RefreshHidList(null, EventArgs.Empty);
            return page;
        }

        private void RefreshHidList(object sender, EventArgs e)
        {
            if (_hidList == null) return;
            _hidList.Items.Clear();
            try
            {
                List<HidInfo> all = HidDevice.Enumerate(DeviceSession.Vid, DeviceSession.Pid);
                foreach (HidInfo i in all)
                {
                    ListViewItem it = new ListViewItem(i.InterfaceTag);
                    it.SubItems.Add("0x" + i.UsagePage.ToString("X4") + "/" + i.Usage);
                    it.SubItems.Add(i.InputLength + "/" + i.OutputLength + "/" + i.FeatureLength);
                    it.SubItems.Add(string.IsNullOrEmpty(i.Product) ? "Xtrfy M42" : i.Product);
                    _hidList.Items.Add(it);
                }
            }
            catch (Exception ex) { DeviceLog("枚举失败：" + ex.Message); }
            if (_presenceStarted) SchedulePresenceCheck(0, 1);
        }

        private void RunRaw(object sender, EventArgs e)
        {
            byte[] frame;
            try { frame = HidDevice.FromHex(_rawInput.Text); }
            catch (Exception ex) { PixelDialog.Show(this, ex.Message); return; }
            if (frame.Length == 0) return;
            byte[] f = new byte[64];
            Array.Copy(frame, f, Math.Min(64, frame.Length));
            byte op = f[1];

            Run("发送原始报告…", delegate(DeviceSession s)
            {
                List<byte[]> rs = s.Request(f, op, 700);
                DeviceLog("匹配 0x" + op.ToString("X2") + " 回包 " + rs.Count + " 帧");
                foreach (byte[] r in rs) DeviceLog(HidDevice.ToHex(r));
            }, null);
        }

        // ------------------------------------------------------------
        // 设备在位检测与插拔
        // ------------------------------------------------------------
        private void StartPresenceMonitor()
        {
            if (_presenceStarted) return;
            _presenceStarted = true;

            // 强制创建窗口句柄后再注册，保证 WM_DEVICECHANGE 能送到本窗体。
            IntPtr hwnd = Handle;
            _usbNotify = DevicePresence.RegisterUsbNotifications(hwnd);
            if (_usbNotify == IntPtr.Zero)
            {
                _presencePollTimer = new System.Windows.Forms.Timer();
                _presencePollTimer.Interval = 2000;
                _presencePollTimer.Tick += delegate
                {
                    if (!_presenceBusy) SchedulePresenceCheck(0, 1);
                };
                _presencePollTimer.Start();
                DeviceLog("注册 USB 插拔通知失败，已改用 2 秒定时检测。");
            }
            else
            {
                DeviceLog("已注册 USB 设备插拔通知：USB#VID_2EA8&PID_2203");
            }

            _presenceTimer = new System.Windows.Forms.Timer();
            _presenceTimer.Tick += PresenceTimerTick;
            SetPresenceLabel("设备 · 检测中…", Theme.NavText);
            SchedulePresenceCheck(0, 1);
        }

        private void SetPresenceLabel(string text, Color color)
        {
            if (IsDisposed || _stDevice == null) return;
            if (InvokeRequired) { try { BeginInvoke((Action<string, Color>)SetPresenceLabel, text, color); } catch { } return; }
            _stDevice.Text = text;
            _stDevice.ForeColor = color;
        }

        private void SchedulePresenceCheck(int delayMs, int attempts)
        {
            if (_presenceTimer == null || IsDisposed) return;
            _presenceAttemptsLeft = Math.Max(1, attempts);
            _presenceTimer.Stop();
            _presenceTimer.Interval = Math.Max(1, delayMs);
            _presenceTimer.Start();
        }

        private void PresenceTimerTick(object sender, EventArgs e)
        {
            _presenceTimer.Stop();
            if (_presenceBusy)
            {
                _presenceTimer.Interval = 150;
                _presenceTimer.Start();
                return;
            }
            _presenceBusy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool found = false;
                string detail = null;
                try { found = DevicePresence.IsConnected(out detail); } catch { }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _presenceBusy = false;
                        if (IsDisposed) return;
                        if (found)
                        {
                            _presenceAttemptsLeft = 0;
                            ApplyPresenceState(true, detail);
                        }
                        else if (_presenceAttemptsLeft > 1)
                        {
                            // 与原厂相同：插入通知后每 500ms 重试一次，最多 6 次。
                            _presenceAttemptsLeft--;
                            _presenceTimer.Interval = 500;
                            _presenceTimer.Start();
                        }
                        else
                        {
                            _presenceAttemptsLeft = 0;
                            ApplyPresenceState(false, detail);
                            MaybeShowStartupNotInsertedPrompt();
                        }
                    });
                }
                catch { }
            });
        }

        /// <summary>正常可见启动且首次检测不到 M42 时，打开驱动即弹出一次“未插入鼠标。”。</summary>
        private void MaybeShowStartupNotInsertedPrompt()
        {
            if (!_startupPromptPending || _startupPromptShown) return;
            _startupPromptPending = false;
            if (_startHidden || IsDisposed) return;
            _startupPromptShown = true;
            if (!Visible)
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (IsDisposed || !Visible) return;
                    PixelDialog.Show(this, DeviceSession.NotInsertedMessage, "M42 Controller",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                });
                return;
            }
            PixelDialog.Show(this, DeviceSession.NotInsertedMessage, "M42 Controller",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void ApplyPresenceState(bool connected)
        {
            ApplyPresenceState(connected, null);
        }

        private void ApplyPresenceState(bool connected, string detail)
        {
            ApplyPresenceState(connected, detail, true);
        }

        /// <summary>鼠标读取/写入类操作前的统一在位提醒：未插入 M42 时一律显示“未插入鼠标。”。</summary>
        private bool EnsureMousePresent()
        {
            // 正在后台读写时不抢 HID；其余情况都重新探测，避免拔出后事件尚未处理时误放行。
            if (_dev.IsOpen && _working) return true;
            string detail = null;
            bool found = false;
            try { found = DevicePresence.IsConnected(out detail); }
            catch (Exception ex) { detail = "检测设备失败：" + ex.Message; }
            if (!found)
            {
                ApplyPresenceState(false, detail, false);
                SchedulePresenceCheck(0, 1);
                PixelDialog.Show(this, DeviceSession.NotInsertedMessage, "M42 Controller",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            if (!_presenceReady || !_presenceConnected)
                ApplyPresenceState(true, detail, false);
            return true;
        }

        private void ApplyPresenceState(bool connected, string detail, bool allowAutoRead)
        {
            bool changed = !_presenceReady || _presenceConnected != connected;
            _presenceReady = true;
            _presenceConnected = connected;

            SetPresenceLabel(connected ? "设备 · 已连接" : "设备 · 未连接",
                connected ? Theme.Ok : Theme.Warn);

            if (!connected)
            {
                try { if (_dev.IsOpen) _dev.Close(); } catch { }
                if (_stRead != null) _stRead.Text = "配置 · 设备未连接";
            }
            else if (_stRead != null && _stRead.Text == "配置 · 设备未连接")
            {
                _stRead.Text = _snap != null ? "配置 · 设备已重连，请重新读取" : "配置 · 未读取";
            }

            if (changed)
            {
                if (string.IsNullOrEmpty(detail))
                {
                    detail = connected
                        ? "检测到 Xtrfy M42：VID_2EA8&PID_2203，PSD=0x0A,0x13，UsagePage=FF00/Usage=0000，IN/OUT=64"
                        : "未检测到 Xtrfy M42 配置接口";
                }
                DeviceLog(detail);
            }

            if (allowAutoRead && connected && _readAfterConnect && _settings.ReadOnStart &&
                !_working && !_flashingFirmware)
            {
                _readAfterConnect = false;
                if (_snap == null) RunRead();
            }
        }

        private void OnUsbArrival()
        {
            DeviceLog("设备插入事件：USB#VID_2EA8&PID_2203");
            SetPresenceLabel("设备 · 检测中…", Theme.Warn);
            SchedulePresenceCheck(500, 6);
        }

        private void OnUsbRemoved()
        {
            DeviceLog("设备拔出事件：USB#VID_2EA8&PID_2203");
            if (_presenceTimer != null) _presenceTimer.Stop();
            _presenceAttemptsLeft = 0;
            try { if (_dev.IsOpen) _dev.Close(); } catch { }
            ApplyPresenceState(false);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DEVICECHANGE && m.LParam != IntPtr.Zero)
            {
                int evt = m.WParam.ToInt32() & 0xFFFF;
                if ((evt == DBT_DEVICEARRIVAL || evt == DBT_DEVICEREMOVECOMPLETE) &&
                    DevicePresence.IsOurUsbEvent(m.LParam))
                {
                    if (evt == DBT_DEVICEARRIVAL) OnUsbArrival();
                    else OnUsbRemoved();
                }
            }
            base.WndProc(ref m);
        }

        // ------------------------------------------------------------
        // 后台任务与回填
        // ------------------------------------------------------------
        private void DeviceLog(string text)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke((Action<string>)DeviceLog, text); } catch { } return; }
            string line = DateTime.Now.ToString("HH:mm:ss.fff") + "  " + text + Environment.NewLine;
            if (_debugLog != null) _debugLog.AppendText(line);
        }

        private void Run(string busy, Action<DeviceSession> job, MethodInvoker after)
        {
            if (_working) return;
            if (!EnsureMousePresent()) return;
            _working = true;
            // 不用 Form.UseWaitCursor：它复位后要等下一次鼠标移动才会刷新系统光标，容易一直转圈。
            Cursor.Current = Cursors.WaitCursor;
            if (_stRead != null) _stRead.Text = "配置 · " + busy;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Exception err = null;
                try
                {
                    if (!_dev.IsOpen) _dev.Connect();
                    job(_dev);
                }
                catch (Exception ex) { err = ex; }

                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _working = false;
                        Cursor.Current = Cursors.Default;
                        if (err != null)
                        {
                            DeviceLog("错误：" + err.Message);
                            if (_stRead != null) _stRead.Text = "配置 · 读取/写入失败";
                            PixelDialog.Show(this, err.Message, "M42 Controller", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                        else
                        {
                            if (_dev.IsOpen) ApplyPresenceState(true);
                            if (after != null) after();
                        }
                    });
                }
                catch { }
            });
        }

        private void RunRead()
        {
            Run("读取中", delegate(DeviceSession s) { _snap = s.ReadAll(); }, FillSnapshot);
        }

        private void FillConfigUi(M42Snapshot x, bool fromDeviceRead)
        {
            if (x == null || !x.HasConfig) return;
            if (_stRead != null) _stRead.Text = fromDeviceRead ? "配置 · 已读回" : "配置 · 已写入";
            if (_stCpi != null)
                _stCpi.Text = string.Format("挡位 · 第 {0} 挡", x.ActiveSlot + 1);
            if (_cpiSummary != null)
                _cpiSummary.Text = string.Format("当前第 {0} 挡，CPI：{1}",
                    x.ActiveSlot + 1, string.Join(" / ", Array.ConvertAll(x.Cpi, v => v.ToString())));

            _cpiFilling = true;
            try
            {
                for (int i = 0; i < 8; i++)
                {
                    _cpiNums[i].Value = Math.Max(0, Math.Min(16000, x.Cpi[i]));
                    _cpiEn[i].Checked = (x.SlotMask & (1 << i)) != 0;
                }
                _cpiActive.SelectedIndex = Math.Max(0, Math.Min(7, x.ActiveSlot));
            }
            finally { _cpiFilling = false; }
            if (_cpiApplyTimer != null) _cpiApplyTimer.Stop();
            _cpiDirty = false;
            FillParameterUi(x);
        }

        private void FillSnapshot()
        {
            M42Snapshot x = _snap;
            if (x == null) return;

            if (_stDevice != null)
            {
                _stDevice.Text = "设备 · 已连接";
                _stDevice.ForeColor = Theme.Ok;
            }

            if (x.HasConfig) FillConfigUi(x, true);

            if (x.HasKeys)
            {
                string deviceKey = MacroSlotMap.DeviceKey(_dev != null ? _dev.Info : null);
                _keyPayload = ToEditableKeyPayload(x.KeyPayload, deviceKey);
                RefreshKeyList();
                if (_editingSlot < 0 && _keyList.Items.Count > 0) _keyList.Items[0].Selected = true;
                else LoadSlotToEditor(_editingSlot);
                SetKeyStatus("按键设置已读取。", Theme.Ok);
            }

            if (x.HasLed)
            {
                _ledEffect = x.LedEffect;
                _ledBright.Value = Math.Max(0, Math.Min(10, x.LedBrightness));
                int sp = Math.Max(0, Math.Min(2, x.LedSpeed));
                _ledSpeed.SelectedIndex = sp;
                _ledBrightText.Text = _ledBright.Value + " / 10";
                if (x.LedPalette != null && x.LedPalette.Length >= 15)
                {
                    int readRgb = x.LedPalette[12] << 16 | x.LedPalette[13] << 8 | x.LedPalette[14];
                    // 设备当前调色板可能全 0（例如原厂工具写过一次配置后），若直接把它当成用户颜色，
                    // 写回时第 5 组会被设成纯黑，导致“自定义呼吸/常亮/单色拖尾/单色换色拖尾/按键触发/心跳波动”全部不亮。
                    if (readRgb == 0) readRgb = CpiProto.LedColorDefault;
                    _ledRgb = readRgb;
                    _ledColor.BackColor = OpaqueColor(_ledRgb);
                }
                SelectLedEffect(_ledEffect);
                if (_stLed != null) _stLed.Text = "灯效 · " + CpiProto.LedEffectName(x.LedEffect);
                string[] speedNames = { "快", "中", "慢" };
                string speedText = speedNames[Math.Max(0, Math.Min(speedNames.Length - 1, x.LedSpeed))];
                if (_ledSummary != null)
                    _ledSummary.Text = "当前灯效：" + CpiProto.LedEffectName(x.LedEffect) + "，亮度 " + x.LedBrightness + "，速度 " + speedText + "。";
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_reallyExit && _settings != null && _settings.MinimizeToTray &&
                e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                base.OnFormClosing(e);
                return;
            }

            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
                _tray = null;
            }
            if (_presenceTimer != null) { try { _presenceTimer.Stop(); _presenceTimer.Dispose(); } catch { } _presenceTimer = null; }
            if (_presencePollTimer != null) { try { _presencePollTimer.Stop(); _presencePollTimer.Dispose(); } catch { } _presencePollTimer = null; }
            DevicePresence.UnregisterNotifications(_usbNotify);
            _usbNotify = IntPtr.Zero;
            try { _dev.Dispose(); } catch { }
            base.OnFormClosing(e);
        }
    }
}
