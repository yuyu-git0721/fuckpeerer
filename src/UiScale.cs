using System;
using System.Drawing;
using System.Windows.Forms;

namespace CamGuard
{
    /// <summary>
    /// 按当前屏幕工作区把固定设计的窗口等比放大/缩小。
    /// 希沃等 4K 大屏常把缩放设为 100%，WinForms 字体自动缩放会让界面挤成一小块，
    /// 这里直接以像素为单位整体缩放（位置、尺寸、字号一起），保证大屏上按钮和文字都够大。
    /// 字号还要除以系统 DPI 比例：高 DPI 下系统本身已把 pt 放大，避免二次放大撑破控件。
    /// </summary>
    internal static class UiScale
    {
        public static float LastFontScale = 1f;

        public static float Apply(Form form, int designWidth, int designHeight,
            float widthFraction, float heightFraction, float min, float max)
        {
            Screen screen = null;
            Rectangle wa;
            try { screen = Screen.FromPoint(Cursor.Position); } catch { }
            if (screen == null) screen = Screen.PrimaryScreen;
            wa = screen.WorkingArea;
            if (wa.Width < 200 || wa.Height < 200) return 1f;

            float kw = wa.Width * widthFraction / designWidth;
            float kh = wa.Height * heightFraction / designHeight;
            float k = Math.Min(kw, kh);
            k = Math.Max(min, Math.Min(max, k));

            // 调试/验收用：CAMGUARD_UI_SCALE=1.8 强制指定缩放
            try
            {
                float ov;
                string env = Environment.GetEnvironmentVariable("CAMGUARD_UI_SCALE");
                if (!string.IsNullOrEmpty(env) && float.TryParse(env, out ov) && ov >= 0.7f && ov <= 2.5f) k = ov;
            }
            catch { }

            float dpiScale = DpiScaleFor(screen);
            float fontScale = k / dpiScale;
            if (fontScale < 0.7f) fontScale = 0.7f;
            if (fontScale > 2.2f) fontScale = 2.2f;
            LastFontScale = fontScale;

            if (k > 1.001f)
            {
                Font baseFont = form.Font;
                ScaleTree(form, k, fontScale);
                if (baseFont != null)
                    form.Font = new Font(baseFont.FontFamily, baseFont.Size * fontScale, baseFont.Style, baseFont.Unit);
            }

            form.AutoScaleMode = AutoScaleMode.None;
            form.ClientSize = new Size((int)Math.Round(designWidth * k), (int)Math.Round(designHeight * k));
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(
                wa.Left + Math.Max(0, (wa.Width - form.Width) / 2),
                wa.Top + Math.Max(0, (wa.Height - form.Height) / 2));
            return k;
        }

        private static float DpiScaleFor(Screen screen)
        {
            try
            {
                System.Collections.Generic.List<Native.MonitorInfo> mons = Native.GetMonitors();
                for (int i = 0; i < mons.Count; i++)
                    if (string.Equals(mons[i].Device, screen.DeviceName, StringComparison.OrdinalIgnoreCase) && mons[i].DpiX > 0)
                        return mons[i].DpiX / 96f;
            }
            catch { }
            return 1f;
        }

        private static void ScaleTree(Control parent, float k, float fontScale)
        {
            foreach (Control c in parent.Controls)
            {
                Rectangle b = c.Bounds;
                c.Bounds = new Rectangle(
                    (int)Math.Round(b.X * k),
                    (int)Math.Round(b.Y * k),
                    (int)Math.Round(b.Width * k),
                    (int)Math.Round(b.Height * k));

                try
                {
                    Font f = c.Font;
                    if (f != null) c.Font = new Font(f.FontFamily, f.Size * fontScale, f.Style, f.Unit);
                }
                catch { }

                ListBox lb = c as ListBox;
                if (lb != null) lb.ItemHeight = Math.Max(16, (int)Math.Round(lb.ItemHeight * k));

                if (c.Controls.Count > 0) ScaleTree(c, k, fontScale);
            }
        }
    }
}
