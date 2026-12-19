using System;
using System.Collections.Generic;

namespace SCtoolGui
{
    /// <summary>撮影後のプレビュー通知の表示設定（AppSettings.PreviewToastMode の値）。</summary>
    public static class PreviewToastMode
    {
        public const string Off = "Off";
        public const string MinimizedOnly = "MinimizedOnly";
        public const string Always = "Always";
    }

    /// <summary>通知の位置（AppSettings.PreviewToastPosition の値）。プリセット6か所かカスタム（端に沿った位置）。</summary>
    public static class PreviewToastPosition
    {
        public const string TopLeft = "TopLeft";
        public const string TopCenter = "TopCenter";
        public const string TopRight = "TopRight";
        public const string BottomLeft = "BottomLeft";
        public const string BottomCenter = "BottomCenter";
        public const string BottomRight = "BottomRight";
        public const string Custom = "Custom";
        public const string Default = BottomRight;

        /// <summary>設定画面のコンボボックスの並び。</summary>
        public static readonly string[] Order = { TopLeft, TopCenter, TopRight, BottomLeft, BottomCenter, BottomRight, Custom };
    }

    /// <summary>通知を出すモニター（AppSettings.PreviewToastMonitor）の特別な値。</summary>
    public static class PreviewToastMonitor
    {
        /// <summary>撮影したウィンドウがあるモニター。</summary>
        public const string Target = "Target";
    }

    /// <summary>通知の出し方（AppSettings.PreviewToastAnimation の値）。</summary>
    public static class PreviewToastAnimation
    {
        public const string Slide = "Slide";
        public const string Fade = "Fade";
        public const string None = "None";
    }

    /// <summary>続けて撮ったとき（AppSettings.PreviewToastBurst の値）。</summary>
    public static class PreviewToastBurst
    {
        public const string Replace = "Replace";
        public const string Stack = "Stack";

        /// <summary>積み重ねる上限。</summary>
        public const int MaxStack = 3;
    }

    /// <summary>通知をクリックしたとき（AppSettings.PreviewToastClick の値）。</summary>
    public static class PreviewToastClick
    {
        public const string OpenImage = "OpenImage";
        public const string OpenFolder = "OpenFolder";
        public const string None = "None";
    }

    /// <summary>
    /// 撮影後のプレビュー通知の表示判定と配置計算。Win32/WPF に触れずにテストできる純粋ロジック。
    ///
    /// 通知は必ず画面のどこかの端にくっつく。オーバーレイと重なったときは、その端に沿って
    /// オーバーレイから離れる向きへずらす（入らなければ反対側）。スライドインもくっついている端から入る。
    /// </summary>
    public static class PreviewToastLogic
    {
        public const int MinSizePercent = 8;
        public const int MaxSizePercent = 40;
        public const int DefaultSizePercent = 20;
        public const int MinDurationSeconds = 1;
        public const int MaxDurationSeconds = 10;

        /// <summary>画面の端からの余白（論理ピクセル）。</summary>
        public const double Margin = 12;

        /// <summary>通知どうし・オーバーレイとの間（論理ピクセル）。</summary>
        public const double Gap = 8;

        /// <summary>サムネイルの縦横比（幅÷高さ）。画像はこの枠に収めて表示する。</summary>
        public const double ThumbnailAspect = 16.0 / 9.0;

        /// <summary>詳細（「保存しました」とファイル名）の欄の高さ。PreviewToastWindow.xaml と一致させる。</summary>
        public const double DetailsHeight = 44;

        /// <summary>この幅より狭いと文字が読めないので、詳細を出さない（論理ピクセル）。</summary>
        public const double MinWidthForDetails = 200;

        /// <summary>
        /// 通知を出すか。ポップアウト中は「ポップアウト中も表示する」がオフなら出さない（プレビューは見えているため）。
        /// 「最小化したときだけ」では、本体が最小化されている（ポップアウト中は本体は最小化して使う）ときに出す。
        /// </summary>
        public static bool ShouldShow(string? mode, bool poppedOut, bool showWhenPoppedOut, bool mainMinimized)
        {
            if (mode != PreviewToastMode.Always && mode != PreviewToastMode.MinimizedOnly) return false;
            if (poppedOut) return showWhenPoppedOut;
            return mode == PreviewToastMode.Always || mainMinimized;
        }

