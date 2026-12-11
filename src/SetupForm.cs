using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace CamGuard
{
    /// <summary>首次配置窗口：只在没有配置文件时出现，选完就再也不弹。</summary>
    internal sealed class SetupForm : Form
    {
        private readonly string _baseDir;
        private List<CameraDevice> _devices = new List<CameraDevice>();
        private DeviceGraph _preview;
        private readonly Timer _timer = new Timer();
        private List<Native.MonitorInfo> _monitors = new List<Native.MonitorInfo>();

        private ListBox _lst;
        private PreviewPanel _panel;
        private ComboBox _cboMonitor;
        private NumericUpDown _numSize;
        private DotPreviewPanel _dotPreview;
        private Label _lblStatus;
        private Button _btnOk;
        private Button _btnRefresh;

        private int _frames;
        private DateTime _lastFpsAt = DateTime.UtcNow;
        private float _uiScale = 1f;
        private float _uiFontScale = 1f;
        private string _previewSensorLink = "";
        private DateTime _lastSensorProbe = DateTime.MinValue;

        /// <summary>用户确认后置为 true，主程序据此转入静默守护。</summary>
        public bool ReadyToRun;
        public Config ResultConfig;
        public string ResultDir;

        public SetupForm(string baseDir, Config current, string targetExe)
        {
            _baseDir = baseDir;
            _current = current ?? new Config();
            _target = string.IsNullOrEmpty(targetExe) ? Install.TargetExe : targetExe;
            BuildUi();
            _uiScale = UiScale.Apply(this, 900, 644, 0.62f, 0.90f, 1f, 1.9f);
            _uiFontScale = UiScale.LastFontScale;
            _dotPreview.LayoutScale = _uiScale;
            _dotPreview.FontScale = _uiFontScale;
            _panel.FontScale = _uiFontScale;
            LoadMonitors();
            RefreshDevices();
            UpdateDotPreview();
            try { SensorActivity.Start(); } catch { }
            if (!SensorActivity.Available)
                _lblStatus.Text = "逐设备检测不可用：" + SensorActivity.Error + "（此系统上绿点不会触发）";
            _timer.Interval = 30;
            _timer.Tick += OnFrameTick;
        }

        private readonly Config _current;
        private readonly string _target;

        private void BuildUi()
        {
            Text = "摄像头防偷窥监测 · 配置";
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(900, 644);
            BackColor = Color.FromArgb(248, 249, 251);

            Label title = new Label();
            title.Text = "选择要监测的摄像头";
            title.Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold, GraphicsUnit.Point);
            title.SetBounds(16, 12, 600, 32);
            Controls.Add(title);

            Label sub = new Label();
            sub.Text = "右侧是该摄像头的实时画面，用来确认没选错。只有这里选中的摄像头被别的程序打开时才会亮绿点；展台等其它摄像头不触发。";
            sub.ForeColor = Color.FromArgb(90, 96, 105);
            sub.SetBounds(18, 46, 866, 22);
            Controls.Add(sub);

            _lst = new ListBox();
            _lst.SetBounds(16, 74, 300, 318);
            _lst.IntegralHeight = false;
            _lst.DrawMode = DrawMode.OwnerDrawFixed;
            _lst.ItemHeight = 42;
            _lst.BorderStyle = BorderStyle.FixedSingle;
            _lst.DrawItem += DrawCameraItem;
            _lst.SelectedIndexChanged += delegate { StartPreview(); };
            Controls.Add(_lst);

            _panel = new PreviewPanel();
            _panel.SetBounds(332, 74, 552, 318);
            Controls.Add(_panel);

            _lblStatus = new Label();
            _lblStatus.Text = "";
            _lblStatus.ForeColor = Color.FromArgb(70, 76, 86);
            _lblStatus.SetBounds(18, 400, 866, 22);
            Controls.Add(_lblStatus);

            Label monLabel = new Label();
            monLabel.Text = "绿点显示器：";
            monLabel.SetBounds(16, 432, 90, 24);
            Controls.Add(monLabel);

            _cboMonitor = new ComboBox();
            _cboMonitor.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboMonitor.SetBounds(106, 430, 286, 24);
            _cboMonitor.SelectedIndexChanged += delegate { UpdateDotPreview(); };
            Controls.Add(_cboMonitor);

            Label sizeLabel = new Label();
            sizeLabel.Text = "绿点直径：";
            sizeLabel.SetBounds(406, 432, 80, 24);
            Controls.Add(sizeLabel);

            _numSize = new NumericUpDown();
            _numSize.Minimum = 6;
            _numSize.Maximum = 64;
            _numSize.Value = 14;
            if (_current != null && _current.DotSize >= 6 && _current.DotSize <= 64) _numSize.Value = _current.DotSize;
            _numSize.SetBounds(492, 430, 56, 24);
            _numSize.ValueChanged += delegate { UpdateDotPreview(); };
            Controls.Add(_numSize);

            Label pxLabel = new Label();
            pxLabel.Text = "逻辑像素，按目标屏缩放自动换算";
            pxLabel.ForeColor = Color.FromArgb(120, 126, 136);
            pxLabel.SetBounds(554, 432, 318, 24);
            Controls.Add(pxLabel);

            _dotPreview = new DotPreviewPanel();
            _dotPreview.SetBounds(16, 462, 868, 112);
            Controls.Add(_dotPreview);

            _btnRefresh = new Button();
            _btnRefresh.Text = "刷新列表";
            _btnRefresh.SetBounds(16, 588, 100, 32);
            _btnRefresh.Click += delegate { RefreshDevices(); };
            Controls.Add(_btnRefresh);

            _btnOk = new Button();
            _btnOk.Text = "确认并启用";
            _btnOk.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold, GraphicsUnit.Point);
            _btnOk.SetBounds(700, 582, 184, 42);
            _btnOk.Click += delegate { Confirm(); };
            Controls.Add(_btnOk);

            Label foot = new Label();
            foot.Text = "启用后：写开机自启、常驻后台，不弹窗不出声、无托盘图标。\r\n" +
                        "只有被选中的摄像头被别的程序打开时，屏幕顶部中间出现小绿点。\r\n" +
                        "展台/其它摄像头被使用时不会出现任何提示。";
            foot.Font = new Font("Microsoft YaHei UI", 8.5F);
            foot.ForeColor = Color.FromArgb(120, 126, 136);
            foot.SetBounds(132, 584, 552, 54);
            Controls.Add(foot);
        }

        private static readonly Color DefaultDotColor = Color.FromArgb(0, 230, 118);

        /// <summary>按当前选择刷新 1:1 绿点预览：直径/显示器变了就重画。</summary>
        private void UpdateDotPreview()
        {
            if (_dotPreview == null || _numSize == null) return;
            int dip = (int)_numSize.Value;
            Native.MonitorInfo mon = Native.PickMonitor(_monitors, _cboMonitor.SelectedIndex);
            double scale = mon != null ? mon.DpiX / 96.0 : 1.0;
            if (scale <= 0) scale = 1.0;
            int px = (int)Math.Round(dip * scale);
            string caption = string.Format("实际大小 1:1 —— 直径 {0} 逻辑像素 = 目标屏 {1} 物理像素（{2} 缩放）",
                dip, px, Math.Round(scale * 100));
            _dotPreview.SetDot(dip, DefaultDotColor, caption);
        }

        private void DrawCameraItem(object sender, DrawItemEventArgs e)
        {
            e.DrawBackground();
            if (e.Index < 0 || e.Index >= _devices.Count) return;
            CameraDevice d = _devices[e.Index];
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (SolidBrush b = new SolidBrush(sel ? Color.White : Color.FromArgb(32, 36, 44)))
                e.Graphics.DrawString(d.Name, new Font("Microsoft YaHei UI", 10F * _uiFontScale, FontStyle.Regular), b,
                    new RectangleF(e.Bounds.X + 12 * _uiScale, e.Bounds.Y + 5 * _uiScale, e.Bounds.Width - 20 * _uiScale, 20 * _uiScale));
            using (SolidBrush b2 = new SolidBrush(sel ? Color.FromArgb(225, 235, 245) : Color.FromArgb(130, 136, 146)))
                e.Graphics.DrawString(ShortPath(d.DevicePath), new Font("Consolas", 7.5F * _uiFontScale), b2,
                    new RectangleF(e.Bounds.X + 12 * _uiScale, e.Bounds.Y + 24 * _uiScale, e.Bounds.Width - 20 * _uiScale, 16 * _uiScale));
            e.DrawFocusRectangle();
        }

        private static string ShortPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "(无设备路径)";
            return path.Length > 46 ? path.Substring(0, 43) + "..." : path;
        }

        private void LoadMonitors()
        {
            _monitors = Native.GetMonitors();
            _cboMonitor.Items.Clear();
            for (int i = 0; i < _monitors.Count; i++) _cboMonitor.Items.Add(_monitors[i].Label());
            if (_monitors.Count > 0)
            {
                int idx = 0;
                for (int i = 0; i < _monitors.Count; i++) if (_monitors[i].Primary) { idx = i; break; }
                if (_current != null && _current.MonitorIndex >= 0 && _current.MonitorIndex < _monitors.Count)
                    idx = _current.MonitorIndex;
                _cboMonitor.SelectedIndex = idx;
            }
        }

        private void RefreshDevices()
        {
            StopPreview();
            _devices = DsCamera.Enumerate();
            _lst.Items.Clear();
            for (int i = 0; i < _devices.Count; i++) _lst.Items.Add(_devices[i].Name);
            if (_devices.Count > 0)
            {
                int pick = 0;
                if (_current != null)
                {
                    if (!string.IsNullOrEmpty(_current.DevicePath))
                    {
                        for (int i = 0; i < _devices.Count; i++)
                            if (string.Equals(_devices[i].DevicePath, _current.DevicePath, StringComparison.OrdinalIgnoreCase)) { pick = i; break; }
                    }
                    else if (!string.IsNullOrEmpty(_current.DeviceName))
                    {
                        for (int i = 0; i < _devices.Count; i++)
                            if (string.Equals(_devices[i].Name, _current.DeviceName, StringComparison.OrdinalIgnoreCase)) { pick = i; break; }
                    }
                }
                _lst.SelectedIndex = pick;
                _lblStatus.Text = "找到 " + _devices.Count + " 个摄像头。左侧选择，右侧实时预览。";
            }
            else
            {
                _lblStatus.Text = "没有找到摄像头设备。请确认摄像头已连接、驱动正常。";
                _btnOk.Enabled = false;
            }
        }

        private void StartPreview()
        {
            StopPreview();
            if (_lst.SelectedIndex < 0 || _lst.SelectedIndex >= _devices.Count) return;
            string err;
            _preview = DeviceGraph.OpenPreview(_devices[_lst.SelectedIndex], out err);
            if (_preview == null)
            {
                _panel.Frame = null;
                _panel.Invalidate();
                _lblStatus.Text = "预览打不开：" + err + "（可能被其它程序占用，关掉它再刷新）";
                return;
            }
            _frames = 0;
            _lastFpsAt = DateTime.UtcNow;
            _previewSensorLink = "";
            _lastSensorProbe = DateTime.MinValue;
            _timer.Start();
        }

        private void StopPreview()
        {
            _timer.Stop();
            if (_preview != null) { try { _preview.Dispose(); } catch { } _preview = null; }
            _panel.Frame = null;
            _panel.Invalidate();
        }

        private void OnFrameTick(object sender, EventArgs e)
        {
            if (_preview == null) return;
            int copied;
            if (_preview.Grab(out copied))
            {
                _preview.Blit();
                _panel.Frame = _preview.Frame();
                _panel.Invalidate();
                _frames++;
                double sec = (DateTime.UtcNow - _lastFpsAt).TotalSeconds;
                if (sec > 0.8)
                {
                    _lblStatus.Text = string.Format("预览中：{0}  {1:0} fps", _preview.Format, _frames / sec);
                    _frames = 0;
                    _lastFpsAt = DateTime.UtcNow;
                }
                CaptureSensorLink();
            }
        }

        /// <summary>预览打开时把系统传感器报告里的符号链接记下来，运行期优先用它精确匹配。</summary>
        private void CaptureSensorLink()
        {
            if (_previewSensorLink.Length > 0 || !SensorActivity.Available) return;
            DateTime now = DateTime.UtcNow;
            if ((now - _lastSensorProbe).TotalMilliseconds < 500) return;
            _lastSensorProbe = now;
            if (_lst.SelectedIndex < 0 || _lst.SelectedIndex >= _devices.Count) return;
            CameraDevice dev = _devices[_lst.SelectedIndex];
            string key = SensorActivity.Canonical(dev.DevicePath);
            SensorActivity.Report[] reps = SensorActivity.Snapshot();
            for (int i = 0; i < reps.Length; i++)
            {
                bool sameName = string.Equals((reps[i].Friendly ?? "").Trim(), dev.Name.Trim(), StringComparison.OrdinalIgnoreCase);
                bool samePath = key.Length > 0 && string.Equals(SensorActivity.Canonical(reps[i].Link), key, StringComparison.OrdinalIgnoreCase);
                if (reps[i].RawStreaming && (sameName || samePath))
                {
                    _previewSensorLink = reps[i].Link;
                    return;
                }
            }
        }

        private void Confirm()
        {
            if (_lst.SelectedIndex < 0 || _lst.SelectedIndex >= _devices.Count)
            {
                MessageBox.Show(this, "请先选择一个摄像头。", "CamGuard", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            CameraDevice dev = _devices[_lst.SelectedIndex];
            string sensorLink = _previewSensorLink;
            StopPreview();

            Config cfg = new Config();
            cfg.Configured = true;
            cfg.AutoStart = true;
            cfg.Log = _current != null && _current.Log;
            cfg.DeviceName = dev.Name;
            cfg.DevicePath = dev.DevicePath;
            cfg.SensorLink = sensorLink;
            cfg.MonitorIndex = _cboMonitor.SelectedIndex >= 0 ? _cboMonitor.SelectedIndex : 0;
            cfg.DotSize = (int)_numSize.Value;
            cfg.DotMargin = _current != null ? _current.DotMargin : 8;
            cfg.DotColor = _current != null && !string.IsNullOrEmpty(_current.DotColor) ? _current.DotColor : "00E676";
            cfg.Clamp();

            string dir = Path.GetDirectoryName(_target);
            if (string.IsNullOrEmpty(dir)) dir = _baseDir;
            try { Directory.CreateDirectory(dir); } catch { }
            string saveErr = cfg.Save(Path.Combine(dir, "config.ini"));
            if (saveErr != null)
            {
                MessageBox.Show(this, "写入配置失败：" + saveErr, "CamGuard", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string method = Install.SetAutoStart(cfg.AutoStart, _target);
            string autoText = method != null
                ? "已加入开机自启（" + method + "）。"
                : "开机自启写入失败；本次仍会监测，但重启电脑后需要手动打开一次。";
            Logger.Init(Path.Combine(dir, "camguard.log"), cfg.Log);

            MessageBox.Show(this,
                "已启用。\r\n\r\n" +
                "被监测摄像头：" + dev.Name + "\r\n" +
                autoText + "\r\n\r\n" +
                "只有这一个摄像头被别的程序打开时才会亮小绿点。",
                "CamGuard", MessageBoxButtons.OK, MessageBoxIcon.Information);

            ReadyToRun = true;
            ResultConfig = cfg;
            ResultDir = dir;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            StopPreview();
            base.OnFormClosing(e);
        }
    }

    /// <summary>
    /// 绿点 1:1 预览：左右两半分别是深色/浅色背景，中间那颗点按 DIP 绘制，
    /// 与屏幕上真实绿点在物理尺寸上一致（DIP 是换算到英寸的，跨 DPI 也对得上）。
    /// </summary>
    internal sealed class DotPreviewPanel : Panel
    {
        private int _dip = 14;
        private Color _color = Color.FromArgb(0, 230, 118);
        private string _caption = "";
        public float LayoutScale = 1f;
        public float FontScale = 1f;

        public DotPreviewPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(240, 242, 245);
            BorderStyle = BorderStyle.FixedSingle;
        }

        public void SetDot(int dipSize, Color color, string caption)
        {
            _dip = dipSize;
            _color = color;
            _caption = caption ?? "";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w <= 2 || h <= 2) return;
            int half = w / 2;
            int footer = Math.Max(26, (int)Math.Round(26 * LayoutScale));
            int body = Math.Max(10, h - footer);

            using (SolidBrush dark = new SolidBrush(Color.FromArgb(24, 26, 30)))
                g.FillRectangle(dark, 0, 0, half, body);
            using (SolidBrush light = new SolidBrush(Color.FromArgb(247, 248, 250)))
                g.FillRectangle(light, half, 0, w - half, body);
            using (SolidBrush bar = new SolidBrush(Color.FromArgb(233, 236, 241)))
                g.FillRectangle(bar, 0, body, w, footer);

            int dpi = 96;
            try { if (DeviceDpi > 0) dpi = DeviceDpi; } catch { }
            int d = (int)Math.Round(_dip * dpi / 96.0);
            if (d < 3) d = 3;
            if (d > body - 30) d = Math.Max(3, body - 30);

            int cy = body / 2;
            DrawDot(g, half / 2, cy, d, false);
            DrawDot(g, half + (w - half) / 2, cy, d, true);

            using (Font small = new Font("Microsoft YaHei UI", 8F * FontScale))
            using (SolidBrush grey = new SolidBrush(Color.FromArgb(150, 158, 170)))
            {
                g.DrawString("深色背景", small, grey, 14 * LayoutScale, 8 * LayoutScale);
                g.DrawString("浅色背景", small, grey, half + 14 * LayoutScale, 8 * LayoutScale);
            }

            using (Font cap = new Font("Microsoft YaHei UI", 8.5F * FontScale))
            using (SolidBrush ink = new SolidBrush(Color.FromArgb(70, 76, 86)))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(_caption, cap, ink, new RectangleF(0, body, w, footer), sf);
            }
        }

        private void DrawDot(Graphics g, int cx, int cy, int d, bool halo)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float x = cx - d / 2f;
            float y = cy - d / 2f;
            if (halo)
            {
                using (SolidBrush hb = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                    g.FillEllipse(hb, x - 0.7f, y - 0.7f, d + 1.4f, d + 1.4f);
            }
            using (SolidBrush b = new SolidBrush(_color))
                g.FillEllipse(b, x, y, d, d);
        }
    }

    internal sealed class PreviewPanel : Panel
    {
        public Bitmap Frame;
        public float FontScale = 1f;

        public PreviewPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Color.FromArgb(18, 20, 24);
            BorderStyle = BorderStyle.FixedSingle;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.FromArgb(18, 20, 24));
            if (Frame != null && Frame.Width > 0 && Frame.Height > 0)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                Rectangle area = ClientRectangle;
                double sx = area.Width / (double)Frame.Width;
                double sy = area.Height / (double)Frame.Height;
                double s = Math.Min(sx, sy);
                int w = (int)(Frame.Width * s);
                int h = (int)(Frame.Height * s);
                g.DrawImage(Frame, new Rectangle((area.Width - w) / 2, (area.Height - h) / 2, w, h));
            }
            else
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(120, 128, 140)))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString("选择左侧摄像头后这里出画面", new Font("Microsoft YaHei UI", 10F * FontScale), b,
                        new RectangleF(0, 0, Width, Height), sf);
                }
            }
        }
    }
}
