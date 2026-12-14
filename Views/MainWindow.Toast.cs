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
        /// 本体のボタンかオーバーレイのメニューで、通知を一時的に止めているか（設定は変えない）。
        /// オーバーレイの表示切り替えと同じく、次に起動したときや通知の表示設定を変えたときは戻す。
        /// </summary>
        private bool _toastHiddenByUser;

        /// <summary>本体の通知の表示切り替えボタン。</summary>
        private void BtnToastVisible_Changed(object sender, RoutedEventArgs e)
            => SetToastHidden(BtnToastVisible.IsChecked != true);

        /// <summary>通知を一時的に止める／表示に戻す（本体のボタンとオーバーレイのメニューの両方から）。</summary>
        private void SetToastHidden(bool hidden)
        {
            // コードから状態を合わせただけ（UpdateToastToggle）なら何もしない。XAML の初期値でも呼ばれる
            if (hidden == _toastHiddenByUser) return;
            _toastHiddenByUser = hidden;
            if (hidden) CloseAllToasts();
            Log(hidden ? LogMessages.ToastHidden : LogMessages.ToastShown);
            UpdateToastToggle();
        }

        /// <summary>通知の表示切り替えボタンの有無・状態を、設定といまの状態に合わせる。</summary>
        private void UpdateToastToggle()
        {
            var s = _settingsManager.Current;
            BtnToastVisible.Visibility = PreviewToastLogic.ShouldShowToggle(s.PreviewToastMode)
                ? Visibility.Visible : Visibility.Collapsed;
            BtnToastVisible.IsChecked = !_toastHiddenByUser;

            string when = s.PreviewToastMode == PreviewToastMode.MinimizedOnly ? "（最小化したときに表示）" : "";
            BtnToastVisible.ToolTip = _toastHiddenByUser
                ? "プレビュー通知：非表示\nクリックで表示に戻します"
                : $"プレビュー通知：表示{when}\nクリックで一時的に止めます（設定は変わりません）";
        }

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
            if (_isShuttingDown || _toastHiddenByUser) return;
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

                // 幅は大きさの設定で決まる。高さは画像の縦横比に合わせるので、先に画像を読む
                var image = LoadToastImage(imagePath, PreviewToastLogic.Width(s.PreviewToastSize, monitor.Bounds));
                double aspect = image is BitmapSource bmp && bmp.PixelHeight > 0
                    ? (double)bmp.PixelWidth / bmp.PixelHeight
                    : PreviewToastLogic.ThumbnailAspect;
                var layout = PreviewToastLayout.Compute(s, monitor, CurrentOverlayRectOn(monitor), aspect);

                if (s.PreviewToastBurst != PreviewToastBurst.Stack) CloseAllToasts();

                var toast = new PreviewToastWindow(imagePath, image, layout.ShowsDetails, layout.Border,
                    s.PreviewToastTransparency, TimeSpan.FromSeconds(PreviewToastLogic.ClampDuration(s.PreviewToastDuration)))
                {
                    Layout = layout,
                };
                toast.Clicked += () => OnToastClicked(toast);
                toast.Dismissed += t =>
                {
                    _toasts.Remove(t);
                    LayoutToasts();
                };

                _toasts.Insert(0, toast);
                // 画面に入らない古いものは閉じる（閉じると Dismissed で一覧から外れる）
                int capacity = PreviewToastLogic.StackCapacity(ToastHeights(), layout.Area);
                while (_toasts.Count > capacity) _toasts[^1].CloseNow();

                LayoutToasts(skipNewest: true);
                toast.ShowAt(layout.First, layout.Edge, s.PreviewToastAnimation);
            }
            catch { /* 通知は補助。失敗しても撮影は成功している */ }
        }

        /// <summary>出している通知の高さ（新しい順）。画像の縦横比で通知ごとに違う。</summary>
        private List<double> ToastHeights() => _toasts.ConvertAll(t => t.Layout?.Height ?? 0);

        /// <summary>
        /// 積み重ねている通知を並べ直す。0 番目（新しいもの）がその通知の大きさで決めた設定の位置で、
        /// あとはそれぞれの高さで積み重ねる。
        /// </summary>
        private void LayoutToasts(bool skipNewest = false)
        {
            if (_toasts.Count == 0 || _toasts[0].Layout is not PreviewToastLayout newest) return;
            var rects = PreviewToastLogic.Stack(newest.First, ToastHeights(), newest.StacksUpward);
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

        /// <summary>
        /// 配置モードの見本に使う画像。いまプレビューに出ているもの（一時プレビューならそれ、無ければ最後に撮った画像）。
        /// </summary>
        private (string? Path, bool IsTemp) ToastSample()
        {
            if (_isTempPreviewMode && File.Exists(TempPreviewPath)) return (TempPreviewPath, true);
            return (HasLastCapture ? _lastCapturedPath : null, false);
        }

        /// <summary>
        /// オーバーレイの右クリックメニューの「プレビュー通知の位置を設定...」。
        /// 通知を出すモニター（「撮影したウィンドウのモニター」なら撮影対象のあるモニター）を暗くしてドラッグで置き、
        /// 決定したら位置をカスタムにしてその場で保存する。
        /// </summary>
        private void PlaceToastCustomFromMenu()
        {
            var s = _settingsManager.Current;
            bool fixedMonitor = s.PreviewToastMonitor != PreviewToastMonitor.Target;
            var monitor = fixedMonitor
                ? MonitorService.Find(s.PreviewToastMonitor, this)
                : MonitorService.FromWindow((CmbWindows.SelectedItem as WindowItem)?.Handle ?? IntPtr.Zero, this);
            if (monitor == null) return;

            var (samplePath, sampleIsTemp) = ToastSample();
            var placement = PreviewToastPlacementWindow.Create(monitor, PreviewToastSettingsDraft.From(s),
                samplePath, sampleIsTemp, CurrentOverlayRectOn(monitor), VisualTreeHelper.GetDpi(this).DpiScaleX);
            if (placement.ShowDialog() != true) return;

            placement.ApplyTo(s, fixedMonitor);
            _settingsManager.Save();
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
        /// <summary>保存済みの設定から作る（オーバーレイの右クリックメニューから配置モードを開くとき）。</summary>
        public static PreviewToastSettingsDraft From(AppSettings s) => new(
            s.PreviewToastPosition, s.PreviewToastCustomEdge, s.PreviewToastCustomAlong,
            s.PreviewToastSize, s.PreviewToastTransparency, s.PreviewToastShowDetails,
            s.PreviewToastShowBorder, s.PreviewToastBorderWidth, s.PreviewToastAvoidOverlay, s.PreviewToastAnimation);

        /// <summary>この内容で出したときの置き場所（オーバーレイは考えない）。</summary>
        public PreviewToastLayout Layout(MonitorEntry monitor, double aspect = PreviewToastLogic.ThumbnailAspect) => PreviewToastLayout.Compute(new AppSettings
        {
            PreviewToastPosition = Position,
            PreviewToastCustomEdge = CustomEdge,
            PreviewToastCustomAlong = CustomAlong,
            PreviewToastSize = SizePercent,
            PreviewToastShowDetails = ShowDetails,
            PreviewToastShowBorder = ShowBorder,
            PreviewToastBorderWidth = BorderWidth,
            PreviewToastAvoidOverlay = false,
        }, monitor, null, aspect);
    }

    /// <summary>設定とモニターから決めた、通知の大きさと置き場所。</summary>
    public sealed record PreviewToastLayout(
        ScreenArea Area, ScreenEdge Edge, double Width, double Height, bool ShowsDetails, double Border, ScreenArea First, bool StacksUpward)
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
        /// <param name="aspect">画像の縦横比（幅÷高さ）。通知の画像の枠をこれに合わせる。</param>
        public static PreviewToastLayout Compute(AppSettings s, MonitorEntry monitor, ScreenArea? overlay,
            double aspect = PreviewToastLogic.ThumbnailAspect)
        {
            var area = monitor.WorkArea;
            double w = PreviewToastLogic.Width(s.PreviewToastSize, monitor.Bounds);
            bool details = PreviewToastLogic.ShowsDetails(s.PreviewToastShowDetails, w);
            double border = PreviewToastLogic.BorderThickness(s.PreviewToastShowBorder, s.PreviewToastBorderWidth);
            double h = PreviewToastLogic.Height(w, details, aspect, border);

            string position = PreviewToastLogic.EffectivePosition(s.PreviewToastPosition, s.PreviewToastCustomAlong.HasValue);
            var customEdge = PreviewToastLogic.ParseEdge(s.PreviewToastCustomEdge);
            var edge = PreviewToastLogic.EdgeOf(position, customEdge);
            var rect = position == PreviewToastPosition.Custom
                ? PreviewToastLogic.PlaceOnEdge(customEdge, s.PreviewToastCustomAlong!.Value, area, w, h)
                : PreviewToastLogic.PlacePreset(position, area, w, h);

            if (s.PreviewToastAvoidOverlay && overlay is ScreenArea o)
                rect = PreviewToastLogic.AvoidOverlay(rect, edge, o, area);

            return new PreviewToastLayout(area, edge, w, h, details, border, rect, PreviewToastLogic.StacksUpward(edge, rect, area));
        }
    }
}