        /// <summary>本体・オーバーレイのメニューに、表示の切り替えを出すか（通知を使う設定のときだけ）。</summary>
        public static bool ShouldShowToggle(string? mode)
            => mode == PreviewToastMode.Always || mode == PreviewToastMode.MinimizedOnly;

        public static int ClampSize(int percent) => Math.Clamp(percent, MinSizePercent, MaxSizePercent);
        public static int ClampDuration(int seconds) => Math.Clamp(seconds, MinDurationSeconds, MaxDurationSeconds);

        /// <summary>通知の幅。モニターの幅に対する割合で決めるので、解像度が違っても見た目の大きさが揃う。</summary>
        public static double Width(int sizePercent, ScreenArea monitor) => Math.Round(monitor.Width * ClampSize(sizePercent) / 100.0);

        /// <summary>カードの角の丸み。PreviewToastWindow.xaml と一致させる。</summary>
        public const double CornerRadius = 10;

        public const int MinBorderWidth = 1;
        public const int MaxBorderWidth = 6;
        public const int DefaultBorderWidth = 1;

        public static int ClampBorderWidth(int width) => Math.Clamp(width, MinBorderWidth, MaxBorderWidth);

        /// <summary>縁の太さ。縁を付けないときは 0。</summary>
        public static double BorderThickness(bool showBorder, int width) => showBorder ? ClampBorderWidth(width) : 0;

        /// <summary>縁の内側（画像の枠）の角の丸み。縁が太いほど小さくして、縁の太さを角でも揃える。</summary>
        public static double InnerCornerRadius(double borderThickness) => Math.Max(0, CornerRadius - borderThickness);

        /// <summary>詳細を出すか（設定でオン、かつ読める幅があるとき）。</summary>
        public static bool ShowsDetails(bool detailsSetting, double width) => detailsSetting && width >= MinWidthForDetails;

        /// <summary>
        /// そのモニターで詳細を出せる一番小さい大きさ（%）。最大にしても足りなければ null。
        /// 詳細がオンでも小さくて出さないとき、画面にそう知らせるのに使う。
        /// </summary>
        public static int? MinSizeForDetails(ScreenArea monitor)
        {
            for (int p = MinSizePercent; p <= MaxSizePercent; p++)
                if (Width(p, monitor) >= MinWidthForDetails) return p;
            return null;
        }

        /// <summary>詳細がオンなのに、小さくて出さないときの説明。出すとき・オフのときは null。</summary>
        public static string? DetailsHiddenNote(bool detailsSetting, int sizePercent, ScreenArea monitor)
        {
            if (!detailsSetting || ShowsDetails(true, Width(sizePercent, monitor))) return null;
            return MinSizeForDetails(monitor) is int min
                ? string.Format(UiText.Toast_DetailsHidden_MinSize, min)
                : UiText.Toast_DetailsHidden_Monitor;
        }

        /// <summary>画像の枠をここまで縦長にする（幅÷高さ）。これより縦長の画像は左右に余白を付けて収める。</summary>
        public const double MinThumbnailAspect = 3.0 / 4.0;

        /// <summary>画像の枠をここまで横長にする（幅÷高さ）。これより横長の画像は上下に余白を付けて収める。</summary>
        public const double MaxThumbnailAspect = 4.0;

        /// <summary>画像の枠の縦横比。画像に合わせ、極端なものは範囲内に収める。分からなければ 16:9。</summary>
        public static double ClampAspect(double aspect)
            => double.IsFinite(aspect) && aspect > 0 ? Math.Clamp(aspect, MinThumbnailAspect, MaxThumbnailAspect) : ThumbnailAspect;

        /// <summary>
        /// 通知の高さ（縁＋画像の枠＋詳細）。幅は大きさの設定で決まり、画像の枠は縁の内側で画像と同じ縦横比にする。
        /// </summary>
        public static double Height(double width, bool showsDetails, double aspect = ThumbnailAspect, double border = 0)
            => Math.Round(Math.Max(0, width - 2 * border) / ClampAspect(aspect)) + 2 * border + (showsDetails ? DetailsHeight : 0);

