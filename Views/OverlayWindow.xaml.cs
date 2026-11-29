using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace SCtoolGui
{
    /// <summary>
    /// 画面の隅に常駐する小さなオーバーレイ。押すと SCtool（またはポップアウトウィンドウ）を開き、
    /// ポインタを乗せると撮影ボタンが出る。クリックしてもアクティブにならないので、
    /// ゲームからフォーカスを奪わずに撮影できる。画面キャプチャからは除外する。
    /// </summary>
    public partial class OverlayWindow : Window
    {
        public event Action? OpenRequested;
        public event Action? CaptureRequested;

        private double _collapsedLeft;
        private double _collapsedTop;
        private OverlayAnchor _anchor = OverlayAnchor.Right;
        private string _openLabel = "SCtool を開く";
        private bool _isHovered;
        private bool _showSavedLabel;
        private readonly DispatcherTimer _snapTimer = new() { Interval = TimeSpan.FromMilliseconds(1500) };

        private static readonly Brush SnapBadgeBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x9D, 0x55));
        private Brush? _normalBadgeBrush;

        public OverlayWindow()
        {
            InitializeComponent();
            _normalBadgeBrush = IconBadge.Background;
            _snapTimer.Tick += (_, _) => EndSnap();
            SizeChanged += (_, _) => Reposition();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            OwnWindowHelper.MakeNoActivateToolWindow(this);
            OwnWindowHelper.ExcludeFromCapture(this);
        }

        /// <summary>押したときの動作の説明（「SCtool を開く」/「プレビューを開く」）。</summary>
        public void SetOpenLabel(string label)
        {
            _openLabel = label;
            BtnOpen.ToolTip = label;
            UpdateExpanded();
        }

        /// <summary>撮影ボタンのツールチップにホットキーを添える。</summary>
        public void SetCaptureHotkeyText(string hotkey)
            => BtnCapture.ToolTip = $"スクリーンショットを撮る（{hotkey}）";

        /// <summary>
        /// 表示位置を設定する。collapsedLeft/Top はアイコンだけのときのウィンドウの左上（論理ピクセル）。
        /// anchor の側を動かさずに広がるので、右寄せなら左へ広がるよう並びを反転する。
        /// </summary>
        public void SetPlacement(double collapsedLeft, double collapsedTop, OverlayAnchor anchor)
        {
            _collapsedLeft = collapsedLeft;
            _collapsedTop = collapsedTop;
            _anchor = anchor;
            ApplyOrder(anchor == OverlayAnchor.Right);
            Reposition();
        }

        /// <summary>
        /// 並び順を切り替える。右寄せは［撮影］［文字］［アイコン］、それ以外は［アイコン］［文字］［撮影］。
        /// 基準の端にアイコンが残るので、広がっても押す位置が動かない。
        /// </summary>
        private void ApplyOrder(bool rightAnchored)
        {
            PillContent.Children.Clear();
            OpenContent.Children.Clear();
            if (rightAnchored)
            {
                OpenContent.Children.Add(TxtLabel);
                OpenContent.Children.Add(IconBadge);
                TxtLabel.Margin = new Thickness(10, 0, 8, 0);
                PillContent.Children.Add(BtnCapture);
                PillContent.Children.Add(BtnOpen);
            }
            else
            {
                OpenContent.Children.Add(IconBadge);
                OpenContent.Children.Add(TxtLabel);
                TxtLabel.Margin = new Thickness(8, 0, 10, 0);
                PillContent.Children.Add(BtnOpen);
                PillContent.Children.Add(BtnCapture);
            }
        }

        /// <summary>設定位置に置き直す。広がって幅が変わるたびに呼ぶ（基準の側は動かさない）。</summary>
        public void Reposition()
        {
            double w = ActualWidth > 0 ? ActualWidth : OverlayLogic.CollapsedWindowSize;
            Left = OverlayLogic.ExpandedLeft(_collapsedLeft, _anchor, w);
            Top = _collapsedTop;
        }

        private void Root_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            _isHovered = true;
            UpdateExpanded();
        }

        private void Root_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            _isHovered = false;
            UpdateExpanded();
        }

        /// <summary>ポインタが乗っている間は文字と撮影ボタンを出す。撮影直後は「保存しました」を出す。</summary>
        private void UpdateExpanded()
        {
            TxtLabel.Text = _showSavedLabel ? "保存しました" : _openLabel;
            TxtLabel.Visibility = (_isHovered || _showSavedLabel) ? Visibility.Visible : Visibility.Collapsed;
            BtnCapture.Visibility = _isHovered ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>
        /// 撮影できたことを知らせる。アイコンがチェックに変わり、緑のリングが広がる。
        /// withLabel が true（オーバーレイのボタンで撮影）なら「保存しました」も出す。
        /// ホットキー撮影ではアイコンとリングだけにする。
        /// </summary>
        public void PlaySnap(bool withLabel)
        {
            IconCamera.Visibility = Visibility.Collapsed;
            IconCheck.Visibility = Visibility.Visible;
            IconBadge.Background = SnapBadgeBrush;
            _showSavedLabel = withLabel;
            UpdateExpanded();
            UpdateLayout();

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
            _showSavedLabel = false;
            UpdateExpanded();
        }

        private void BtnOpen_Click(object sender, RoutedEventArgs e) => OpenRequested?.Invoke();
        private void BtnCapture_Click(object sender, RoutedEventArgs e)
        {
            // ToolTip は別ウィンドウなのでキャプチャ除外が効かない。写り込まないよう先に閉じる
            PreviewPopoutWindow.DismissToolTip(BtnCapture);
            CaptureRequested?.Invoke();
        }
    }
}
