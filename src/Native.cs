using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace CamGuard
{
    internal static class Native
    {
        // ---------- DPI ----------
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern IntPtr GetThreadDpiAwarenessContext();

        [DllImport("user32.dll")]
        private static extern int GetAwarenessFromDpiAwarenessContext(IntPtr ctx);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);
        private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE = new IntPtr(-3);

        public static string DpiAwarenessName = "unknown";

        public static void InitDpi()
        {
            // 清单里已经声明了 PerMonitorV2 时，再调用 API 会失败，先读当前状态
            try
            {
                int a = GetAwarenessFromDpiAwarenessContext(GetThreadDpiAwarenessContext());
                if (a == 2) { DpiAwarenessName = "per-monitor (manifest)"; return; }
                if (a == 1) { DpiAwarenessName = "system (manifest)"; return; }
            }
            catch { }

            bool ok = false;
            try { ok = SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2); } catch { }
            if (ok) { DpiAwarenessName = "per-monitor-v2"; return; }
            try { ok = SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE); } catch { }
            if (ok) { DpiAwarenessName = "per-monitor"; return; }
            try { ok = SetProcessDPIAware(); } catch { }
            DpiAwarenessName = ok ? "system" : "unaware";
        }

        // ---------- monitors ----------
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; public int Width { get { return Right - Left; } } public int Height { get { return Bottom - Top; } } }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT lprc, IntPtr data);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);

        public sealed class MonitorInfo
        {
            public int Index;
            public string Device;
            public RECT Bounds;
            public RECT Work;
            public bool Primary;
            public int DpiX = 96, DpiY = 96;
            public double Scale { get { return DpiX / 96.0; } }
            public string Label()
            {
                string s = string.Format("{0}: {1}x{2}{3} @{4:0}%", Index + 1, Bounds.Width, Bounds.Height,
                    Primary ? " (主屏)" : "", Math.Round(DpiX * 100.0 / 96.0));
                return s;
            }
        }

        public static List<MonitorInfo> GetMonitors()
        {
            List<MonitorInfo> list = new List<MonitorInfo>();
            MonitorEnumProc proc = delegate (IntPtr hMon, IntPtr hdc, ref RECT rc, IntPtr data)
            {
                MONITORINFOEX mi = new MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
                if (GetMonitorInfo(hMon, ref mi))
                {
                    MonitorInfo info = new MonitorInfo();
                    info.Device = mi.szDevice;
                    info.Bounds = mi.rcMonitor;
                    info.Work = mi.rcWork;
                    info.Primary = (mi.dwFlags & 1) != 0;
                    uint dx, dy;
                    try
                    {
                        if (GetDpiForMonitor(hMon, 0, out dx, out dy) == 0 && dx > 0) { info.DpiX = (int)dx; info.DpiY = (int)dy; }
                    }
                    catch { }
                    list.Add(info);
                }
                return true;
            };
            try { EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, proc, IntPtr.Zero); } catch { }
            list.Sort(delegate (MonitorInfo a, MonitorInfo b) { return a.Bounds.Left.CompareTo(b.Bounds.Left); });
            for (int i = 0; i < list.Count; i++) list[i].Index = i;
            return list;
        }

        public static MonitorInfo PickMonitor(List<MonitorInfo> all, int wanted)
        {
            if (all.Count == 0) return null;
            if (wanted >= 0 && wanted < all.Count) return all[wanted];
            for (int i = 0; i < all.Count; i++) if (all[i].Primary) return all[i];
            return all[0];
        }

        // ---------- layered window ----------
        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE { public int Cx, Cy; public SIZE(int x, int y) { Cx = x; Cy = y; } }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        public const int ULW_ALPHA = 0x02;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll")]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;
        public const uint SWP_HIDEWINDOW = 0x0080;

        [DllImport("kernel32.dll")]
        public static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);

        // ---------- console ----------
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool AttachConsole(int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool AllocConsole();

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool FreeConsole();
    }
}