        /// <summary>
        /// くっつく端。プリセットの隅は左右の端、上中央・下中央は上下の端として扱う
        /// （オーバーレイを避ける向き・スライドインの向き・積み重ねの向きがこれで決まる）。
        /// </summary>
        public static ScreenEdge EdgeOf(string? position, ScreenEdge customEdge) => position switch
        {
            PreviewToastPosition.TopLeft or PreviewToastPosition.BottomLeft => ScreenEdge.Left,
            PreviewToastPosition.TopRight or PreviewToastPosition.BottomRight => ScreenEdge.Right,
            PreviewToastPosition.TopCenter => ScreenEdge.Top,
            PreviewToastPosition.BottomCenter => ScreenEdge.Bottom,
            PreviewToastPosition.Custom => customEdge,
            _ => ScreenEdge.Right,
        };

        /// <summary>未知の値は既定の位置として扱う。カスタムは置いた位置が無ければ既定。</summary>
        public static string EffectivePosition(string? position, bool hasCustom)
        {
            if (position == PreviewToastPosition.Custom) return hasCustom ? position : PreviewToastPosition.Default;
            return Array.IndexOf(PreviewToastPosition.Order, position) >= 0 ? position! : PreviewToastPosition.Default;
        }

        /// <summary>プリセット位置での通知の矩形。area はモニターの作業領域（タスクバーを除く）。</summary>
        public static ScreenArea PlacePreset(string position, ScreenArea area, double w, double h)
        {
            double left = area.Left + Margin, right = area.Right - w - Margin, center = area.Left + (area.Width - w) / 2;
            double top = area.Top + Margin, bottom = area.Bottom - h - Margin;
            var (x, y) = position switch
            {
                PreviewToastPosition.TopLeft => (left, top),
                PreviewToastPosition.TopCenter => (center, top),
                PreviewToastPosition.TopRight => (right, top),
                PreviewToastPosition.BottomLeft => (left, bottom),
                PreviewToastPosition.BottomCenter => (center, bottom),
                _ => (right, bottom),
            };
            return new ScreenArea(x, y, w, h);
        }

        /// <summary>
        /// カスタム位置での通知の矩形。端にくっつけ、端に沿った位置は中心の割合（0〜1）で持つ。
        /// 解像度や縦横比が変わっても、同じ端の同じあたりに出る。端からははみ出さない。
        /// </summary>
        public static ScreenArea PlaceOnEdge(ScreenEdge edge, double along, ScreenArea area, double w, double h)
        {
            double Clamp(double v, double lo, double hi) => Math.Clamp(v, lo, Math.Max(lo, hi));
            if (edge is ScreenEdge.Left or ScreenEdge.Right)
            {
                double x = edge == ScreenEdge.Left ? area.Left + Margin : area.Right - w - Margin;
                double y = Clamp(area.Top + along * area.Height - h / 2, area.Top + Margin, area.Bottom - h - Margin);
                return new ScreenArea(x, y, w, h);
            }
            double cx = Clamp(area.Left + along * area.Width - w / 2, area.Left + Margin, area.Right - w - Margin);
            double cy = edge == ScreenEdge.Top ? area.Top + Margin : area.Bottom - h - Margin;
            return new ScreenArea(cx, cy, w, h);
        }

        /// <summary>
        /// ドラッグ中の通知の中心から、一番近い端と、その端に沿った位置（中心の割合）を決める。
        /// 縦横比の違いで上下の端ばかりが選ばれないよう、上下の距離は幅に合わせて伸ばして比べる。
        /// </summary>
        public static (ScreenEdge edge, double along) SnapToEdge(double centerX, double centerY, ScreenArea area)
        {
            double fx = Math.Clamp(centerX - area.Left, 0, area.Width);
            double fy = Math.Clamp(centerY - area.Top, 0, area.Height);
            double k = area.Height > 0 ? area.Width / area.Height : 1;
            var dist = new (ScreenEdge edge, double d)[]
            {
                (ScreenEdge.Left, fx), (ScreenEdge.Right, area.Width - fx),
                (ScreenEdge.Top, fy * k), (ScreenEdge.Bottom, (area.Height - fy) * k),
            };
            var best = dist[0];
            foreach (var d in dist) if (d.d < best.d) best = d;
            double along = best.edge is ScreenEdge.Left or ScreenEdge.Right
                ? (area.Height > 0 ? fy / area.Height : 0.5)
                : (area.Width > 0 ? fx / area.Width : 0.5);
            return (best.edge, Math.Clamp(along, 0, 1));
        }

