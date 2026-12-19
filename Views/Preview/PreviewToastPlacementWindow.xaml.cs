using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace SCtoolGui
{
    /// <summary>
    /// プレビュー通知の配置モード。オーバーレイの配置モードと同じく、選んだモニターだけを暗くして見本をドラッグで置く。
    /// 見本は一番近い画面の端にくっつき、端に沿ってだけ動く（オーバーレイを避ける向きが端で決まるため）。
    /// 中央のパネルで大きさ・透明度・重なり方・詳細・縁・出し方を変えられ、見本にすぐ反映する。
    /// 今あるオーバーレイも表示し、重なるとオレンジの輪で、ずらすときは実際に出る場所を点線で示す。
    /// </summary>
    public partial class PreviewToastPlacementWindow : Window
    {
        private readonly MonitorEntry _monitor;
        private readonly ScreenArea? _overlay;
        private readonly double _aspect = PreviewToastLogic.ThumbnailAspect;
        private bool _dragging;
        private Point _grabOffset;
        private bool _ready;

        /// <summary>決定した端と、端に沿った中心の割合。</summary>
        public ScreenEdge Edge { get; private set; }
        public double Along { get; private set; }

        public int SizePercent => (int)Math.Round(SldSize.Value);
        public int Transparency => (int)Math.Round(SldTransparency.Value);
        public bool AvoidOverlay => CmbOverlap.SelectedIndex != 1;
        public bool ShowDetails => ChkDetails.IsChecked == true;
        public bool ShowBorder => ChkBorder.IsChecked == true;
        public int BorderWidth => (int)Math.Round(SldBorder.Value);
        public string Animation => CmbAnimation.SelectedIndex switch
        {
            1 => PreviewToastAnimation.Fade,
            2 => PreviewToastAnimation.None,
            _ => PreviewToastAnimation.Slide,
        };

        /// <summary>
        /// 見本の画像を読み込んで配置モードを作る。詳細設定と、オーバーレイの右クリックメニューの両方から使う。
        /// </summary>
        /// <param name="samplePath">見本の画像（いまプレビューに出ている画像。無ければ null）。</param>
        /// <param name="sampleIsTemp">見本が一時プレビューか（ファイル名に意味が無いので出さない）。</param>
        public static PreviewToastPlacementWindow Create(MonitorEntry monitor, PreviewToastSettingsDraft initial,
            string? samplePath, bool sampleIsTemp, ScreenArea? overlay, double dpiScale)
        {
            double w = PreviewToastLogic.Width(PreviewToastLogic.MaxSizePercent, monitor.Bounds);
            var sample = PreviewToastLayout.LoadImage(samplePath, w, dpiScale);
            string sampleName = string.IsNullOrEmpty(samplePath) || sampleIsTemp
                ? UiText.ToastPlacement_SampleFileName
                : System.IO.Path.GetFileName(samplePath);
            return new PreviewToastPlacementWindow(monitor, initial, sample, sampleName, overlay);
        }

        /// <summary>
        /// 決定した位置と見た目を設定に書き込む（位置はカスタムにする）。
        /// 選んだモニターが「撮影したウィンドウのモニター」でなければ、置いたモニターも書き込む。
        /// </summary>
        public void ApplyTo(AppSettings s, bool fixedMonitor)
        {
            s.PreviewToastPosition = PreviewToastPosition.Custom;
            s.PreviewToastCustomEdge = Edge.ToString();
            s.PreviewToastCustomAlong = Along;
            s.PreviewToastSize = SizePercent;
            s.PreviewToastTransparency = Transparency;
            s.PreviewToastShowDetails = ShowDetails;
            s.PreviewToastShowBorder = ShowBorder;
            s.PreviewToastBorderWidth = BorderWidth;
            s.PreviewToastAvoidOverlay = AvoidOverlay;
            s.PreviewToastAnimation = Animation;
            if (fixedMonitor) s.PreviewToastMonitor = _monitor.DeviceName;
        }

        /// <param name="monitor">置くモニター。</param>
        /// <param name="initial">はじめの設定（位置・見た目）。ここでは書き換えない。</param>
        /// <param name="sample">見本に出す画像（最後に撮った画像。無ければ null）。</param>
        /// <param name="overlay">そのモニターに出ているオーバーレイの丸ボタンの場所（画面座標）。出ていなければ null。</param>
        public PreviewToastPlacementWindow(MonitorEntry monitor, PreviewToastSettingsDraft initial, ImageSource? sample, string sampleName, ScreenArea? overlay)
        {
            _monitor = monitor;
            _overlay = overlay;
            InitializeComponent();

            var b = monitor.Bounds;
            Left = b.Left; Top = b.Top; Width = b.Width; Height = b.Height;
            TxtMonitor.Text = string.Format(UiText.Common_Placement_Monitor, monitor.DisplayName);
            Thumb.Source = sample;
            // 見本の枠も、実際の通知と同じく画像の縦横比に合わせる（画像が無ければ 16:9）
            if (sample is BitmapSource bmp && bmp.PixelHeight > 0) _aspect = (double)bmp.PixelWidth / bmp.PixelHeight;
            // 大きさを変えて枠の大きさが変わったら、切り抜きも合わせ直す
            ThumbClip.SizeChanged += (_, _) => RoundedClip.Apply(ThumbClip, ThumbBox.CornerRadius);
            if (sample == null)
            {
                // 画像が無いときは枠を明るめにして、暗くした画面の上でも見本の場所が分かるようにする
                ThumbPlaceholder.Visibility = Visibility.Visible;
                ThumbBox.Background = new SolidColorBrush(Color.FromRgb(0x3A, 0x41, 0x50));
            }
            TxtName.Text = sampleName;

            SldSize.Minimum = PreviewToastLogic.MinSizePercent;
            SldSize.Maximum = PreviewToastLogic.MaxSizePercent;
            SldSize.Value = PreviewToastLogic.ClampSize(initial.SizePercent);
            SldTransparency.Maximum = OverlayAppearanceLogic.MaxTransparency;
            SldTransparency.Value = OverlayAppearanceLogic.ClampTransparency(initial.Transparency);
            CmbOverlap.SelectedIndex = initial.AvoidOverlay ? 0 : 1;
            ChkDetails.IsChecked = initial.ShowDetails;
            SldBorder.Minimum = PreviewToastLogic.MinBorderWidth;
            SldBorder.Maximum = PreviewToastLogic.MaxBorderWidth;
            SldBorder.Value = PreviewToastLogic.ClampBorderWidth(initial.BorderWidth);
            ChkBorder.IsChecked = initial.ShowBorder;
            CmbAnimation.SelectedIndex = initial.Animation switch
            {
                PreviewToastAnimation.Fade => 1,
                PreviewToastAnimation.None => 2,
                _ => 0,
            };

            // はじめの位置は、いまの設定で出る場所（プリセットなら、その場所がくっつく端）
            var start = initial.Layout(monitor, _aspect);
            Edge = start.Edge;
            Along = Edge is ScreenEdge.Left or ScreenEdge.Right
                ? (start.First.Top + start.Height / 2 - monitor.WorkArea.Top) / Math.Max(1, monitor.WorkArea.Height)
                : (start.First.Left + start.Width / 2 - monitor.WorkArea.Left) / Math.Max(1, monitor.WorkArea.Width);

            Loaded += (_, _) =>
            {
                _ready = true;
                Refresh();
                // 説明は上部中央、パネルはその下の中央
                Banner.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(Banner, (Width - Banner.DesiredSize.Width) / 2);
                Canvas.SetTop(Banner, 40);
                Panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(Panel, (Width - Panel.Width) / 2);
                Canvas.SetTop(Panel, 40 + Banner.DesiredSize.Height + 16);
                Activate();
                Focus();
            };
        }

        /// <summary>今の値で見本・端の線・オーバーレイの輪・実際に出る場所を描き直す。</summary>
        private void Refresh()
        {
            if (!_ready) return;
            var area = _monitor.WorkArea;
            double w = PreviewToastLogic.Width(SizePercent, _monitor.Bounds);
            bool details = PreviewToastLogic.ShowsDetails(ShowDetails, w);
            double border = PreviewToastLogic.BorderThickness(ShowBorder, BorderWidth);
            double h = PreviewToastLogic.Height(w, details, _aspect, border);
            var rect = PreviewToastLogic.PlaceOnEdge(Edge, Along, area, w, h);

            TxtSize.Text = $"{SizePercent}%";
            TxtTransparency.Text = $"{Transparency}%";

            PlaceElement(Handle, rect);
            Card.Opacity = 1 - Transparency / 100.0;
            Details.Visibility = details ? Visibility.Visible : Visibility.Collapsed;
            double inner = PreviewToastLogic.InnerCornerRadius(border);
            Card.BorderThickness = new Thickness(border);
            ThumbBox.CornerRadius = details ? new CornerRadius(inner, inner, 0, 0) : new CornerRadius(inner);
            RoundedClip.Apply(ThumbClip, ThumbBox.CornerRadius);
            TxtBorder.Text = $"{BorderWidth}px";
            string? note = PreviewToastLogic.DetailsHiddenNote(ShowDetails, SizePercent, _monitor.Bounds);
            TxtDetailsNote.Text = note ?? "";
            TxtDetailsNote.Visibility = note == null ? Visibility.Collapsed : Visibility.Visible;

            var bnd = _monitor.Bounds;
            double thick = 4;
            switch (Edge)
            {
                case ScreenEdge.Left: PlaceElement(EdgeLine, new ScreenArea(area.Left, area.Top, thick, area.Height)); break;
                case ScreenEdge.Right: PlaceElement(EdgeLine, new ScreenArea(area.Right - thick, area.Top, thick, area.Height)); break;
                case ScreenEdge.Top: PlaceElement(EdgeLine, new ScreenArea(area.Left, area.Top, area.Width, thick)); break;
                default: PlaceElement(EdgeLine, new ScreenArea(area.Left, area.Bottom - thick, area.Width, thick)); break;
            }

            bool hit = false;
            if (_overlay is ScreenArea o)
            {
                OverlayMarker.Visibility = Visibility.Visible;
                Canvas.SetLeft(OverlayMarker, o.Left - bnd.Left);
                Canvas.SetTop(OverlayMarker, o.Top - bnd.Top);
                hit = PreviewToastLogic.Intersects(rect, o);
                OverlayRing.Visibility = hit ? Visibility.Visible : Visibility.Collapsed;

                var moved = PreviewToastLogic.AvoidOverlay(rect, Edge, o, area);
                bool showGhost = hit && AvoidOverlay && (moved.Left != rect.Left || moved.Top != rect.Top);
                Ghost.Visibility = showGhost ? Visibility.Visible : Visibility.Collapsed;
                if (showGhost) PlaceElement(Ghost, moved);
            }
            else
            {
                OverlayMarker.Visibility = Visibility.Collapsed;
                Ghost.Visibility = Visibility.Collapsed;
            }

            TxtOverlap.Text = _overlay == null
                ? UiText.ToastPlacement_NoOverlay
                : hit
                    ? (AvoidOverlay ? UiText.ToastPlacement_OverlapAvoid : UiText.ToastPlacement_OverlapStack)
                    : UiText.ToastPlacement_NoOverlap;
            TxtOverlap.Foreground = hit ? new SolidColorBrush(Color.FromRgb(0xFD, 0xE6, 0x8A)) : new SolidColorBrush(Color.FromArgb(0xC8, 0xFF, 0xFF, 0xFF));
        }

        /// <summary>画面座標の矩形の場所へ、このウィンドウの中の要素を置く。</summary>
        private void PlaceElement(FrameworkElement el, ScreenArea r)
        {
            el.Width = r.Width;
            el.Height = r.Height;
            Canvas.SetLeft(el, r.Left - _monitor.Bounds.Left);
            Canvas.SetTop(el, r.Top - _monitor.Bounds.Top);
        }

        private void Panel_Changed(object sender, RoutedEventArgs e) => Refresh();

        private void BtnTry_Click(object sender, RoutedEventArgs e)
        {
            // 見本を、くっついている端から選んだ出し方で出し直す
            HandleShift.BeginAnimation(TranslateTransform.XProperty, null);
            HandleShift.BeginAnimation(TranslateTransform.YProperty, null);
            Handle.BeginAnimation(OpacityProperty, null);
            var dur = new Duration(TimeSpan.FromMilliseconds(260));
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            if (Animation == PreviewToastAnimation.Slide)
            {
                var (dx, dy) = PreviewToastLogic.SlideOffset(Edge, Handle.Width, Handle.Height);
                HandleShift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(dx, 0, dur) { EasingFunction = ease });
                HandleShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(dy, 0, dur) { EasingFunction = ease });
            }
            else if (Animation == PreviewToastAnimation.Fade)
            {
                Handle.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
            }
        }

        private void Handle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount >= 2) { DialogResult = true; return; }
            _dragging = true;
            _grabOffset = e.GetPosition(Handle);
            Handle.CaptureMouse();
            e.Handled = true;
        }

        private void Handle_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            var p = e.GetPosition(Surface);
            double cx = _monitor.Bounds.Left + p.X - _grabOffset.X + Handle.Width / 2;
            double cy = _monitor.Bounds.Top + p.Y - _grabOffset.Y + Handle.Height / 2;
            (Edge, Along) = PreviewToastLogic.SnapToEdge(cx, cy, _monitor.WorkArea);
            Refresh();
        }

        private void Handle_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _dragging = false;
            Handle.ReleaseMouseCapture();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // コンボボックスを開いている間の Enter/Esc はその中で使う
            if (e.OriginalSource is ComboBoxItem) return;
            if (e.Key == Key.Enter) { DialogResult = true; e.Handled = true; }
            else if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e) => DialogResult = true;

        private void BtnCancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}
