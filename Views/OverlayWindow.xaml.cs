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

        [DllImport("user32.dll")]
        private static extern uint GetDoubleClickTime();

        private double _collapsedLeft;
        private double _collapsedTop;
        private OverlayAnchor _anchor = OverlayAnchor.Right;

        private string _openLabel = "SCtool を開く";
        private string _hotkeyText = "";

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
            UpdateToolTip();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            OwnWindowHelper.MakeNoActivateToolWindow(this);
            OwnWindowHelper.ExcludeFromCapture(this);
        }

        /// <summary>クリックしたときの動作の説明（「SCtool を開く」/「プレビューを開く」）。</summary>
        public void SetOpenLabel(string label)
        {
            _openLabel = label;
            UpdateToolTip();
        }

        /// <summary>ツールチップの撮影の説明にホットキーを添える。</summary>
        public void SetCaptureHotkeyText(string hotkey)
        {
            _hotkeyText = hotkey;
            UpdateToolTip();
        }

        private void UpdateToolTip()
        {
            string capture = string.IsNullOrEmpty(_hotkeyText)
                ? "ダブルクリック：スクリーンショットを撮る"
                : $"ダブルクリック：スクリーンショットを撮る（{_hotkeyText}）";
            Pill.ToolTip = $"クリック：{_openLabel}\n{capture}";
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
