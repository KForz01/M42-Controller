using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace M42Tool
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            string logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
            try { Directory.CreateDirectory(logDir); } catch { }
            string log = Path.Combine(logDir, "crash.txt");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                File.WriteAllText(log, "THREAD\r\n" + e.Exception);
                PixelDialog.Show(null, e.Exception.ToString(), "程序异常",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                File.WriteAllText(log, "UNHANDLED\r\n" + e.ExceptionObject);
            };

            string page = "keys";
            bool tray = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (a == "--tray" || a == "--minimized") tray = true;
                    if (a != null && a.StartsWith("--page:"))
                        page = a.Substring("--page:".Length);
                }
            }
            AppSettings bootSettings = AppSettings.Load();
            Theme.ApplyTheme(bootSettings.Theme);

            try
            {
                using (SingleInstance singleInstance = SingleInstance.Create())
                {
                    if (!singleInstance.IsFirst)
                    {
                        // 开机静默启动的重复实例不应把主窗口弹到前台；
                        // 用户手动双击（无 --tray）时才唤起已驻留的实例。
                        if (!tray) singleInstance.SignalExistingInstance();
                        return;
                    }

                    Rectangle restoreBounds = Rectangle.Empty;
                    while (true)
                    {
                        MainForm form = new MainForm(page, tray);
                        if (restoreBounds != Rectangle.Empty && !tray)
                        {
                            form.StartPosition = FormStartPosition.Manual;
                            form.Bounds = restoreBounds;
                        }
                        Action showHandler = form.RequestExternalShow;
                        singleInstance.ShowRequested += showHandler;

                        Application.Run(form);

                        singleInstance.ShowRequested -= showHandler;
                        if (form.ThemeReloadRequested)
                        {
                            // 主题切换：保存当前页、窗口位置后在同一进程内重建主窗体，
                            // 让所有自绘控件用新主题的调色板和圆角参数完整重绘。
                            page = string.IsNullOrEmpty(form.ReloadPage) ? page : form.ReloadPage;
                            tray = !form.ReloadWasVisible;
                            restoreBounds = form.ReloadBounds;
                            Theme.ApplyTheme(AppSettings.Load().Theme);
                            Cursor.Current = Cursors.Default;
                            try { form.Dispose(); } catch { }
                            System.Threading.Thread.Sleep(120);
                            continue;
                        }
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                File.WriteAllText(log, "MAIN\r\n" + ex);
                throw;
            }
        }
    }
}
