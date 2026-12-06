using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace CamGuard
{
    /// <summary>
    /// 屏幕顶部正中那颗小绿点。分层窗口 + 逐像素 alpha，不吃鼠标、不进任务栏、不抢焦点。
    /// 尺寸按目标显示器的真实 DPI 换算，100 寸 4K 屏上依然是一个小点。
    /// </summary>
    internal sealed class DotForm : Form
    {
        private readonly Config _cfg;
        private Color _color = Color.FromArgb(0, 230, 118);
        private int _diameter = 14;
        private int _extent = 18;
        private int _left, _top;

        public bool DotVisible { get; private set; }

        public DotForm(Config cfg)
        {
            _cfg = cfg;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            MinimizeBox = false;
            MaximizeBox = false;
            ControlBox = false;
            Text = "CamGuard";
            Size = new Size(18, 18);
            SetStyle(ControlStyles.UserPaint, true);

            try
            {
                string hex = (_cfg.DotColor ?? "00E676").Trim();
                if (hex.Length == 7 && hex[0] == '#') hex = hex.Substring(1);
                if (hex.Length == 6)
                {
                    int r = Convert.ToInt32(hex.Substring(0, 2), 16);
                    int g = Convert.ToInt32(hex.Substring(2, 2), 16);
                    int b = Convert.ToInt32(hex.Substring(4, 2), 16);
                    _color = Color.FromArgb(r, g, b);
                }
            }
            catch { }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080;   // WS_EX_TOOLWINDOW  不进 alt-tab
                cp.ExStyle |= 0x00080000;   // WS_EX_LAYERED
                cp.ExStyle |= 0x00000008;   // WS_EX_TOPMOST
                cp.ExStyle |= 0x00000020;   // WS_EX_TRANSPARENT 鼠标穿透
                cp.ExStyle |= 0x08000000;   // WS_EX_NOACTIVATE
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        /// <summary>按当前显示器 DPI 与配置重新计算位置和直径。</summary>
        public void Relayout()
        {
            System.Collections.Generic.List<Native.MonitorInfo> monitors = Native.GetMonitors();
            Native.MonitorInfo mon = Native.PickMonitor(monitors, _cfg.MonitorIndex);
            if (mon == null) return;
            double scale = mon.DpiX / 96.0;
            if (scale < 0.5 || scale > 6.0) scale = 1.0;
            _diameter = Math.Max(4, (int)Math.Round(_cfg.DotSize * scale));
            _extent = _diameter + 4;
            int margin = (int)Math.Round(_cfg.DotMargin * scale);
            _left = mon.Bounds.Left + (mon.Bounds.Width - _extent) / 2;
            _top = mon.Bounds.Top + margin;
        }

        public void ShowDot()
        {
            DotVisible = true;
            Reassert();
        }

        /// <summary>每秒钟自愈一次：重新定位/重绘/显示/压顶，防止休眠唤醒或 DWM 重排后丢失。</summary>
        public void Reassert()
        {
            if (!DotVisible) return;
            Relayout();
            if (!IsHandleCreated) CreateHandle();
            Render();
            if (!Visible) Show();
            TopMost = true;
            DispatchTopMost();
        }

        public void HideDot()
        {
            if (DotVisible || Visible)
            {
                try { Hide(); } catch { }
            }
            DotVisible = false;
        }

        /// <summary>被全屏应用或其它置顶窗口压住时，周期性把自己捞回最上层。</summary>
        public void DispatchTopMost()
        {
            if (!IsHandleCreated || !Visible) return;
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        private void Render()
        {
            using (Bitmap bmp = new Bitmap(_extent, _extent, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    float o = (_extent - _diameter) / 2f;
                    // 一圈极淡的暗色描边，让绿点在白底上也能看清
                    using (SolidBrush halo = new SolidBrush(Color.FromArgb(80, 0, 0, 0)))
                        g.FillEllipse(halo, o - 0.7f, o - 0.7f, _diameter + 1.4f, _diameter + 1.4f);
                    using (SolidBrush brush = new SolidBrush(_color))
                        g.FillEllipse(brush, o, o, _diameter, _diameter);
                }
                Push(bmp);
            }
        }

        private void Push(Bitmap bmp)
        {
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0));
            IntPtr old = Native.SelectObject(memDc, hBmp);
            try
            {
                Native.POINT src = new Native.POINT(0, 0);
                Native.POINT dst = new Native.POINT(_left, _top);
                Native.SIZE size = new Native.SIZE(_extent, _extent);
                Native.BLENDFUNCTION blend = new Native.BLENDFUNCTION();
                blend.BlendOp = Native.AC_SRC_OVER;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = Native.AC_SRC_ALPHA;
                Native.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src,
                    0, ref blend, Native.ULW_ALPHA);
            }
            finally
            {
                Native.SelectObject(memDc, old);
                Native.DeleteObject(hBmp);
                Native.DeleteDC(memDc);
                Native.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }
    }
}
