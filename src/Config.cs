using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace CamGuard
{
    internal sealed class Config
    {
        public bool Configured = false;
        public bool AutoStart = true;
        public bool Log = false;

        public string DevicePath = "";
        public string DeviceName = "";
        public string SensorLink = "";   // 首次配置时捕捉到的系统传感器符号链接，优先用它精确匹配

        public int MonitorIndex = 0;      // -1 = primary
        public int DotSize = 14;          // device-independent px
        public int DotMargin = 8;         // 距屏幕顶部的边距（device-independent px）
        public string DotColor = "00E676"; // RRGGBB

        public int PollMs = 400;

        public static string PathFor(string baseDir) { return Path.Combine(baseDir, "config.ini"); }

        public static Config Load(string path)
        {
            Config c = new Config();
            try
            {
                if (!File.Exists(path)) return c;
                string section = "";
                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;
                    if (line[0] == '[' && line.EndsWith("]"))
                    {
                        section = line.Substring(1, line.Length - 2).Trim().ToLowerInvariant();
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    c.Apply(section, key, val);
                }
            }
            catch { }
            return c;
        }

        private void Apply(string section, string key, string val)
        {
            switch (section)
            {
                case "app":
                    if (key == "configured") Configured = B(val);
                    else if (key == "autostart") AutoStart = B(val);
                    else if (key == "log") Log = B(val);
                    break;
                case "device":
                    if (key == "path") DevicePath = val;
                    else if (key == "name") DeviceName = val;
                    else if (key == "sensorlink") SensorLink = val;
                    break;
                case "ui":
                    if (key == "monitor") MonitorIndex = I(val, MonitorIndex);
                    else if (key == "dotsize") DotSize = I(val, DotSize);
                    else if (key == "dotmargin") DotMargin = I(val, DotMargin);
                    else if (key == "dotcolor") DotColor = val;
                    break;
                case "detect":
                    if (key == "pollms") PollMs = I(val, PollMs);
                    break;
            }
        }

        private static bool B(string v)
        {
            v = v.Trim().ToLowerInvariant();
            return v == "1" || v == "true" || v == "yes" || v == "on";
        }

        private static int I(string v, int fallback)
        {
            int n;
            if (int.TryParse(v.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return n;
            return fallback;
        }

        public void Clamp()
        {
            if (PollMs < 100) PollMs = 100;
            if (PollMs > 5000) PollMs = 5000;
            if (DotSize < 6) DotSize = 6;
            if (DotSize > 64) DotSize = 64;
            if (DotMargin < 0) DotMargin = 0;
            if (DotMargin > 200) DotMargin = 200;
            if (string.IsNullOrEmpty(DotColor) || DotColor.Length != 6) DotColor = "00E676";
        }

        public string Save(string path)
        {
            Clamp();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("; CamGuard 配置 —— 改完重启程序生效");
            sb.AppendLine("[app]");
            sb.AppendLine("configured=" + (Configured ? "1" : "0"));
            sb.AppendLine("autostart=" + (AutoStart ? "1" : "0"));
            sb.AppendLine("log=" + (Log ? "1" : "0"));
            sb.AppendLine();
            sb.AppendLine("[device]");
            sb.AppendLine("name=" + DeviceName);
            sb.AppendLine("path=" + DevicePath);
            sb.AppendLine("sensorlink=" + SensorLink);
            sb.AppendLine();
            sb.AppendLine("[ui]");
            sb.AppendLine("; monitor 从 0 开始，-1 表示主屏");
            sb.AppendLine("monitor=" + MonitorIndex);
            sb.AppendLine("; 小绿点直径（96DPI 逻辑像素，4K/100 寸建议 12-20）");
            sb.AppendLine("dotsize=" + DotSize);
            sb.AppendLine("dotmargin=" + DotMargin);
            sb.AppendLine("dotcolor=" + DotColor);
            sb.AppendLine();
            sb.AppendLine("[detect]");
            sb.AppendLine("; 占用轮询间隔（毫秒），仅作为事件回调之外的兜底");
            sb.AppendLine("pollms=" + PollMs);
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
