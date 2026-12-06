using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CamGuard
{
    /// <summary>
    /// 逐设备摄像头占用检测（Windows 10 1703+，Media Foundation 传感器活动监视器）。
    /// 系统按"哪一个摄像头"上报活动，因此选中主摄像头时，展台/其它摄像头被使用不会误报。
    /// </summary>
    internal static class SensorActivity
    {
        private const string MFErrorShutdown = "0xC00D3E85";
        private const int MF_VERSION = 0x00020070;

        private static readonly object _sync = new object();
        private static readonly int SelfPid = Process.GetCurrentProcess().Id;
        private static Dictionary<string, Report> _reports = new Dictionary<string, Report>(StringComparer.OrdinalIgnoreCase);
        private static IMFSensorActivityMonitor _monitor;
        private static SensorCallback _callback;
        private static bool _started;
        private static string _error = "";
        private static int _updates;

        public sealed class Report
        {
            public string Link;
            public string Friendly;
            public bool Streaming;      // 除本程序之外的进程正在取流
            public bool RawStreaming;   // 含本程序
            public int[] Pids;
            public override string ToString()
            {
                return (Friendly ?? "?") + "  streaming=" + Streaming + "  pid=" + (Pids == null ? "" : string.Join(",", Array.ConvertAll(Pids, delegate (int p) { return p.ToString(); })));
            }
        }

        public static bool Available
        {
            get { lock (_sync) return _started; }
        }

        public static string Error
        {
            get { lock (_sync) return _error; }
        }

        public static int Updates
        {
            get { lock (_sync) return _updates; }
        }

        public static bool Start()
        {
            lock (_sync)
            {
                if (_started) return true;
                try
                {
                    int hr = MFStartup(MF_VERSION, 0);
                    if (hr < 0)
                    {
                        _error = "MFStartup 0x" + hr.ToString("X8");
                        return false;
                    }
                    _callback = new SensorCallback();
                    hr = MFCreateSensorActivityMonitor(_callback, out _monitor);
                    if (hr < 0 || _monitor == null)
                    {
                        _error = "MFCreateSensorActivityMonitor 0x" + hr.ToString("X8") +
                                 (hr == unchecked((int)0xC00D3E85) ? "（Media Foundation 未启动）" : "");
                        return false;
                    }
                    hr = _monitor.Start();
                    if (hr < 0)
                    {
                        _error = "IMFSensorActivityMonitor.Start 0x" + hr.ToString("X8");
                        return false;
                    }
                    _started = true;
                    _error = "";
                    return true;
                }
                catch (Exception ex)
                {
                    _error = ex.GetType().Name + ": " + ex.Message;
                    return false;
                }
            }
        }

        public static void Stop()
        {
            lock (_sync)
            {
                try { if (_monitor != null) _monitor.Stop(); } catch { }
                try { if (_monitor != null && Marshal.IsComObject(_monitor)) Marshal.ReleaseComObject(_monitor); } catch { }
                _monitor = null;
                _callback = null;
                _started = false;
                _reports = new Dictionary<string, Report>(StringComparer.OrdinalIgnoreCase);
            }
        }

        public static Report[] Snapshot()
        {
            lock (_sync)
            {
                Report[] copy = new Report[_reports.Count];
                int i = 0;
                foreach (Report r in _reports.Values)
                {
                    Report c = new Report();
                    c.Link = r.Link;
                    c.Friendly = r.Friendly;
                    c.Streaming = r.Streaming;
                    c.RawStreaming = r.RawStreaming;
                    c.Pids = r.Pids == null ? new int[0] : (int[])r.Pids.Clone();
                    copy[i++] = c;
                }
                return copy;
            }
        }

        /// <summary>判断指定摄像头当前是否被其它程序占用。</summary>
        public static bool IsCameraInUse(string devicePath, string friendlyName, out string detail)
        {
            detail = "";
            Report[] reps = Snapshot();
            string key = Canonical(devicePath);
            // 物理设备按实例 ID 精确匹配
            for (int i = 0; i < reps.Length; i++)
            {
                if (key.Length > 0 && string.Equals(Canonical(reps[i].Link), key, StringComparison.OrdinalIgnoreCase))
                {
                    if (reps[i].Streaming)
                    {
                        detail = Describe(reps[i]);
                        return true;
                    }
                }
            }
            // 只有虚拟摄像头（没有设备路径）才按友好名兜底；物理设备一律走实例 ID，
            // 避免两台同名摄像头互相误触发。
            if (key.Length == 0 && !string.IsNullOrEmpty(friendlyName))
            {
                for (int i = 0; i < reps.Length; i++)
                {
                    if (reps[i].Streaming && string.Equals((reps[i].Friendly ?? "").Trim(), friendlyName.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        detail = Describe(reps[i]);
                        return true;
                    }
                }
            }
            return false;
        }

        public static string Canonical(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string p = path.Trim().ToLowerInvariant();
            if (p.StartsWith(@"\\?\")) p = p.Substring(4);
            int i = p.IndexOf("#{");
            if (i > 0) p = p.Substring(0, i);
            return p;
        }

        private static string Describe(Report r)
        {
            return (r.Friendly ?? "?") + " pid=" + (r.Pids == null ? "" : string.Join(",", Array.ConvertAll(r.Pids, delegate (int p) { return p.ToString(); })));
        }

        internal static void Update(Dictionary<string, Report> next)
        {
            lock (_sync)
            {
                _reports = next;
                _updates++;
            }
        }

        // ---------------- COM 互操作 ----------------

        [DllImport("mfplat.dll", ExactSpelling = true)]
        private static extern int MFStartup(int version, int flags);

        [DllImport("mfsensorgroup.dll", ExactSpelling = true)]
        private static extern int MFCreateSensorActivityMonitor(
            [MarshalAs(UnmanagedType.Interface)] IMFSensorActivitiesReportCallback callback,
            out IMFSensorActivityMonitor monitor);

        [ComImport, Guid("d0cef145-b3f4-4340-a2e5-7a5080ca05cb"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMFSensorActivityMonitor
        {
            [PreserveSig] int Start();
            [PreserveSig] int Stop();
        }

        [ComImport, Guid("de5072ee-dbe3-46dc-8a87-b6f631194751"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMFSensorActivitiesReportCallback
        {
            [PreserveSig] int OnActivitiesReport(IMFSensorActivitiesReport report);
        }

        [ComImport, Guid("683f7a5e-4a19-43cd-b1a9-dbf4ab3f7777"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMFSensorActivitiesReport
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetActivityReport(uint index, out IMFSensorActivityReport report);
            [PreserveSig] int GetActivityReportByDeviceName([MarshalAs(UnmanagedType.LPWStr)] string symbolicName, out IMFSensorActivityReport report);
        }

        [ComImport, Guid("3e8c4be1-a8c2-4528-90de-2851bde5fead"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMFSensorActivityReport
        {
            [PreserveSig] int GetFriendlyName([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder friendlyName, uint cch, out uint written);
            [PreserveSig] int GetSymbolicLink([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder symbolicLink, uint cch, out uint written);
            [PreserveSig] int GetProcessCount(out uint count);
            [PreserveSig] int GetProcessActivity(uint index, out IMFSensorProcessActivity activity);
        }

        [ComImport, Guid("39dc7f4a-b141-4719-813c-a7f46162a2b8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMFSensorProcessActivity
        {
            [PreserveSig] int GetProcessId(out uint pid);
            [PreserveSig] int GetStreamingState([MarshalAs(UnmanagedType.Bool)] out bool streaming);
            [PreserveSig] int GetStreamingMode(out int mode);
            [PreserveSig] int GetReportTime(out long fileTime);
        }

        [ComVisible(true)]
        [ClassInterface(ClassInterfaceType.None)]
        public sealed class SensorCallback : IMFSensorActivitiesReportCallback
        {
            public int OnActivitiesReport(IMFSensorActivitiesReport report)
            {
                try
                {
                    Dictionary<string, Report> next = new Dictionary<string, Report>(StringComparer.OrdinalIgnoreCase);
                    uint count;
                    if (report == null || report.GetCount(out count) != 0) return 0;
                    for (uint i = 0; i < count; i++)
                    {
                        IMFSensorActivityReport r;
                        if (report.GetActivityReport(i, out r) != 0 || r == null) continue;
                        StringBuilder name = new StringBuilder(512);
                        StringBuilder link = new StringBuilder(1024);
                        uint w1, w2, pc;
                        r.GetFriendlyName(name, 512, out w1);
                        r.GetSymbolicLink(link, 1024, out w2);
                        r.GetProcessCount(out pc);

                        List<int> streamPids = new List<int>();
                        bool raw = false;
                        for (uint j = 0; j < pc; j++)
                        {
                            IMFSensorProcessActivity a;
                            if (r.GetProcessActivity(j, out a) != 0 || a == null) continue;
                            uint pid;
                            bool streaming;
                            int mode;
                            long ft;
                            a.GetProcessId(out pid);
                            a.GetStreamingState(out streaming);
                            a.GetStreamingMode(out mode);
                            a.GetReportTime(out ft);
                            if (streaming)
                            {
                                raw = true;
                                if ((int)pid != SelfPid) streamPids.Add((int)pid);
                            }
                        }

                        string key = Canonical(link.ToString());
                        if (key.Length == 0) key = "name:" + name.ToString().ToLowerInvariant();
                        Report rep;
                        if (!next.TryGetValue(key, out rep))
                        {
                            rep = new Report();
                            rep.Link = link.ToString();
                            rep.Friendly = name.ToString();
                            rep.Pids = new int[0];
                            next[key] = rep;
                        }
                        if (streamPids.Count > 0) rep.Streaming = true;
                        if (raw) rep.RawStreaming = true;
                        if (streamPids.Count > 0)
                        {
                            List<int> all = new List<int>(rep.Pids == null ? new int[0] : rep.Pids);
                            for (int k = 0; k < streamPids.Count; k++) if (!all.Contains(streamPids[k])) all.Add(streamPids[k]);
                            rep.Pids = all.ToArray();
                        }
                    }
                    Update(next);
                }
                catch
                {
                    // 回调里不允许异常逃出去
                }
                return 0;
            }
        }
    }
}
