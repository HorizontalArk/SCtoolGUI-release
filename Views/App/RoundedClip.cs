using System;
using System.Windows;
using System.Windows.Media;

namespace SCtoolGui
{
    /// <summary>
    /// 要素を、角ごとに丸みの違う角丸の形で切り抜く。
    /// Border の CornerRadius は背景を丸めるだけで中身（画像など）は切り抜かないため、
    /// 角丸の枠に入れた画像の角がはみ出さないようにするのに使う。
    /// </summary>
    public static class RoundedClip
    {
        /// <summary>要素の今の大きさで、指定の角丸に切り抜く。</summary>
        public static void Apply(FrameworkElement element, CornerRadius radius)
        {
            element.Clip = Create(element.ActualWidth, element.ActualHeight, radius);
        }

        /// <summary>幅×高さの角丸の形。丸みは辺の半分を超えないようにする。</summary>
        public static Geometry Create(double width, double height, CornerRadius radius)
        {
            double max = Math.Max(0, Math.Min(width, height) / 2);
            double tl = Math.Clamp(radius.TopLeft, 0, max);
            double tr = Math.Clamp(radius.TopRight, 0, max);
            double br = Math.Clamp(radius.BottomRight, 0, max);
            double bl = Math.Clamp(radius.BottomLeft, 0, max);

            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(tl, 0), isFilled: true, isClosed: true);
                ctx.LineTo(new Point(width - tr, 0), true, false);
                if (tr > 0) ctx.ArcTo(new Point(width, tr), new Size(tr, tr), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(width, height - br), true, false);
                if (br > 0) ctx.ArcTo(new Point(width - br, height), new Size(br, br), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(bl, height), true, false);
                if (bl > 0) ctx.ArcTo(new Point(0, height - bl), new Size(bl, bl), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(0, tl), true, false);
                if (tl > 0) ctx.ArcTo(new Point(tl, 0), new Size(tl, tl), 0, false, SweepDirection.Clockwise, true, false);
            }
            g.Freeze();
            return g;
        }
    }
}
