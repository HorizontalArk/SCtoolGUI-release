using System;
using System.Collections.Generic;
using System.Windows.Media.Imaging;

namespace SCtoolGui
{
    /// <summary>
    /// プレビュー通知の出し入れ。続けて出したときは差し替えるか、画面に入る枚数（最大3枚）まで積み重ねる。
    /// 撮影後の本番の通知と、詳細設定の「通知をプレビュー」で同じ見え方にするため、両方からこれを使う。
    /// </summary>
    public sealed class PreviewToastPresenter
    {
        /// <summary>出している通知。新しい順。</summary>
        private readonly List<PreviewToastWindow> _toasts = new();

        /// <summary>差し替えで引っ込んでいる途中の通知。並べ直しや枚数の計算には入れない。</summary>
        private readonly List<PreviewToastWindow> _leaving = new();

        /// <summary>通知がクリックされた。</summary>
        public event Action<PreviewToastWindow>? Clicked;

        /// <summary>通知を1枚出す。</summary>
        /// <param name="imagePath">通知に出す画像。見本では無くてもよい。</param>
        /// <param name="overlay">避ける対象のオーバーレイの場所。出ていなければ null。</param>
        /// <param name="isSample">詳細設定から試しに出す見本か。本番と見分けられる表示を付ける。</param>
        public void Show(string? imagePath, AppSettings s, MonitorEntry monitor, ScreenArea? overlay, double dpiScale, bool isSample = false)
        {
            // 幅は大きさの設定で決まる。高さは画像の縦横比に合わせるので、先に画像を読む
            var image = PreviewToastLayout.LoadImage(imagePath, PreviewToastLogic.Width(s.PreviewToastSize, monitor.Bounds), dpiScale);
            double aspect = image is BitmapSource bmp && bmp.PixelHeight > 0
                ? (double)bmp.PixelWidth / bmp.PixelHeight
                : PreviewToastLogic.ThumbnailAspect;
            var layout = PreviewToastLayout.Compute(s, monitor, overlay, aspect);

            if (s.PreviewToastBurst != PreviewToastBurst.Stack) DismissForReplace();

            var toast = new PreviewToastWindow(imagePath ?? "", image, layout.ShowsDetails, layout.Border,
                s.PreviewToastTransparency, TimeSpan.FromSeconds(PreviewToastLogic.ClampDuration(s.PreviewToastDuration)), isSample)
            {
                Layout = layout,
            };
            toast.Clicked += () => Clicked?.Invoke(toast);
            toast.Dismissed += t =>
            {
                _leaving.Remove(t);
                // 差し替えで引っ込んだ古い通知なら、今出ている通知の並びには関係しない
                if (_toasts.Remove(t)) Arrange();
            };

            _toasts.Insert(0, toast);
            // 画面に入らない古いものは閉じる（閉じると Dismissed で一覧から外れる）
            int capacity = PreviewToastLogic.StackCapacity(Heights(), layout.Area);
            while (_toasts.Count > capacity) _toasts[^1].CloseNow();

            Arrange(skipNewest: true);
            toast.ShowAt(layout.First, layout.Edge, s.PreviewToastAnimation);
        }

        /// <summary>出している通知をすべて、引っ込めずにすぐ閉じる。</summary>
        public void CloseAll()
        {
            foreach (var t in _toasts.ToArray()) t.CloseNow();
            _toasts.Clear();
            foreach (var t in _leaving.ToArray()) t.CloseNow();
            _leaving.Clear();
        }

        /// <summary>
        /// 差し替え：出ている通知を、その通知の「表示のしかた」で引っ込める。
        /// 新しい通知が遅れないよう、引っ込み終わるのは待たない。
        /// </summary>
        private void DismissForReplace()
        {
            var old = _toasts.ToArray();
            _toasts.Clear();
            _leaving.AddRange(old);
            foreach (var t in old) t.Dismiss();
        }

        /// <summary>前面を取った他のウィンドウの下に隠れないよう、最前面に置き直す。</summary>
        public void ReassertTopmost()
        {
            foreach (var t in _toasts) OwnWindowHelper.ReassertTopmost(t);
        }

        /// <summary>出している通知の高さ（新しい順）。画像の縦横比で通知ごとに違う。</summary>
        private List<double> Heights() => _toasts.ConvertAll(t => t.Layout?.Height ?? 0);

        /// <summary>
        /// 積み重ねている通知を並べ直す。0 番目（新しいもの）がその通知の大きさで決めた設定の位置で、
        /// あとはそれぞれの高さで積み重ねる。
        /// </summary>
        private void Arrange(bool skipNewest = false)
        {
            if (_toasts.Count == 0 || _toasts[0].Layout is not PreviewToastLayout newest) return;
            var rects = PreviewToastLogic.Stack(newest.First, Heights(), newest.StacksUpward);
            for (int i = skipNewest ? 1 : 0; i < _toasts.Count; i++) _toasts[i].MoveTo(rects[i]);
        }
    }
}
