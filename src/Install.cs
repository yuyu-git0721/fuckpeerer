using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace CamGuard
{
    /// <summary>
    /// 安装与开机自启。
    /// 自启三级回退：HKCU Run 键 -> 启动文件夹 .lnk -> 启动文件夹 .cmd。
    /// 企业策略常把 Run 键锁死（写入直接抛异常），所以必须能落到后两级。
    /// </summary>
    internal static class Install
    {
        public const string RunValueName = "CamGuard";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string LinkName = "CamGuard.lnk";
        private const string CmdName = "CamGuard.cmd";

        public static string TargetDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CamGuard"); }
        }

        public static string TargetExe { get { return Path.Combine(TargetDir, "CamGuard.exe"); } }

        private static string StartupDir
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.Startup); }
        }

        public static bool IsInstalledLocation(string exePath)
        {
            try { return string.Equals(Path.GetFullPath(exePath), Path.GetFullPath(TargetExe), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        /// <summary>把自身复制到 %LOCALAPPDATA%\CamGuard\ 并返回目标 exe 路径；失败返回 null 并给出原因。</summary>
        public static string CopySelf(string currentExe, out string error)
        {
            error = null;
            try
            {
                if (IsInstalledLocation(currentExe)) return currentExe;
                Directory.CreateDirectory(TargetDir);
                try { File.Copy(currentExe, TargetExe, true); }
                catch (IOException) { /* 目标正在运行，沿用已有副本 */ }
                if (!File.Exists(TargetExe)) { error = "复制到 " + TargetExe + " 失败"; return null; }
                return TargetExe;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                return null;
            }
        }

        // ---------------- 开机自启 ----------------

        /// <summary>返回实际生效的方式描述；失败返回 null。</summary>
        public static string SetAutoStart(bool enable, string exePath)
        {
            if (!enable) { RemoveAutoStart(); return "已关闭"; }
            if (TryRunKey(exePath)) return "注册表 Run 键";
            if (TryStartupLink(exePath)) return "启动文件夹快捷方式";
            if (TryStartupCmd(exePath)) return "启动文件夹脚本";
            if (TryScheduledTask(exePath)) return "计划任务（登录时）";
            return null;
        }

        private const string TaskName = "CamGuard";

        private static bool TryScheduledTask(string exePath)
        {
            try
            {
                string tr = "\"" + exePath + "\" --silent";
                int code = RunSchtasks(string.Format("/create /tn \"{0}\" /tr \"{1}\" /sc onlogon /f",
                    TaskName, tr));
                if (code != 0)
                {
                    Logger.Error("schtasks create exit=" + code);
                    return false;
                }
                return QueryScheduledTask();
            }
            catch (Exception ex)
            {
                Logger.Error("schtasks failed: " + ex.Message);
                return false;
            }
        }

        private static bool QueryScheduledTask()
        {
            try { return RunSchtasks(string.Format("/query /tn \"{0}\"", TaskName)) == 0; }
            catch { return false; }
        }

        private static int RunSchtasks(string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
            psi.Arguments = args;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            using (Process p = Process.Start(psi))
            {
                if (p == null) return -1;
                if (!p.WaitForExit(8000))
                {
                    try { p.Kill(); } catch { }
                    return -1;
                }
                return p.ExitCode;
            }
        }

        private static bool TryRunKey(string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null) return false;
                    key.SetValue(RunValueName, "\"" + exePath + "\" --silent", RegistryValueKind.String);
                    object v = key.GetValue(RunValueName, null);
                    return v != null && Convert.ToString(v).IndexOf("CamGuard", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch (Exception ex)
            {
                Logger.Error("run key failed: " + ex.Message);
                return false;
            }
        }

        private static bool TryStartupLink(string exePath)
        {
            try
            {
                string dir = StartupDir;
                if (string.IsNullOrEmpty(dir)) return false;
                Directory.CreateDirectory(dir);
                string link = Path.Combine(dir, LinkName);

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return false;
                object shell = Activator.CreateInstance(shellType);
                object lnk = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell,
                    new object[] { link });
                Type lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { exePath });
                lt.InvokeMember("Arguments", BindingFlags.SetProperty, null, lnk, new object[] { "--silent" });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk,
                    new object[] { Path.GetDirectoryName(exePath) });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { "CamGuard 摄像头监测" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
                Marshal.ReleaseComObject(lnk);
                Marshal.ReleaseComObject(shell);
                return File.Exists(link);
            }
            catch (Exception ex)
            {
                Logger.Error("startup link failed: " + ex.Message);
                return false;
            }
        }

        private static bool TryStartupCmd(string exePath)
        {
            try
            {
                string dir = StartupDir;
                if (string.IsNullOrEmpty(dir)) return false;
                Directory.CreateDirectory(dir);
                string cmd = Path.Combine(dir, CmdName);
                string body = "@echo off\r\nstart \"camguard\" \"" + exePath + "\" --silent\r\n";
                File.WriteAllText(cmd, body, new UTF8Encoding(false));
                return File.Exists(cmd);
            }
            catch (Exception ex)
            {
                Logger.Error("startup cmd failed: " + ex.Message);
                return false;
            }
        }

        public static void RemoveAutoStart()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                    if (key != null && key.GetValue(RunValueName) != null) key.DeleteValue(RunValueName, false);
            }
            catch (Exception ex) { Logger.Error("remove run key: " + ex.Message); }

            try
            {
                string dir = StartupDir;
                if (!string.IsNullOrEmpty(dir))
                {
                    string link = Path.Combine(dir, LinkName);
                    string cmd = Path.Combine(dir, CmdName);
                    if (File.Exists(link)) File.Delete(link);
                    if (File.Exists(cmd)) File.Delete(cmd);
                }
            }
            catch (Exception ex) { Logger.Error("remove startup link: " + ex.Message); }

            try { RunSchtasks(string.Format("/delete /tn \"{0}\" /f", TaskName)); }
            catch (Exception ex) { Logger.Error("remove task: " + ex.Message); }
        }

        /// <summary>返回当前生效的自启方式；未设置返回 null。</summary>
        public static string AutoStartMethod()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (key != null)
                    {
                        object v = key.GetValue(RunValueName, null);
                        if (v != null && Convert.ToString(v).Length > 0) return "Run 键: " + Convert.ToString(v);
                    }
                }
            }
            catch { }

            try
            {
                string dir = StartupDir;
                if (!string.IsNullOrEmpty(dir))
                {
                    string link = Path.Combine(dir, LinkName);
                    if (File.Exists(link)) return "启动文件夹: " + link;
                    string cmd = Path.Combine(dir, CmdName);
                    if (File.Exists(cmd)) return "启动脚本: " + cmd;
                }
            }
            catch { }

            try { if (QueryScheduledTask()) return "计划任务: " + TaskName; }
            catch { }
            return null;
        }

        public static void Launch(string exe, string args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exe;
                psi.Arguments = args;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                Process.Start(psi);
            }
            catch (Exception ex) { Logger.Error("launch: " + ex.Message); }
        }

        public static bool Uninstall(out string message)
        {
            StringBuilder sb = new StringBuilder();
            RemoveAutoStart();
            sb.AppendLine("已移除开机自启（Run 键 / 启动文件夹）");

            string cfg = Path.Combine(TargetDir, "config.ini");
            string log = Path.Combine(TargetDir, "camguard.log");
            foreach (string f in new string[] { cfg, log })
            {
                try { if (File.Exists(f)) { File.Delete(f); sb.AppendLine("已删除 " + f); } }
                catch (Exception ex) { sb.AppendLine("删除失败 " + f + ": " + ex.Message); }
            }

            try
            {
                if (File.Exists(TargetExe))
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = "cmd.exe";
                    psi.Arguments = "/c ping -n 3 127.0.0.1 >nul & del /f /q \"" + TargetExe + "\" & rd /s /q \"" + TargetDir + "\"";
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    Process.Start(psi);
                    sb.AppendLine("程序目录将在 3 秒后删除: " + TargetDir);
                }
            }
            catch (Exception ex) { sb.AppendLine("清理目录失败: " + ex.Message); }

            message = sb.ToString();
            return true;
        }
    }
}