        public static bool Intersects(ScreenArea a, ScreenArea b)
            => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

        /// <summary>
        /// オーバーレイと重なっていたら、くっついている端に沿って、オーバーレイから離れる向きへずらす。
        /// その向きで画面に入らなければ反対側へ回す。重なっていなければそのまま。
        /// </summary>
        public static ScreenArea AvoidOverlay(ScreenArea toast, ScreenEdge edge, ScreenArea overlay, ScreenArea area)
        {
            if (!Intersects(toast, overlay)) return toast;
            if (edge is ScreenEdge.Left or ScreenEdge.Right)
            {
                double before = overlay.Top - Gap - toast.Height, after = overlay.Bottom + Gap;
                bool fits(double v) => v >= area.Top && v + toast.Height <= area.Bottom;
                bool preferBefore = overlay.Top + overlay.Height / 2 > toast.Top + toast.Height / 2;
                double y = preferBefore ? (fits(before) ? before : after) : (fits(after) ? after : before);
                return toast with { Top = y };
            }
            double left = overlay.Left - Gap - toast.Width, right = overlay.Right + Gap;
            bool fitsX(double v) => v >= area.Left && v + toast.Width <= area.Right;
            bool preferLeft = overlay.Left + overlay.Width / 2 > toast.Left + toast.Width / 2;
            double x = preferLeft ? (fitsX(left) ? left : right) : (fitsX(right) ? right : left);
            return toast with { Left = x };
        }

        /// <summary>
        /// 積み重ねる向き。上下の端では端から離れる向き、左右の端では画面の中央へ向かう。
        /// 上へ積むなら true。
        /// </summary>
        public static bool StacksUpward(ScreenEdge edge, ScreenArea first, ScreenArea area) => edge switch
        {
            ScreenEdge.Bottom => true,
            ScreenEdge.Top => false,
            _ => first.Top + first.Height / 2 > area.Top + area.Height / 2,
        };

        /// <summary>
        /// 新しい順に並べた通知の高さのうち、画面に入る枚数（最低1、上限 <see cref="PreviewToastBurst.MaxStack"/>）。
        /// 通知の高さは画像の縦横比で変わるので、実際の高さを足して確かめる。
        /// </summary>
        public static int StackCapacity(IReadOnlyList<double> heights, ScreenArea area)
        {
            double room = area.Height - 2 * Margin;
            double used = 0;
            int n = 0;
            while (n < heights.Count && n < PreviewToastBurst.MaxStack)
            {
                used += heights[n] + (n > 0 ? Gap : 0);
                if (used > room) break;
                n++;
            }
            return Math.Max(1, n);
        }

        /// <summary>
        /// 新しい順に並べた通知の矩形。0 番目が first の位置で、あとはそれぞれの高さで積み重ねる向きへ並べる
        /// （幅は大きさの設定で決まるので、どの通知も同じ）。
        /// </summary>
        public static IReadOnlyList<ScreenArea> Stack(ScreenArea first, IReadOnlyList<double> heights, bool upward)
        {
            var list = new List<ScreenArea>(heights.Count);
            if (heights.Count == 0) return list;
            var prev = first with { Height = heights[0] };
            list.Add(prev);
            for (int i = 1; i < heights.Count; i++)
            {
                double top = upward ? prev.Top - Gap - heights[i] : prev.Top + prev.Height + Gap;
                prev = first with { Top = top, Height = heights[i] };
                list.Add(prev);
            }
            return list;
        }

        /// <summary>スライドインで、くっついている端の外から入ってくるときの開始のずれ。</summary>
        public static (double dx, double dy) SlideOffset(ScreenEdge edge, double w, double h) => edge switch
        {
            ScreenEdge.Left => (-(w + 2 * Margin), 0),
            ScreenEdge.Right => (w + 2 * Margin, 0),
            ScreenEdge.Top => (0, -(h + 2 * Margin)),
            _ => (0, h + 2 * Margin),
        };

        /// <summary>保存値（"Left" など）を端に。未知の値は右。</summary>
        public static ScreenEdge ParseEdge(string? value)
            => Enum.TryParse<ScreenEdge>(value, out var e) && Enum.IsDefined(e) ? e : ScreenEdge.Right;
    }
}
