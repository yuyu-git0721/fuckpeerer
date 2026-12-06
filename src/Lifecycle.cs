using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace CamGuard
{
    /// <summary>
    /// 进程生命周期：版本接管、停止旧实例、启动静默监测。
    /// 新版首次运行时会把旧版本进程结束、旧的启动项清掉并重新指向新版本。
    /// </summary>
    internal static class Lifecycle
    {
        public static bool IsMonitoringRunning(out string exePath)
        {
            exePath = null;
            foreach (Process p in SafeProcesses())
            {
                if (p.Id == Process.GetCurrentProcess().Id) continue;
                try { exePath = p.MainModule.FileName; } catch { exePath = "?"; }
                return true;
            }
            return false;
        }

        public static int RunningCount()
        {
            int n = 0;
            foreach (Process p in SafeProcesses())
                if (p.Id != Process.GetCurrentProcess().Id) n++;
            return n;
        }

        public static void StopAllExceptCurrent()
        {
            foreach (Process p in SafeProcesses())
            {
                if (p.Id == Process.GetCurrentProcess().Id) continue;
                try
                {
                    p.Kill();
                    p.WaitForExit(3000);
                }
                catch (Exception ex) { Logger.Error("stop pid " + p.Id + ": " + ex.Message); }
            }
        }

        /// <summary>前台启动前的版本接管：停旧实例、更新安装副本、重指启动项。返回应使用的 exe。</summary>
        public static string PrepareForeground(Config cfg, string currentExe)
        {
            string target = Install.TargetExe;
            string currentVer = VersionOf(currentExe);
            string targetVer = File.Exists(target) ? VersionOf(target) : null;
            bool samePath = SamePath(currentExe, target);

            bool replace = !samePath && targetVer != null && CompareVersion(currentVer, targetVer) > 0;
            if (replace)
            {
                Logger.Write("taking over: " + targetVer + " -> " + currentVer);
                StopAllExceptCurrent();
                try
                {
                    File.Copy(currentExe, target, true);
                    Logger.Write("installed new version to " + target);
                }
                catch (Exception ex)
                {
                    Logger.Error("replace installed copy failed: " + ex.Message);
                    target = currentExe;
                }
            }
            else if (!samePath && targetVer == null)
            {
                string err;
                string copy = Install.CopySelf(currentExe, out err);
                if (copy != null) target = copy;
                else { Logger.Error("install copy failed: " + err); target = currentExe; }
            }

            KillIncompatible(currentVer, target);

            if (cfg.Configured && cfg.AutoStart)
            {
                // 清掉旧机制（Run/启动文件夹/计划任务）再按当前 exe 重装，保证只剩一份
                Install.RemoveAutoStart();
                string method = Install.SetAutoStart(true, target);
                Logger.Write("autostart -> " + (method ?? "failed") + " : " + target);
            }
            else if (cfg.Configured && !cfg.AutoStart)
            {
                Install.RemoveAutoStart();
            }
            return target;
        }

        private static void KillIncompatible(string currentVer, string target)
        {
            foreach (Process p in SafeProcesses())
            {
                if (p.Id == Process.GetCurrentProcess().Id) continue;
                string path = null;
                try { path = p.MainModule.FileName; } catch { }
                if (path == null) continue;
                if (SamePath(path, target)) continue;
                string ver = VersionOf(path);
                if (CompareVersion(currentVer, ver) > 0)
                {
                    try
                    {
                        Logger.Write("stopping old instance " + ver + " : " + path);
                        p.Kill();
                        p.WaitForExit(3000);
                    }
                    catch (Exception ex) { Logger.Error("stop old " + path + ": " + ex.Message); }
                }
            }
        }

        public static bool StartSilent(string targetExe)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = targetExe;
                psi.Arguments = "--silent";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WorkingDirectory = Path.GetDirectoryName(targetExe);
                Process p = Process.Start(psi);
                return p != null;
            }
            catch (Exception ex)
            {
                Logger.Error("start silent failed: " + ex.Message);
                return false;
            }
        }

        public static string VersionOf(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "0.0.0.0";
                FileVersionInfo vi = FileVersionInfo.GetVersionInfo(path);
                return string.IsNullOrEmpty(vi.FileVersion) ? "0.0.0.0" : vi.FileVersion;
            }
            catch { return "0.0.0.0"; }
        }

        public static int CompareVersion(string a, string b)
        {
            Version va, vb;
            if (!Version.TryParse(Strip(a), out va)) va = new Version(0, 0);
            if (!Version.TryParse(Strip(b), out vb)) vb = new Version(0, 0);
            return va.CompareTo(vb);
        }

        private static string Strip(string v)
        {
            if (string.IsNullOrEmpty(v)) return "0.0";
            int space = v.IndexOf(' ');
            return space > 0 ? v.Substring(0, space) : v;
        }

        private static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        private static Process[] SafeProcesses()
        {
            try { return Process.GetProcessesByName("CamGuard"); }
            catch { return new Process[0]; }
        }

        public static string CurrentVersion()
        {
            try { return Assembly.GetExecutingAssembly().GetName().Version.ToString(); }
            catch { return "1.0.0.0"; }
        }
    }
}
