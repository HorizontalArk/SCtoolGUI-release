using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SCtoolGui
{
    /// <summary>
    /// 撮影後のプレビュー通知。撮影するたびに、設定の端へ小さなカードを一時的に出す。
    /// 続けて撮ったときは差し替えるか、画面に入る枚数（最大3枚）まで積み重ねる。
    /// </summary>
    public partial class MainWindow
    {
        /// <summary>出している通知。新しい順。</summary>
        private readonly List<PreviewToastWindow> _toasts = new();

        /// <summary>
        /// 撮影したあと、通知を出すまで待つ時間。撮影のために対象を前面へ出したとき、対象が前面になりきる
        /// （全画面のアプリが最前面を取り直すなど）より先に出すと、通知がいったん対象の後ろへ回ってちらつくため。
        /// </summary>
        private static readonly TimeSpan ToastShowDelay = TimeSpan.FromMilliseconds(150);

        /// <summary>撮影した直後に呼ぶ。撮影の後始末と前面の切り替えが落ち着いてから出す。</summary>
        private void ShowPreviewToast(string imagePath, IntPtr targetWindow)
        {
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = ToastShowDelay };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                ShowPreviewToastNow(imagePath, targetWindow);
            };
            timer.Start();
        }

        /// <summary>通知を出す。設定と各ウィンドウの状態で、出さないこともある。</summary>
        private void ShowPreviewToastNow(string imagePath, IntPtr targetWindow)
        {
            if (_isShuttingDown) return;
            var s = _settingsManager.Current;
            if (!PreviewToastLogic.ShouldShow(
                    s.PreviewToastMode, IsPreviewPoppedOut, s.PreviewToastShowWhenPoppedOut,
                    this.WindowState == WindowState.Minimized))
                return;

            try
            {
                var monitor = s.PreviewToastMonitor == PreviewToastMonitor.Target
                    ? MonitorService.FromWindow(targetWindow, this)
                    : MonitorService.Find(s.PreviewToastMonitor, this);
                if (monitor == null) return;

                var layout = PreviewToastLayout.Compute(s, monitor, CurrentOverlayRectOn(monitor));
                var image = LoadToastImage(imagePath, layout.Width);

                if (s.PreviewToastBurst != PreviewToastBurst.Stack) CloseAllToasts();

                var toast = new PreviewToastWindow(imagePath, image, layout.ShowsDetails,
                    PreviewToastLogic.BorderThickness(s.PreviewToastShowBorder, s.PreviewToastBorderWidth),
                    s.PreviewToastTransparency, TimeSpan.FromSeconds(PreviewToastLogic.ClampDuration(s.PreviewToastDuration)));
                toast.Clicked += () => OnToastClicked(toast);
                toast.Dismissed += t =>
                {
                    _toasts.Remove(t);
                    LayoutToasts(layout);
                };

                _toasts.Insert(0, toast);
                // 画面に入らない古いものは閉じる（閉じると Dismissed で一覧から外れる）
                int capacity = PreviewToastLogic.StackCapacity(layout.Height, layout.Area);
                while (_toasts.Count > capacity) _toasts[^1].CloseNow();

                LayoutToasts(layout, skipNewest: true);
                toast.ShowAt(layout.First, layout.Edge, s.PreviewToastAnimation);
            }
            catch { /* 通知は補助。失敗しても撮影は成功している */ }
        }

        /// <summary>積み重ねている通知を並べ直す。0 番目（新しいもの）が設定の位置。</summary>
        private void LayoutToasts(PreviewToastLayout layout, bool skipNewest = false)
        {
            var rects = PreviewToastLogic.Stack(layout.First, _toasts.Count, layout.StacksUpward);
            for (int i = skipNewest ? 1 : 0; i < _toasts.Count; i++) _toasts[i].MoveTo(rects[i]);
        }

        private void OnToastClicked(PreviewToastWindow toast)
        {
            switch (_settingsManager.Current.PreviewToastClick)
            {
                case PreviewToastClick.None:
                    return;
                case PreviewToastClick.OpenFolder:
                    string? dir = Path.GetDirectoryName(toast.ImagePath);
                    if (!string.IsNullOrEmpty(dir)) OpenFolder(dir);
                    break;
                default:
                    if (File.Exists(toast.ImagePath)) OpenImage(toast.ImagePath);
                    break;
            }
            toast.Dismiss();
        }

        private void CloseAllToasts()
        {
            foreach (var t in _toasts.ToArray()) t.CloseNow();
            _toasts.Clear();
        }

        /// <summary>
        /// そのモニターに今出ているオーバーレイの丸ボタンの場所。出ていなければ null。
        /// （ウィンドウにはリング用の余白があるので、丸ボタンの部分だけを避ける対象にする）
        /// </summary>
        private ScreenArea? CurrentOverlayRectOn(MonitorEntry monitor)
        {
            if (_appOverlay == null || !_appOverlay.IsVisible) return null;
            if (_overlayPlacement.Monitor?.DeviceName != monitor.DeviceName) return null;
            return PreviewToastLayout.OverlayPill(_appOverlay.Left, _appOverlay.Top);
        }

        private ImageSource? LoadToastImage(string path, double width)
            => PreviewToastLayout.LoadImage(path, width, VisualTreeHelper.GetDpi(this).DpiScaleX);
    }

    /// <summary>
    /// 詳細設定で編集中（保存前）の、通知の位置と見た目。配置モードのはじめの状態に使う。
    /// </summary>
    public sealed record PreviewToastSettingsDraft(
        string Position, string CustomEdge, double? CustomAlong,
        int SizePercent, int Transparency, bool ShowDetails, bool ShowBorder, int BorderWidth, bool AvoidOverlay, string Animation)
    {
        /// <summary>この内容で出したときの置き場所（オーバーレイは考えない）。</summary>
        public PreviewToastLayout Layout(MonitorEntry monitor) => PreviewToastLayout.Compute(new AppSettings
        {
            PreviewToastPosition = Position,
            PreviewToastCustomEdge = CustomEdge,
            PreviewToastCustomAlong = CustomAlong,
            PreviewToastSize = SizePercent,
            PreviewToastShowDetails = ShowDetails,
            PreviewToastAvoidOverlay = false,
        }, monitor, null);
    }

    /// <summary>設定とモニターから決めた、通知の大きさと置き場所。</summary>
    public sealed record PreviewToastLayout(
        ScreenArea Area, ScreenEdge Edge, double Width, double Height, bool ShowsDetails, ScreenArea First, bool StacksUpward)
    {
        /// <summary>オーバーレイのウィンドウ左上から、丸ボタン（42px、まわりに 14px の余白）の場所。</summary>
        public static ScreenArea OverlayPill(double windowLeft, double windowTop)
        {
            const double pill = 42;
            double inset = (OverlayLogic.CollapsedWindowSize - pill) / 2;
            return new ScreenArea(windowLeft + inset, windowTop + inset, pill, pill);
        }

        /// <summary>通知に出す画像。通知の大きさに合わせて縮めて読み込む（大きな画像でもメモリを食わない）。</summary>
        public static ImageSource? LoadImage(string? path, double width, double dpiScale)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bi.UriSource = new Uri(path);
                bi.DecodePixelWidth = Math.Max(1, (int)Math.Ceiling(width * dpiScale));
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch { return null; }
        }

        /// <summary>
        /// 通知の置き場所を決める。モニターの作業領域（タスクバーを除く）の端にくっつけ、
        /// オーバーレイを避ける設定なら重ならないようずらす。
        /// </summary>
        public static PreviewToastLayout Compute(AppSettings s, MonitorEntry monitor, ScreenArea? overlay,
            int? sizeOverride = null, bool? detailsOverride = null)
        {
            var area = monitor.WorkArea;
            double w = PreviewToastLogic.Width(sizeOverride ?? s.PreviewToastSize, monitor.Bounds);
            bool details = PreviewToastLogic.ShowsDetails(detailsOverride ?? s.PreviewToastShowDetails, w);
            double h = PreviewToastLogic.Height(w, details);

            string position = PreviewToastLogic.EffectivePosition(s.PreviewToastPosition, s.PreviewToastCustomAlong.HasValue);
            var customEdge = PreviewToastLogic.ParseEdge(s.PreviewToastCustomEdge);
            var edge = PreviewToastLogic.EdgeOf(position, customEdge);
            var rect = position == PreviewToastPosition.Custom
                ? PreviewToastLogic.PlaceOnEdge(customEdge, s.PreviewToastCustomAlong!.Value, area, w, h)
                : PreviewToastLogic.PlacePreset(position, area, w, h);

            if (s.PreviewToastAvoidOverlay && overlay is ScreenArea o)
                rect = PreviewToastLogic.AvoidOverlay(rect, edge, o, area);

            return new PreviewToastLayout(area, edge, w, h, details, rect, PreviewToastLogic.StacksUpward(edge, rect, area));
        }
    }
}
