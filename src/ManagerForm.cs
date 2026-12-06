using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CamGuard
{
    /// <summary>
    /// 再次打开程序时的管理面板：查看状态、重新配置、停止监测、卸载。
    /// 开机自启/首次配置之后的后台实例不会弹它（--silent）。
    /// </summary>
    internal sealed class ManagerForm : Form
    {
        private readonly Config _cfg;
        private readonly string _target;
        private Label _lblState;
        private Label _lblDetail;
        private Label _lblSensor;
        private Button _btnReconfig;
        private Button _btnToggle;
        private Button _btnUninstall;

        public ManagerForm(Config cfg, string target)
        {
            _cfg = cfg;
            _target = target;
            BuildUi();
            UiScale.Apply(this, 520, 430, 0.46f, 0.66f, 1f, 1.9f);
            try { SensorActivity.Start(); } catch { }
            RefreshStatus();
        }

        private void BuildUi()
        {
            Text = "CamGuard · 摄像头监测";
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(520, 430);
            BackColor = Color.FromArgb(248, 249, 251);

            Label title = new Label();
            title.Text = "CamGuard 摄像头监测";
            title.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold, GraphicsUnit.Point);
            title.SetBounds(16, 14, 480, 30);
            Controls.Add(title);

            Panel card = new Panel();
            card.SetBounds(16, 52, 488, 192);
            card.BackColor = Color.White;
            card.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(card);

            _lblState = new Label();
            _lblState.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold, GraphicsUnit.Point);
            _lblState.SetBounds(18, 14, 440, 30);
            card.Controls.Add(_lblState);

            _lblDetail = new Label();
            _lblDetail.SetBounds(20, 50, 448, 94);
            _lblDetail.ForeColor = Color.FromArgb(64, 70, 80);
            card.Controls.Add(_lblDetail);

            _lblSensor = new Label();
            _lblSensor.SetBounds(20, 150, 448, 30);
            _lblSensor.Font = new Font("Microsoft YaHei UI", 8.2F);
            _lblSensor.ForeColor = Color.FromArgb(120, 126, 136);
            card.Controls.Add(_lblSensor);

            _btnReconfig = MakeButton("重新配置", 16, 262, 150);
            _btnReconfig.Click += delegate { Reconfigure(); };
            Controls.Add(_btnReconfig);

            _btnToggle = MakeButton("停止监测", 176, 262, 150);
            _btnToggle.Click += delegate { Toggle(); };
            Controls.Add(_btnToggle);

            _btnUninstall = MakeButton("卸载", 336, 262, 150);
            _btnUninstall.Click += delegate { Uninstall(); };
            Controls.Add(_btnUninstall);

            Button exit = MakeButton("退出", 16, 314, 150);
            exit.Click += delegate { Close(); };
            Controls.Add(exit);

            Label foot = new Label();
            foot.Text = "监测完全静默，无托盘图标。\r\n只有选中的摄像头被占用时才亮绿点。";
            foot.Font = new Font("Microsoft YaHei UI", 8.5F);
            foot.ForeColor = Color.FromArgb(120, 126, 136);
            foot.SetBounds(176, 318, 328, 40);
            Controls.Add(foot);

            Label hint = new Label();
            hint.Text = "提示：双击 exe 会打开这个窗口；后台监测请保持“监测中”。";
            hint.Font = new Font("Microsoft YaHei UI", 8.2F);
            hint.ForeColor = Color.FromArgb(140, 146, 156);
            hint.SetBounds(16, 376, 488, 22);
            Controls.Add(hint);
        }

        private static Button MakeButton(string text, int x, int y, int w)
        {
            Button b = new Button();
            b.Text = text;
            b.SetBounds(x, y, w, 40);
            b.Font = new Font("Microsoft YaHei UI", 9.5F);
            return b;
        }

        private void RefreshStatus()
        {
            string path;
            bool running = Lifecycle.IsMonitoringRunning(out path);
            string auto = Install.AutoStartMethod();
            _lblState.Text = running ? "● 监测中" : "○ 未运行";
            _lblState.ForeColor = running ? Color.FromArgb(0, 160, 80) : Color.FromArgb(140, 146, 156);
            _btnToggle.Text = running ? "停止监测" : "启动监测";

            _lblDetail.Text =
                "被监测摄像头：" + (string.IsNullOrEmpty(_cfg.DeviceName) ? "(未选择)" : _cfg.DeviceName) + "\r\n" +
                "绿点位置：显示器 " + _cfg.MonitorIndex + "，直径 " + _cfg.DotSize + " 逻辑像素\r\n" +
                "开机自启：" + ShortAutoStart(auto) + "\r\n" +
                "程序版本：" + Lifecycle.CurrentVersion();

            bool sensor = SensorActivity.Available;
            _lblSensor.Text = sensor
                ? "逐设备检测：可用（只认选中的这一个摄像头，展台等其它摄像头不会触发）"
                : "逐设备检测：不可用 —— " + SensorActivity.Error;
            _lblSensor.ForeColor = sensor ? Color.FromArgb(120, 126, 136) : Color.FromArgb(190, 90, 40);
        }

        private static string ShortAutoStart(string method)
        {
            if (method == null) return "未设置";
            if (method.StartsWith("Run 键", StringComparison.OrdinalIgnoreCase)) return "已开启（注册表 Run 键）";
            if (method.StartsWith("启动文件夹", StringComparison.OrdinalIgnoreCase)) return "已开启（启动文件夹）";
            if (method.StartsWith("计划任务", StringComparison.OrdinalIgnoreCase)) return "已开启（计划任务）";
            return "已开启";
        }

        private void SaveConfig()
        {
            try
            {
                string dir = Path.GetDirectoryName(_target);
                if (string.IsNullOrEmpty(dir)) dir = Application.StartupPath;
                string err = _cfg.Save(Path.Combine(dir, "config.ini"));
                if (err != null) Logger.Error("save config: " + err);
            }
            catch (Exception ex) { Logger.Error("save config: " + ex.Message); }
        }

        private void Reconfigure()
        {
            string path;
            bool wasRunning = Lifecycle.IsMonitoringRunning(out path);
            Lifecycle.StopAllExceptCurrent();
            using (SetupForm form = new SetupForm(Path.GetDirectoryName(_target), _cfg, _target))
            {
                form.ShowDialog(this);
                if (!form.ReadyToRun)
                {
                    if (wasRunning) Lifecycle.StartSilent(_target);
                    RefreshStatus();
                    return;
                }
            }
            Lifecycle.StartSilent(_target);
            Close();
        }

        private void Toggle()
        {
            string path;
            bool running = Lifecycle.IsMonitoringRunning(out path);            if (running)
            {
                if (MessageBox.Show(this,
                        "停止后不再监测摄像头，并会关闭开机自启。\r\n以后仍可再打开程序重新启动监测。",
                        "停止监测", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
                Lifecycle.StopAllExceptCurrent();
                Install.SetAutoStart(false, _target);
                _cfg.AutoStart = false;
                SaveConfig();
                Logger.Write("monitoring stopped by user");
                RefreshStatus();
            }
            else
            {
                Install.RemoveAutoStart();
                string method = Install.SetAutoStart(true, _target);
                _cfg.AutoStart = true;
                SaveConfig();
                if (method == null)
                {
                    MessageBox.Show(this, "开机自启写入失败；本次仍会启动监测，但重启电脑后需要手动打开。",
                        "CamGuard", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                Lifecycle.StartSilent(_target);
                Close();
            }
        }

        private void Uninstall()
        {
            if (MessageBox.Show(this, "卸载会停止监测、删除开机自启和配置文件。继续？",
                    "卸载 CamGuard", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            Lifecycle.StopAllExceptCurrent();
            string msg;
            Install.Uninstall(out msg);
            MessageBox.Show(this, msg, "CamGuard", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { SensorActivity.Stop(); } catch { }
            base.OnFormClosed(e);
        }
    }
}
