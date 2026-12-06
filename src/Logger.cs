using System;
using System.IO;
using System.Text;

namespace CamGuard
{
    internal static class Logger
    {
        private static string _path;
        private static readonly object _lock = new object();
        public static bool Verbose;

        public static void Init(string path, bool verbose)
        {
            _path = path;
            Verbose = verbose;
        }

        /// <summary>只在配置 log=1 时写，用于运行轨迹。</summary>
        public static void Write(string msg)
        {
            if (!Verbose) return;
            Append(msg);
        }

        /// <summary>错误永远落盘，静默但不丢证据。</summary>
        public static void Error(string msg)
        {
            Append(msg);
        }

        private static void Append(string msg)
        {
            if (string.IsNullOrEmpty(_path)) return;
            try
            {
                lock (_lock)
                {
                    FileInfo fi = new FileInfo(_path);
                    if (fi.Exists && fi.Length > 256 * 1024) fi.Delete();
                    File.AppendAllText(_path,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine,
                        new UTF8Encoding(false));
                }
            }
            catch { }
        }
    }
}
