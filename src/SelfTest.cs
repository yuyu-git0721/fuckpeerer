using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace CamGuard
{
    internal static class SelfTest
    {
        private static StringBuilder _sb;
        private static int _fail;

        private static void Line(string fmt, params object[] a)
        {
            string s = a.Length == 0 ? fmt : string.Format(fmt, a);
            _sb.AppendLine(s);
            try { Console.WriteLine(s); } catch { }
        }

        private static void Ok(string fmt, params object[] a)
        {
            _sb.Append("  [ OK ] ");
            _sb.AppendLine(a.Length == 0 ? fmt : string.Format(fmt, a));
            try { Console.WriteLine("  [ OK ] " + (a.Length == 0 ? fmt : string.Format(fmt, a))); } catch { }
        }

        private static void Warn(string fmt, params object[] a)
        {
            _sb.Append("  [WARN] ");
            _sb.AppendLine(a.Length == 0 ? fmt : string.Format(fmt, a));
            try { Console.WriteLine("  [WARN] " + (a.Length == 0 ? fmt : string.Format(fmt, a))); } catch { }
        }

        private static void Fail(string fmt, params object[] a)
        {
            _fail++;
            _sb.Append("  [FAIL] ");
            _sb.AppendLine(a.Length == 0 ? fmt : string.Format(fmt, a));
            try { Console.WriteLine("  [FAIL] " + (a.Length == 0 ? fmt : string.Format(fmt, a))); } catch { }
        }

        public static int Run(Config cfg, string baseDir)
        {
            _sb = new StringBuilder();
            _fail = 0;
            ConsoleKit.Attach();

            Line("CamGuard {0} selftest", Version());
            Line("OS      : {0} {1}", Environment.OSVersion.VersionString, Environment.Is64BitOperatingSystem ? "x64" : "x86");
            Line("CLR     : {0}", Environment.Version);
            Line("Exe     : {0}", Program.ExePath);
            Line("DPI     : {0}", Native.DpiAwarenessName);
            Line("");

            Line("[1] 显示器");
            List<Native.MonitorInfo> mons = Native.GetMonitors();
            if (mons.Count == 0) Fail("没有枚举到显示器");
            foreach (Native.MonitorInfo m in mons)
                Line("    {0}  device={1}  work={2}x{3}", m.Label(), m.Device, m.Work.Width, m.Work.Height);
            Native.MonitorInfo target = Native.PickMonitor(mons, cfg.MonitorIndex);
            if (target != null)
            {
                double scale = target.DpiX / 96.0;
                int px = Math.Max(4, (int)Math.Round(cfg.DotSize * scale));
                int margin = (int)Math.Round(cfg.DotMargin * scale);
                int extent = px + 4;
                int x = target.Bounds.Left + (target.Bounds.Width - extent) / 2;
                int y = target.Bounds.Top + margin;
                Ok("绿点将落在 {0} 顶部中间 ({1},{2})，直径 {3} 物理像素（配置 {4} 逻辑像素 @ {5:0}%）",
                    target.Label(), x, y, px, cfg.DotSize, scale * 100);
                if (x + px > target.Bounds.Right || y + px > target.Bounds.Bottom) Fail("绿点坐标超出显示器范围");
            }
            Line("");

            Line("[2] 摄像头枚举");
            List<CameraDevice> cams = DsCamera.Enumerate();
            if (cams.Count == 0) Warn("没有检测到摄像头（本机可能没有，或驱动未就绪）");
            for (int i = 0; i < cams.Count; i++)
                Line("    [{0}] {1}  path={2}", i, cams[i].Name, cams[i].DevicePath);
            Ok("共 {0} 个", cams.Count);
            Line("");

            Line("[3] 逐设备占用检测（Media Foundation 传感器活动监视器）");
            bool sensor = SensorActivity.Start();
            if (!sensor) Fail("传感器监视器启动失败: {0}", SensorActivity.Error);
            else
            {
                Ok("启动成功");
                Thread.Sleep(600);
                SensorActivity.Report[] reps = SensorActivity.Snapshot();
                Line("    当前有活动记录的设备: {0} 个", reps.Length);
                for (int i = 0; i < reps.Length; i++)
                    Line("      {0}  streaming={1} pid={2}", reps[i].Friendly, reps[i].Streaming,
                        string.Join(",", Array.ConvertAll(reps[i].Pids, delegate (int p) { return p.ToString(); })));
            }
            Line("");

            Line("[4] 配置与自启");
            Line("    config : {0} ({1})", Config.PathFor(baseDir), cfg.Configured ? "已配置" : "未配置");
            string auto = Install.AutoStartMethod();
            Line("    启动项 : {0}", auto != null ? auto : "(未设置)");
            if (auto != null) Ok("自启项已就位");
            Line("");

            Line("[5] 设备识别（用预览验证传感器能精确对上选中的摄像头）");
            if (cams.Count == 0)
            {
                Warn("跳过：没有摄像头");
            }
            else
            {
                CameraDevice dev = cams[0];
                if (!string.IsNullOrEmpty(cfg.DevicePath))
                    for (int i = 0; i < cams.Count; i++)
                        if (string.Equals(cams[i].DevicePath, cfg.DevicePath, StringComparison.OrdinalIgnoreCase)) dev = cams[i];
                Line("    目标设备: {0}", dev.Name);
                Line("    设备路径: {0}", dev.DevicePath);

                string err;
                DeviceGraph g = DeviceGraph.OpenPreview(dev, out err);
                if (g == null) Fail("预览链路失败: {0}", err);
                else
                {
                    Thread.Sleep(1200);
                    SensorActivity.Report[] reps = SensorActivity.Snapshot();
                    string key = SensorActivity.Canonical(dev.DevicePath);
                    bool found = false;
                    bool streaming = false;
                    for (int i = 0; i < reps.Length; i++)
                    {
                        if (key.Length > 0 && string.Equals(SensorActivity.Canonical(reps[i].Link), key, StringComparison.OrdinalIgnoreCase))
                        {
                            found = true;
                            if (reps[i].RawStreaming) streaming = true;
                        }
                    }
                    if (found && streaming) Ok("预览期间传感器精确指向该设备，逐设备识别可用");
                    else if (found) Warn("传感器有该设备但未标记本进程取流（可能驱动限制）");
                    else Warn("传感器报告里没有该设备：虚拟摄像头通常不支持逐设备识别");
                    g.Dispose();
                }
                Thread.Sleep(400);
                if (sensor) SensorActivity.Stop();
            }
            Line("");

            string result = _fail == 0 ? "PASS" : "FAIL (" + _fail + ")";
            Line("RESULT: " + result);

            try
            {
                string path = Path.Combine(baseDir, "selftest.txt");
                File.WriteAllText(path, _sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
            return _fail == 0 ? 0 : 1;
        }

        public static string Version()
        {
            try { return System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(); }
            catch { return "1.0.0.0"; }
        }
    }

    internal static class ConsoleKit
    {
        private static bool _ready;

        public static void Attach()
        {
            if (_ready) return;
            _ready = true;
            try
            {
                if (!Native.AttachConsole(-1)) Native.AllocConsole();
            }
            catch { }
            try
            {
                UTF8Encoding enc = new UTF8Encoding(false);
                StreamWriter o = new StreamWriter(Console.OpenStandardOutput(), enc);
                o.AutoFlush = true;
                Console.SetOut(o);
                StreamWriter e = new StreamWriter(Console.OpenStandardError(), enc);
                e.AutoFlush = true;
                Console.SetError(e);
            }
            catch { }
        }
    }
}
