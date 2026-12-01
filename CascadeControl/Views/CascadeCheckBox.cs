using CascadeControl.Trees;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;

namespace CascadeControl.Views
{
    /// <summary>
    /// Columns 與 Diagram 共用的三態勾選框規則：狀態怎麼算、點了怎麼切換、用向量怎麼畫。
    /// </summary>
    internal static class CascadeCheckBox
    {
        /// <summary>
        /// 系統勾選框的大小（96 DPI 下是 13×13），各種狀態都一樣大，量一次就好。
        /// </summary>
        public static readonly Size GlyphSize = MeasureGlyph();

        /// <summary>
        /// 由節點的勾選情形決定勾選框的狀態：未勾 → Unchecked，全勾 → Checked，其他已勾的情況 → Mixed。
        /// </summary>
        public static CheckBoxState StateOf(bool isChecked, bool isFullyChecked, bool enabled = true)
        {
            var offset = enabled ? 0 : 3;
            var baseState = !isChecked ? CheckBoxState.UncheckedNormal : isFullyChecked ? CheckBoxState.CheckedNormal : CheckBoxState.MixedNormal;
            return baseState + offset;
        }

        /// <summary>
        /// 點勾選框與 Space 共用：一般是 Toggle；withSubtree（按住 Shift）時還沒全勾就連同子孫一起勾，已經全勾就取消。
        /// </summary>
        public static void Toggle(MenuCheckSet set, MenuNode node, bool withSubtree)
        {
            if (set == null) return;

            if (!withSubtree) set.Toggle(node);
            else if (set.IsFullyChecked(node)) set.Uncheck(node);
            else set.CheckSubtree(node);
        }

        // 以 13×13 的格子設計（系統勾選框在 96 DPI 的大小），再依 bounds 縮放。
        private const float DESIGN_SIZE = 13f;
        private const float CORNER_RADIUS = 2.5f;

        private static readonly Color NORMAL_BORDER = Color.FromArgb(0x62, 0x62, 0x62);
        private static readonly Color NORMAL_BACK = Color.FromArgb(0xF3, 0xF3, 0xF3);
        private static readonly Color NORMAL_ACCENT = Color.FromArgb(0x00, 0x5F, 0xB8);
        private static readonly Color DISABLED_BORDER = Color.FromArgb(0xC3, 0xC3, 0xC3);
        private static readonly Color DISABLED_BACK = Color.FromArgb(0xF9, 0xF9, 0xF9);

        /// <summary>
        /// 用向量畫一個仿系統外觀的勾選框：Unchecked 是圓角空框，Mixed 是實心圓角框加白色橫線，Checked 是實心圓角框加白色勾。
        /// 不靠點陣圖，所以 Graphics 有縮放轉換（放大）時邊緣仍然平滑。
        /// </summary>
        public static void Draw(Graphics g, RectangleF bounds, CheckBoxState state)
        {
            var isDisabled = state == CheckBoxState.UncheckedDisabled || state == CheckBoxState.CheckedDisabled || state == CheckBoxState.MixedDisabled;
            var isMixed = state == CheckBoxState.MixedNormal || state == CheckBoxState.MixedHot || state == CheckBoxState.MixedPressed || state == CheckBoxState.MixedDisabled;
            var isChecked = state == CheckBoxState.CheckedNormal || state == CheckBoxState.CheckedHot || state == CheckBoxState.CheckedPressed || state == CheckBoxState.CheckedDisabled;

            var sx = bounds.Width / DESIGN_SIZE;
            var sy = bounds.Height / DESIGN_SIZE;
            var unit = Math.Min(sx, sy);
            PointF P(float x, float y) => new PointF(bounds.X + (x * sx), bounds.Y + (y * sy));

            var smoothing = g.SmoothingMode;
            var offset = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            try
            {
                var filled = isChecked || isMixed;
                var border = isDisabled ? DISABLED_BORDER : NORMAL_BORDER;
                var fill = filled ? (isDisabled ? DISABLED_BORDER : NORMAL_ACCENT) : (isDisabled ? DISABLED_BACK : NORMAL_BACK);

                if (filled)
                {
                    using (var path = RoundedRect(bounds, CORNER_RADIUS * unit))
                    using (var brush = new SolidBrush(fill))
                    {
                        g.FillPath(brush, path);
                    }
                }
                else
                {
                    var inner = RectangleF.Inflate(bounds, -0.5f * unit, -0.5f * unit);
                    using (var path = RoundedRect(inner, (CORNER_RADIUS - 0.5f) * unit))
                    using (var brush = new SolidBrush(fill))
                    using (var pen = new Pen(border, unit))
                    {
                        g.FillPath(brush, path);
                        g.DrawPath(pen, path);
                    }
                }

                if (!filled) return;

                using (var pen = new Pen(Color.White, unit) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    if (isMixed) g.DrawLine(pen, P(3.5f, 6.5f), P(9.5f, 6.5f));
                    else g.DrawLines(pen, new[] { P(3.5f, 6.75f), P(5.5f, 8.75f), P(9.5f, 4.75f) });
                }
            }
            finally
            {
                g.SmoothingMode = smoothing;
                g.PixelOffsetMode = offset;
            }
        }

        private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            var path = new GraphicsPath();
            var d = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
            if (d <= 0.5f)
            {
                path.AddRectangle(bounds);
                return path;
            }

            path.AddArc(bounds.Left, bounds.Top, d, d, 180f, 90f);
            path.AddArc(bounds.Right - d, bounds.Top, d, d, 270f, 90f);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0f, 90f);
            path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        private static Size MeasureGlyph()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero))
            {
                return CheckBoxRenderer.GetGlyphSize(g, CheckBoxState.UncheckedNormal);
            }
        }
    }
}
