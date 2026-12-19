using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace SCtoolGui
{
    /// <summary>
    /// 撮影後に画面の端へ一時的に出すプレビュー通知（Windows の通知のような小さなカード）。
    /// アクティブにならず（ゲームからフォーカスを奪わない）、画面キャプチャからも除外する。
    /// 決めた時間がたつか、クリックすると消える。ポインタを乗せている間は消えず、透けさせない。
    /// </summary>
    public partial class PreviewToastWindow : Window
    {
        private static readonly Duration InDuration = TimeSpan.FromMilliseconds(260);
        private static readonly Duration OutDuration = TimeSpan.FromMilliseconds(220);

        private readonly DispatcherTimer _timer = new();
        private ScreenArea _rect;
        private ScreenEdge _edge;
        private string _animation = PreviewToastAnimation.Slide;
        private double _normalOpacity = 1;
        private double _border;
        private bool _closing;

        /// <summary>カードをクリックした。</summary>
        public event Action? Clicked;

        /// <summary>消え終わった（ウィンドウを閉じた）。</summary>
        public event Action<PreviewToastWindow>? Dismissed;

        /// <summary>この通知の大きさと置き場所（積み重ねで並べ直すときに使う）。</summary>
        public PreviewToastLayout? Layout { get; init; }

        /// <summary>通知に出している画像のパス。</summary>
        public string ImagePath { get; }

        public PreviewToastWindow(string imagePath, ImageSource? image, bool showDetails, double borderThickness, int transparency, TimeSpan duration, bool isSample = false)
        {
            ImagePath = imagePath;
            InitializeComponent();

            Thumb.Source = image;
            TxtName.Text = System.IO.Path.GetFileName(imagePath);
            if (isSample)
            {
                // 本当に撮影・保存されたと思わせないよう、詳細を出さない大きさでも見える目印を画像の上に付ける
                SampleBadge.Visibility = Visibility.Visible;
                TxtTitle.Text = UiText.Toast_Sample_Title;
                TxtName.Text = UiText.Toast_Sample_Detail;
            }
            Details.Visibility = showDetails ? Visibility.Visible : Visibility.Collapsed;
            _border = borderThickness;
            Card.BorderThickness = new Thickness(borderThickness);
            double inner = PreviewToastLogic.InnerCornerRadius(borderThickness);
            ThumbBox.CornerRadius = showDetails ? new CornerRadius(inner, inner, 0, 0) : new CornerRadius(inner);
            // 画像の角が枠の角丸からはみ出さないよう切り抜く
            ThumbClip.SizeChanged += (_, _) => RoundedClip.Apply(ThumbClip, ThumbBox.CornerRadius);

            _normalOpacity = 1 - Math.Clamp(transparency, 0, OverlayAppearanceLogic.MaxTransparency) / 100.0;
            Card.Opacity = _normalOpacity;
            Card.MouseEnter += (_, _) => { _timer.Stop(); Card.Opacity = 1; };
            Card.MouseLeave += (_, _) => { Card.Opacity = _normalOpacity; if (!_closing) _timer.Start(); };
            // 角丸の外へ画像がはみ出さないよう、カードの形で切り抜く
            Card.SizeChanged += (_, e) => Card.Clip = new RectangleGeometry(new Rect(e.NewSize), 10, 10);

            _timer.Interval = duration;
            _timer.Tick += (_, _) => Dismiss();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            OwnWindowHelper.MakeNoActivateToolWindow(this);
            OwnWindowHelper.ExcludeFromCapture(this);
            OwnWindowHelper.KeepUsableDuringDialogs(this);
        }

        /// <summary>
        /// 指定の場所に出す。rect は通知（カード）の場所、edge はくっついている端。
        /// ウィンドウはスライドインで入ってくる分だけ端の外側へ広げておく。
        /// </summary>
        public void ShowAt(ScreenArea rect, ScreenEdge edge, string? animation)
        {
            _edge = edge;
            _animation = animation ?? PreviewToastAnimation.Slide;
            Place(rect);

            // 表示より先に動きの始まりの状態（端の外／透明）にしておく。
            // 表示してから動かし始めると、最初の1コマだけ最終位置に描かれてちらつくため。
            var (dx, dy) = PreviewToastLogic.SlideOffset(_edge, rect.Width, rect.Height);
            if (_animation == PreviewToastAnimation.Slide) { Shift.X = dx; Shift.Y = dy; }
            else if (_animation == PreviewToastAnimation.Fade) Surface.Opacity = 0;

            Show();
            OwnWindowHelper.ReassertTopmost(this);

            if (_animation == PreviewToastAnimation.Slide)
            {
                Shift.BeginAnimation(TranslateTransform.XProperty, Ease(dx, 0, InDuration, EasingMode.EaseOut));
                Shift.BeginAnimation(TranslateTransform.YProperty, Ease(dy, 0, InDuration, EasingMode.EaseOut));
            }
            else if (_animation == PreviewToastAnimation.Fade)
            {
                Surface.BeginAnimation(OpacityProperty, Ease(0, 1, InDuration, EasingMode.EaseOut));
            }
            _timer.Start();
        }

        /// <summary>積み重ねで場所が変わったときに置き直す（アニメーションはしない）。</summary>
        public void MoveTo(ScreenArea rect)
        {
            if (_closing) return;
            Place(rect);
        }

        private void Place(ScreenArea rect)
        {
            _rect = rect;
            var (dx, dy) = PreviewToastLogic.SlideOffset(_edge, rect.Width, rect.Height);
            Left = Math.Min(rect.Left, rect.Left + dx);
            Top = Math.Min(rect.Top, rect.Top + dy);
            Width = rect.Width + Math.Abs(dx);
            Height = rect.Height + Math.Abs(dy);
            Card.Width = rect.Width;
            Card.Height = rect.Height;
            Thumb.Height = Math.Max(0, rect.Height - (Details.Visibility == Visibility.Visible ? PreviewToastLogic.DetailsHeight : 0) - _border * 2);
            System.Windows.Controls.Canvas.SetLeft(Card, rect.Left - Left);
            System.Windows.Controls.Canvas.SetTop(Card, rect.Top - Top);
        }

        /// <summary>消す。出し方に合わせて引っ込めてから閉じる。</summary>
        public void Dismiss()
        {
            if (_closing) return;
            _closing = true;
            _timer.Stop();

            if (_animation == PreviewToastAnimation.Slide)
            {
                var (dx, dy) = PreviewToastLogic.SlideOffset(_edge, _rect.Width, _rect.Height);
                // 入ってくる途中で消すこともある（続けて撮って差し替えるとき）ので、今の場所から引っ込める
                var a = Ease(Shift.X, dx, OutDuration, EasingMode.EaseIn);
                a.Completed += (_, _) => CloseNow();
                Shift.BeginAnimation(TranslateTransform.XProperty, a);
                Shift.BeginAnimation(TranslateTransform.YProperty, Ease(Shift.Y, dy, OutDuration, EasingMode.EaseIn));
            }
            else if (_animation == PreviewToastAnimation.Fade)
            {
                var a = Ease(Surface.Opacity, 0, OutDuration, EasingMode.EaseIn);
                a.Completed += (_, _) => CloseNow();
                Surface.BeginAnimation(OpacityProperty, a);
            }
            else CloseNow();
        }

        /// <summary>引っ込めずにすぐ閉じる（差し替えや終了時）。</summary>
        public void CloseNow()
        {
            _closing = true;
            _timer.Stop();
            if (_closed) return;
            _closed = true;
            Close();
        }

        private bool _closed;

        protected override void OnClosed(EventArgs e)
        {
            _closed = true;
            base.OnClosed(e);
            _timer.Stop();
            Dismissed?.Invoke(this);
        }

        private static DoubleAnimation Ease(double from, double to, Duration d, EasingMode mode)
            => new(from, to, d) { EasingFunction = new CubicEase { EasingMode = mode } };

        private void Card_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_closing) return;
            Clicked?.Invoke();
        }
    }
}
