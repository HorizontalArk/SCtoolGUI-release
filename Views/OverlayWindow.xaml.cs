using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace SCtoolGui
{
    /// <summary>
    /// 画面の隅に常駐する小さな丸いオーバーレイ。
    /// クリックで SCtool（またはポップアウトウィンドウ）を開き、ダブルクリックで撮影する。
    /// クリックしてもアクティブにならないので、ゲームからフォーカスを奪わずに撮影できる。
    /// 画面キャプチャからは除外する。
    /// </summary>
    public partial class OverlayWindow : Window
    {
        public event Action? OpenRequested;
        public event Action? CaptureRequested;

        // 右クリックメニュー
        public event Action? MenuOpening;
        public event Action? OpenImageRequested;
        public event Action? CopyRequested;
        public event Action? DeleteRequested;
        public event Action<string>? PositionRequested;
        public event Action? PlaceCustomRequested;

        [DllImport("user32.dll")]
        private static extern uint GetDoubleClickTime();

        private double _collapsedLeft;
        private double _collapsedTop;
        private OverlayAnchor _anchor = OverlayAnchor.Right;


        /// <summary>
        /// クリック後、ダブルクリックにならなかったら開くためのタイマー。
        /// ダブルクリックの1回目も「クリック」として届くので、判定時間だけ待ってから開く。
        /// </summary>
        private readonly DispatcherTimer _clickTimer;

        private readonly DispatcherTimer _snapTimer = new() { Interval = TimeSpan.FromMilliseconds(1500) };
        private static readonly Brush SnapBadgeBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x9D, 0x55));
        private readonly Brush? _normalBadgeBrush;

        public OverlayWindow()
        {
            InitializeComponent();
            _normalBadgeBrush = IconBadge.Background;

            uint dbl = 500;
            try { dbl = GetDoubleClickTime(); } catch { }
            _clickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(dbl) };
            _clickTimer.Tick += (_, _) =>
            {
                _clickTimer.Stop();
                OpenRequested?.Invoke();
            };

            _snapTimer.Tick += (_, _) => EndSnap();
            Pill.ToolTip = "クリック：開く\nダブルクリック：撮影";
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            OwnWindowHelper.MakeNoActivateToolWindow(this);
            OwnWindowHelper.ExcludeFromCapture(this);
        }

        /// <summary>
        /// 右クリックメニューの有効/無効とチェックを、本体の状態に合わせる（Menu_Opened から本体経由で呼ばれる）。
        /// </summary>
        /// <param name="hasImage">最後に保存した画像があるか（画像を開く・削除）。</param>
        /// <param name="copyEnabled">コピーできるか（既定のコピー対象しだい）。</param>
        /// <param name="position">いまの位置（チェックを付ける）。</param>
        /// <param name="positionEditable">位置を変えられるか（詳細設定を開いている間は変えない）。</param>
        public void SetMenuState(bool hasImage, bool copyEnabled, string position, bool positionEditable)
        {
            MenuOpenImage.IsEnabled = hasImage;
            MenuDelete.IsEnabled = hasImage;
            MenuCopy.IsEnabled = copyEnabled;
            MenuPosition.IsEnabled = positionEditable;
            foreach (var item in MenuPosition.Items)
            {
                if (item is MenuItem mi && mi.Tag is string tag)
                    mi.IsChecked = tag == position;
            }
        }

        private void Menu_Opened(object sender, RoutedEventArgs e)
        {
            // メニューを開いた瞬間のクリックで「開く」が予約されないようにする
            _clickTimer.Stop();
            MenuOpening?.Invoke();
        }

        private void MenuOpen_Click(object sender, RoutedEventArgs e) => OpenRequested?.Invoke();

        private void MenuCapture_Click(object sender, RoutedEventArgs e)
        {
            // メニューが閉じて描画から消えてから撮影する（メニューは別ウィンドウなので写り込むため）
            Menu.IsOpen = false;
            Dispatcher.BeginInvoke(new Action(() => CaptureRequested?.Invoke()), DispatcherPriority.ContextIdle);
        }

        private void MenuOpenImage_Click(object sender, RoutedEventArgs e) => OpenImageRequested?.Invoke();
        private void MenuCopy_Click(object sender, RoutedEventArgs e) => CopyRequested?.Invoke();
        private void MenuDelete_Click(object sender, RoutedEventArgs e) => DeleteRequested?.Invoke();
        private void MenuPlaceCustom_Click(object sender, RoutedEventArgs e) => PlaceCustomRequested?.Invoke();

        private void MenuPosition_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem mi && mi.Tag is string position) PositionRequested?.Invoke(position);
        }

        /// <summary>
        /// 表示位置を設定する。collapsedLeft/Top はウィンドウの左上（論理ピクセル）。
        /// 丸いアイコン1つで幅は変わらないが、基準の側は保っておく。
        /// </summary>
        public void SetPlacement(double collapsedLeft, double collapsedTop, OverlayAnchor anchor)
        {
            _collapsedLeft = collapsedLeft;
            _collapsedTop = collapsedTop;
            _anchor = anchor;
            Reposition();
        }

        /// <summary>設定位置に置き直す。</summary>
        public void Reposition()
        {
            double w = ActualWidth > 0 ? ActualWidth : OverlayLogic.CollapsedWindowSize;
            Left = OverlayLogic.ExpandedLeft(_collapsedLeft, _anchor, w);
            Top = _collapsedTop;
        }

        /// <summary>
        /// 1回目のクリックで「開く」を予約し、判定時間内に2回目が来たら取り消して撮影する。
        /// 撮影はダブルクリックの瞬間に行うので遅れない。
        /// </summary>
        private void Pill_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (e.ClickCount >= 2)
            {
                _clickTimer.Stop();
                // ToolTip は別ウィンドウなのでキャプチャ除外が効かない。写り込まないよう先に閉じる
                PreviewPopoutWindow.DismissToolTip(Pill);
                CaptureRequested?.Invoke();
                return;
            }
            _clickTimer.Stop();
            _clickTimer.Start();
        }

        /// <summary>
        /// 撮影できたことを知らせる。アイコンがチェックに変わり、緑のリングが広がる。
        /// プレビューを見なくても撮れたとわかるようにする（ホットキー撮影でも同じ）。
        /// </summary>
        public void PlaySnap()
        {
            IconCamera.Visibility = Visibility.Collapsed;
            IconCheck.Visibility = Visibility.Visible;
            IconBadge.Background = SnapBadgeBrush;

            // リングは縦横とも同じ距離（約12px）だけ外へ広げる
            double w = Math.Max(1, Pill.ActualWidth);
            double h = Math.Max(1, Pill.ActualHeight);
            var duration = new Duration(TimeSpan.FromMilliseconds(900));
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            RingScale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(1, (w + 24) / w, duration) { EasingFunction = ease });
            RingScale.BeginAnimation(ScaleTransform.ScaleYProperty,
                new DoubleAnimation(1, (h + 24) / h, duration) { EasingFunction = ease });
            Ring.BeginAnimation(OpacityProperty, new DoubleAnimation(0.9, 0, duration));

            _snapTimer.Stop();
            _snapTimer.Start();
        }

        private void EndSnap()
        {
            _snapTimer.Stop();
            IconCamera.Visibility = Visibility.Visible;
            IconCheck.Visibility = Visibility.Collapsed;
            IconBadge.Background = _normalBadgeBrush;
        }
    }
}
