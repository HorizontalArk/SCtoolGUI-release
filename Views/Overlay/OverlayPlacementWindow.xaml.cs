using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SCtoolGui
{
    /// <summary>
    /// オーバーレイの配置モード。選んだモニターだけを暗くし、その中でオーバーレイをドラッグして置き場所を決める。
    /// 決定するとモニター全体に対する割合（中心点）と、そのときのモニターの縦横比を返す。
    /// </summary>
    public partial class OverlayPlacementWindow : Window
    {
        private readonly MonitorEntry _monitor;
        private bool _dragging;
        private Point _grabOffset;

        /// <summary>決定した位置（モニター全体に対する中心点の割合）。</summary>
        public double RatioX { get; private set; }
        public double RatioY { get; private set; }

        /// <summary>置いたモニターの縦横比。</summary>
        public double Aspect => _monitor.Bounds.AspectRatio;

        /// <param name="monitor">置くモニター。</param>
        /// <param name="collapsedLeft">はじめの位置（折りたたみ時のウィンドウの左上、画面座標の論理ピクセル）。</param>
        /// <param name="collapsedTop">同上。</param>
        /// <param name="appearance">つまみに使うオーバーレイの色。</param>
        public OverlayPlacementWindow(MonitorEntry monitor, double collapsedLeft, double collapsedTop, OverlayAppearance appearance)
        {
            _monitor = monitor;
            InitializeComponent();

            Pill.Background = OverlayBrushes.Back(appearance.BackColor);
            Pill.BorderBrush = OverlayBrushes.Edge(appearance.BackColor, hover: false);
            IconBadge.Background = OverlayBrushes.Icon(appearance.IconColor);
            IconCamera.Foreground = OverlayBrushes.Glyph(appearance.IconColor);

            var b = monitor.Bounds;
            Left = b.Left; Top = b.Top; Width = b.Width; Height = b.Height;
            TxtMonitor.Text = string.Format(UiText.Common_Placement_Monitor, monitor.DisplayName);

            SetHandle(collapsedLeft - b.Left, collapsedTop - b.Top);
            Loaded += (_, _) =>
            {
                // 説明はモニターの上部中央。オーバーレイと重なる場合は下部中央へ逃がす
                Banner.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double bw = Banner.DesiredSize.Width, bh = Banner.DesiredSize.Height;
                Canvas.SetLeft(Banner, (Width - bw) / 2);
                double handleTop = Canvas.GetTop(Handle);
                bool overlapsTop = handleTop < 40 + bh;
                Canvas.SetTop(Banner, overlapsTop ? Height - bh - 60 : 40);
                Activate();
                Focus();
            };
        }

        /// <summary>つまみ（オーバーレイ）を、モニターからはみ出さない範囲で置く。</summary>
        private void SetHandle(double x, double y)
        {
            double size = OverlayLogic.CollapsedWindowSize;
            Canvas.SetLeft(Handle, Math.Clamp(x, 0, Math.Max(0, Width - size)));
            Canvas.SetTop(Handle, Math.Clamp(y, 0, Math.Max(0, Height - size)));
        }

        private void Handle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount >= 2) { Confirm(); return; }
            _dragging = true;
            _grabOffset = e.GetPosition(Handle);
            Handle.CaptureMouse();
            e.Handled = true;
        }

        private void Handle_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            var p = e.GetPosition(Surface);
            SetHandle(p.X - _grabOffset.X, p.Y - _grabOffset.Y);
        }

        private void Handle_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _dragging = false;
            Handle.ReleaseMouseCapture();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) { Confirm(); e.Handled = true; }
            else if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e) => Confirm();

        private void BtnCancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

        /// <summary>今の位置を、モニター全体に対する中心点の割合にして閉じる。</summary>
        private void Confirm()
        {
            double half = OverlayLogic.CollapsedWindowSize / 2;
            double cx = _monitor.Bounds.Left + Canvas.GetLeft(Handle) + half;
            double cy = _monitor.Bounds.Top + Canvas.GetTop(Handle) + half;
            (RatioX, RatioY) = OverlayLogic.ToRatio(cx, cy, _monitor.Bounds);
            DialogResult = true;
        }
    }
}
