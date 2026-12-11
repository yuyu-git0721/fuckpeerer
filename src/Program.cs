using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace CamGuard
{
    internal static class Program
    {
        internal static string ExePath;
        internal static string BaseDir;

        private const string MutexName = @"Local\CamGuard.Instance";

        [STAThread]
        private static int Main(string[] args)
        {
            Native.InitDpi();
            ExePath = Path.GetFullPath(Assembly.GetExecutingAssembly().Location);
            BaseDir = Path.GetDirectoryName(ExePath);

            Config cfg = Config.Load(Config.PathFor(BaseDir));
            // 升级场景：新 exe 在别处运行，旧安装目录里已有配置时沿用旧配置，避免重新走首次配置
            if (!File.Exists(Config.PathFor(BaseDir)))
            {
                string installedCfg = Config.PathFor(Path.GetDirectoryName(Install.TargetExe));
                if (File.Exists(installedCfg)) cfg = Config.Load(installedCfg);
            }
            cfg.Clamp();
            Logger.Init(Path.Combine(BaseDir, "camguard.log"), cfg.Log);

            if (Has(args, "--selftest")) return SelfTest.Run(cfg, BaseDir);
            if (Has(args, "--status")) return PrintStatus(cfg);
            if (Has(args, "--sensors")) return PrintSensors();
            if (Has(args, "--uninstall")) return DoUninstall();
            if (Has(args, "--stop")) return DoStop();
            if (Has(args, "--test-dot")) return DoTestDot(cfg, args);
            if (Has(args, "--test-use")) return DoTestUse(args);

            if (Has(args, "--silent")) return RunSilent(cfg);

            bool forceSetup = Has(args, "--setup");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string target = Lifecycle.PrepareForeground(cfg, ExePath);

            if (forceSetup || !cfg.Configured)
            {
                Lifecycle.StopAllExceptCurrent();
                using (SetupForm form = new SetupForm(BaseDir, cfg, target))
                {
                    form.ShowDialog();
                    if (!form.ReadyToRun) return 0;
                    cfg = form.ResultConfig;
                }
                Lifecycle.StartSilent(target);
                return 0;
            }

            using (ManagerForm form = new ManagerForm(cfg, target))
            {
                Application.Run(form);
            }
            return 0;
        }

        private static int RunSilent(Config cfg)
        {
            if (!cfg.Configured)
            {
                Logger.Write("silent start ignored: not configured");
                return 0;
            }
            bool created;
            using (Mutex mutex = new Mutex(true, MutexName, out created))
            {
                if (!created)
                {
                    Logger.Write("another instance already running, exit");
                    return 0;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new SilentContext(cfg, ExePath));
                GC.KeepAlive(mutex);
            }
            return 0;
        }

        /// <summary>配置窗关掉后把预览位图 / WinForms 占用的内存还回去。</summary>
        internal static void TrimMemory()
        {
            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                using (Process cur = Process.GetCurrentProcess())
                    Native.SetProcessWorkingSetSize(cur.Handle, new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }

        private static int PrintStatus(Config cfg)
        {
            ConsoleKit.Attach();
            string runningPath;
            bool running = Lifecycle.IsMonitoringRunning(out runningPath);
            bool sensor = SensorActivity.Start();
            Thread.Sleep(1200);
            string who = "";
            bool active = sensor && SensorActivity.IsCameraInUse(cfg.SensorLink, cfg.DevicePath, cfg.DeviceName, out who);
            SensorActivity.Report[] statusReps = sensor ? SensorActivity.Snapshot() : new SensorActivity.Report[0];
            SensorActivity.Stop();

            Console.WriteLine("CamGuard 状态");
            Console.WriteLine("  exe        : " + ExePath);
            Console.WriteLine("  版本       : " + Lifecycle.CurrentVersion() + "    安装位置: " + Install.TargetExe);
            Console.WriteLine("  config     : " + Config.PathFor(BaseDir) + (File.Exists(Config.PathFor(BaseDir)) ? "（存在）" : "（不存在）"));
            Console.WriteLine("  已配置     : " + (cfg.Configured ? "是" : "否"));
            Console.WriteLine("  后台监测   : " + (running ? "运行中 (" + runningPath + ")" : "未运行"));
            Console.WriteLine("  监测设备   : " + (cfg.DeviceName.Length > 0 ? cfg.DeviceName : "(未选择)"));
            Console.WriteLine("  设备路径   : " + cfg.DevicePath);
            Console.WriteLine("  传感器链接 : " + (string.IsNullOrEmpty(cfg.SensorLink) ? "(未记录，运行期按硬件键/名称匹配)" : cfg.SensorLink));
            Console.WriteLine("  绿点显示器 : " + cfg.MonitorIndex + "（-1=主屏）  直径 " + cfg.DotSize + " 逻辑像素");
            Console.WriteLine("  逐设备检测 : " + (sensor ? "可用" : "不可用 - " + SensorActivity.Error));
            if (sensor)
            {
                Console.WriteLine("  活动设备   : " + statusReps.Length + " 个");
                for (int i = 0; i < statusReps.Length; i++)
                    Console.WriteLine("               " + statusReps[i].Friendly + " streaming=" + statusReps[i].Streaming +
                                      " procs=" + statusReps[i].ProcessCount);
            }
            Console.WriteLine("  此刻占用   : " + (active ? "选中摄像头正在被使用: " + who : "无"));
            string auto = Install.AutoStartMethod();
            Console.WriteLine("  开机自启   : " + (auto != null ? auto : "未设置"));
            return 0;
        }

        private static int PrintSensors()
        {
            ConsoleKit.Attach();
            bool ok = SensorActivity.Start();
            Thread.Sleep(900);
            Console.WriteLine("sensor monitor: " + (ok ? "OK" : "FAIL " + SensorActivity.Error) + "  updates=" + SensorActivity.Updates);
            SensorActivity.Report[] reps = SensorActivity.Snapshot();
            Console.WriteLine("devices with activity reports: " + reps.Length);
            for (int i = 0; i < reps.Length; i++)
            {
                Console.WriteLine("  [" + i + "] " + reps[i].Friendly);
                Console.WriteLine("      link      : " + reps[i].Link);
                Console.WriteLine("      streaming : " + reps[i].Streaming + " (raw " + reps[i].RawStreaming + ")  pids=" +
                                  string.Join(",", Array.ConvertAll(reps[i].Pids, delegate (int p) { return p.ToString(); })));
            }
            SensorActivity.Stop();
            return ok ? 0 : 1;
        }

        private static int DoUninstall()
        {
            ConsoleKit.Attach();
            Lifecycle.StopAllExceptCurrent();
            string msg;
            Install.Uninstall(out msg);
            Console.WriteLine(msg);
            return 0;
        }

        private static int DoStop()
        {
            ConsoleKit.Attach();
            Lifecycle.StopAllExceptCurrent();
            Install.SetAutoStart(false, ExePath);
            Console.WriteLine("已停止后台监测，并关闭开机自启。");
            return 0;
        }

        private static int DoTestDot(Config cfg, string[] args)
        {
            int seconds = IntArg(args, "--test-dot", 6);
            DotForm dot = new DotForm(cfg);
            System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
            timer.Interval = seconds * 1000;
            timer.Tick += delegate { timer.Stop(); dot.HideDot(); Application.Exit(); };
            timer.Start();
            dot.ShowDot();
            Application.Run();
            dot.Dispose();
            return 0;
        }

        /// <summary>测试用：以本进程打开第 N 个摄像头 N 秒，模拟"别的程序在用某个摄像头"。</summary>
        private static int DoTestUse(string[] args)
        {
            ConsoleKit.Attach();
            int index = IntArg(args, "--test-use", 0);
            int seconds = 6;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (string.Equals(args[i], "--test-use", StringComparison.OrdinalIgnoreCase))
                {
                    int n;
                    if (i + 2 < args.Length && int.TryParse(args[i + 2], out n) && n > 0 && n < 600) seconds = n;
                    break;
                }
            }
            List<CameraDevice> cams = DsCamera.Enumerate();
            if (cams.Count == 0) { Console.WriteLine("no camera"); return 1; }
            if (index < 0 || index >= cams.Count) index = 0;
            CameraDevice dev = cams[index];
            string err;
            DeviceGraph g = DeviceGraph.OpenPreview(dev, out err);
            if (g == null) { Console.WriteLine("open failed: " + err); return 1; }
            Console.WriteLine("using [" + index + "] " + dev.Name);
            Console.WriteLine("path: " + dev.DevicePath);
            Console.WriteLine("holding " + seconds + "s ...");
            Thread.Sleep(seconds * 1000);
            g.Dispose();
            Console.WriteLine("released");
            return 0;
        }

        private static int IntArg(string[] args, string name, int fallback)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Length)
                    {
                        int n;
                        if (int.TryParse(args[i + 1], out n) && n >= 0 && n < 600) return n;
                    }
                }
            }
            return fallback;
        }

        private static bool Has(string[] args, string name)
        {
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }

    internal sealed class SilentContext : ApplicationContext
    {
        private readonly Engine _engine;

        public SilentContext(Config cfg, string exePath)
        {
            _engine = new Engine(cfg, exePath);
            _engine.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _engine != null) _engine.Dispose();
            base.Dispose(disposing);
        }
    }
}
