using CascadeControl.Trees;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;

namespace CascadeControl.Views
{
    /// <summary>
    /// Columns 與 Diagram 共用的三態勾選框規則：狀態怎麼算、點了怎麼切換、用系統外觀怎麼畫。
    /// </summary>
    internal static class CascadeCheckBox
    {
        private static readonly Dictionary<CheckBoxState, Bitmap> GLYPHS = new Dictionary<CheckBoxState, Bitmap>();

        /// <summary>
        /// 系統勾選框的大小（96 DPI 下是 13×13），各種狀態都一樣大，量一次就好。
        /// </summary>
        public static readonly Size GlyphSize = MeasureGlyph();

        /// <summary>
        /// 由節點的勾選情形決定勾選框的狀態：未勾 → Unchecked，全勾 → Checked，其他已勾的情況 → Mixed。
        /// </summary>
        public static CheckBoxState StateOf(bool isChecked, bool isFullyChecked, bool enabled = true, bool hot = false, bool pressed = false)
        {
            var offset = !enabled ? 3 : pressed ? 2 : hot ? 1 : 0;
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

        /// <summary>
        /// 畫一個系統勾選框。先畫成 <see cref="GlyphSize"/> 大小的點陣圖並快取，再縮放到 <paramref name="bounds"/>，
        /// 所以 Graphics 有縮放轉換時勾選框也會跟著縮放。
        /// </summary>
        public static void Draw(Graphics g, RectangleF bounds, CheckBoxState state)
        {
            var glyph = GlyphOf(state);

            var mode = g.InterpolationMode;
            var offset = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(glyph, bounds, new RectangleF(0, 0, glyph.Width, glyph.Height), GraphicsUnit.Pixel);
            g.InterpolationMode = mode;
            g.PixelOffsetMode = offset;
        }

        private static Bitmap GlyphOf(CheckBoxState state)
        {
            lock (GLYPHS)
            {
                if (GLYPHS.TryGetValue(state, out var glyph)) return glyph;

                glyph = new Bitmap(GlyphSize.Width, GlyphSize.Height);
                using (var g = Graphics.FromImage(glyph))
                {
                    CheckBoxRenderer.DrawCheckBox(g, Point.Empty, state);
                }

                GLYPHS[state] = glyph;
                return glyph;
            }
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
