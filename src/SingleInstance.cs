using System;
using System.Threading;

namespace M42Tool
{
    // 同一版本只允许一个主进程。第二个普通启动进程通过命名事件通知已有实例
    // 从托盘恢复窗口，然后立即退出，避免再占用一个 HID 会话。
    internal sealed class SingleInstance : IDisposable
    {
        private const string MutexName = @"Local\M42Controller_V2_2_5_SingleInstance_Mutex";
        private const string ShowEventName = @"Local\M42Controller_V2_2_5_ShowMainWindow";
        private const int ASFW_ANY = -1;

        private readonly Mutex _mutex;
        private readonly EventWaitHandle _showEvent;
        private readonly Thread _listener;
        private bool _disposed;

        public bool IsFirst { get; private set; }
        public event Action ShowRequested;

        private SingleInstance(bool isFirst, Mutex mutex, EventWaitHandle showEvent)
        {
            IsFirst = isFirst;
            _mutex = mutex;
            _showEvent = showEvent;

            if (IsFirst)
            {
                _listener = new Thread(WaitForShowRequests);
                _listener.IsBackground = true;
                _listener.Name = "M42.SingleInstance";
                _listener.Start();
            }
        }

        public static SingleInstance Create()
        {
            bool mutexCreated;
            Mutex mutex = new Mutex(true, MutexName, out mutexCreated);

            EventWaitHandle showEvent;
            try
            {
                bool eventCreated;
                showEvent = new EventWaitHandle(false, EventResetMode.AutoReset,
                    ShowEventName, out eventCreated);
            }
            catch
            {
                // 极端情况下命名事件不可用时，仍保留互斥量的单进程能力。
                showEvent = new EventWaitHandle(false, EventResetMode.AutoReset);
            }

            return new SingleInstance(mutexCreated, mutex, showEvent);
        }

        public void SignalExistingInstance()
        {
            if (IsFirst || _showEvent == null) return;

            try { AllowSetForegroundWindow(ASFW_ANY); } catch { }
            try { _showEvent.Set(); } catch { }
        }

        private void WaitForShowRequests()
        {
            while (!_disposed)
            {
                bool signaled;
                try
                {
                    signaled = _showEvent.WaitOne();
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (AbandonedMutexException)
                {
                    continue;
                }

                if (!signaled || _disposed) continue;

                Action handler = ShowRequested;
                if (handler != null)
                {
                    try { handler(); } catch { }
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            try { if (_showEvent != null) _showEvent.Set(); } catch { }
            try
            {
                if (_listener != null && _listener.IsAlive)
                    _listener.Join(300);
            }
            catch { }

            if (_showEvent != null) _showEvent.Dispose();

            if (_mutex != null)
            {
                if (IsFirst)
                {
                    try { _mutex.ReleaseMutex(); } catch { }
                }
                _mutex.Dispose();
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int processId);
    }
}
