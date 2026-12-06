using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace CamGuard
{
    /// <summary>
    /// 静默监测核心（纯监视，不碰摄像头画面）：
    ///   监听系统逐设备摄像头活动 -> 只有被选中的那一个摄像头被别的程序打开时亮绿点，
    ///   摄像头释放后绿点消失。展台等其它摄像头被使用不触发。
    /// </summary>
    internal sealed class Engine : IDisposable
    {
        private readonly Config _cfg;
        private readonly DotForm _dot;
        private readonly Timer _poll;
        private readonly Timer _keep;
        private readonly string _selfFile;

        private bool _loggedActive;
        private DateTime _lastActiveUtc = DateTime.MinValue;
        private const int HideGraceMs = 1800;   // 传感器偶尔漏一帧/闪断时保持绿点，避免闪烁消失
        private bool _sensorReady;
        private bool _fallbackWarned;
        private bool _disposed;

        public Engine(Config cfg, string selfFile)
        {
            _cfg = cfg;
            _selfFile = selfFile;
            _dot = new DotForm(cfg);
            _poll = new Timer();
            _poll.Interval = cfg.PollMs;
            _poll.Tick += PollTick;
            _keep = new Timer();
            _keep.Interval = 1000;
            _keep.Tick += KeepTick;
        }

        public void Start()
        {
            _sensorReady = SensorActivity.Start();
            if (!_sensorReady)
            {
                Logger.Error("sensor monitor unavailable: " + SensorActivity.Error);
            }
            Logger.Write("engine start; device=" + _cfg.DeviceName + " path=" + _cfg.DevicePath +
                         " sensor=" + (_sensorReady ? "ready" : "unavailable"));
            _poll.Start();
            _keep.Start();
            PollTick(null, EventArgs.Empty);
        }

        private void KeepTick(object sender, EventArgs e)
        {
            if (_dot.DotVisible)
            {
                // 每秒重新定位、重绘、压回最上层：显示器切换/休眠唤醒/DWM 重排后绿点会自动回来
                _dot.Reassert();
            }
            else if (_dot.Visible)
            {
                _dot.HideDot();
            }
        }

        private void PollTick(object sender, EventArgs e)
        {
            try
            {
                DateTime now = DateTime.UtcNow;
                bool active = false;
                string who = "";
                if (_sensorReady)
                    active = SensorActivity.IsCameraInUse(_cfg.DevicePath, _cfg.DeviceName, out who);

                if (active) _lastActiveUtc = now;

                if (active && !_loggedActive)
                {
                    _loggedActive = true;
                    Logger.Write("selected camera in use: " + who);
                }
                else if (!active && _loggedActive)
                {
                    _loggedActive = false;
                    Logger.Write("selected camera released");
                }

                // 迟滞：传感器报告偶发为空或取流状态抖动时，绿点保持显示，避免一闪就没
                bool show = active || (now - _lastActiveUtc).TotalMilliseconds < HideGraceMs;
                if (show)
                {
                    if (!_dot.DotVisible) _dot.ShowDot();
                }
                else
                {
                    _dot.HideDot();
                }

                if (!_sensorReady && !_fallbackWarned)
                {
                    _fallbackWarned = true;
                    Logger.Error("per-device detection unavailable; no dot will be shown until Windows 10 1703+ sensor monitor works");
                }
            }
            catch (Exception ex)
            {
                Logger.Write("poll error: " + ex.Message);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _poll.Stop(); _poll.Dispose(); } catch { }
            try { _keep.Stop(); _keep.Dispose(); } catch { }
            try { _dot.HideDot(); _dot.Dispose(); } catch { }
            try { SensorActivity.Stop(); } catch { }
        }
    }
}
