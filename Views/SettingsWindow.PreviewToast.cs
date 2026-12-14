using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SCtoolGui
{
    /// <summary>
    /// 詳細設定の「撮影後のプレビュー通知」。並びと配置モードは、オーバーレイの設定と同じ様式にしている。
    /// カスタム位置は配置モードで決め、決定したらその場で保存する（オーバーレイの配置モードと同じ）。
    /// 配置モードの中で変えた大きさ・透明度・重なり方・詳細・縁・出し方も、この画面の値に戻して一緒に保存する。
    /// </summary>
    public partial class SettingsWindow
    {
        /// <summary>撮影対象のウィンドウ（「撮影したウィンドウのモニター」の配置で使う）。本体が渡す。</summary>
        public Func<IntPtr>? ToastTargetWindow;

        /// <summary>配置モードの見本に使う画像（いまプレビューに出ている画像）。本体が渡す。</summary>
        public string? ToastSamplePath;

        /// <summary>見本の画像が一時プレビューか（ファイル名に意味が無いので、見本のファイル名は出さない）。</summary>
        public bool ToastSampleIsTemp;

        /// <summary>そのモニターに出ているオーバーレイの丸ボタンの場所。本体が渡す。</summary>
        public Func<MonitorEntry, ScreenArea?>? OverlayRectOn;

        private string _toastCustomEdge = "Right";
        private double? _toastCustomAlong;
        private int _prevToastPositionIndex;
        private bool _suppressToastEvents;

        private static readonly int ToastCustomIndex = Array.IndexOf(PreviewToastPosition.Order, PreviewToastPosition.Custom);

        private void LoadPreviewToast(AppSettings s)
        {
            _suppressToastEvents = true;
            try
            {
                CmbToastMode.SelectedIndex = s.PreviewToastMode switch
                {
                    PreviewToastMode.Off => 0,
                    PreviewToastMode.Always => 2,
                    _ => 1,
                };
                ChkToastPopout.IsChecked = s.PreviewToastShowWhenPoppedOut;

                // 先頭は「撮影したウィンドウのモニター」、あとはつながっているモニター
                CmbToastMonitor.Items.Clear();
                CmbToastMonitor.Items.Add(new ComboBoxItem { Content = "撮影したウィンドウのモニター", Tag = PreviewToastMonitor.Target });
                foreach (var m in MonitorService.GetAll(this))
                    CmbToastMonitor.Items.Add(new ComboBoxItem { Content = m.DisplayName, Tag = m.DeviceName });
                var match = CmbToastMonitor.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == s.PreviewToastMonitor);
                CmbToastMonitor.SelectedItem = match ?? CmbToastMonitor.Items[0];

                _toastCustomEdge = s.PreviewToastCustomEdge;
                _toastCustomAlong = s.PreviewToastCustomAlong;
                string pos = PreviewToastLogic.EffectivePosition(s.PreviewToastPosition, _toastCustomAlong.HasValue);
                CmbToastPosition.SelectedIndex = Array.IndexOf(PreviewToastPosition.Order, pos);
                _prevToastPositionIndex = CmbToastPosition.SelectedIndex;

                SldToastSize.Minimum = PreviewToastLogic.MinSizePercent;
                SldToastSize.Maximum = PreviewToastLogic.MaxSizePercent;
                SldToastSize.Value = PreviewToastLogic.ClampSize(s.PreviewToastSize);
                SldToastTransparency.Maximum = OverlayAppearanceLogic.MaxTransparency;
                SldToastTransparency.Value = OverlayAppearanceLogic.ClampTransparency(s.PreviewToastTransparency);
                ChkToastDetails.IsChecked = s.PreviewToastShowDetails;
                ChkToastBorder.IsChecked = s.PreviewToastShowBorder;
                SldToastBorderWidth.Minimum = PreviewToastLogic.MinBorderWidth;
                SldToastBorderWidth.Maximum = PreviewToastLogic.MaxBorderWidth;
                SldToastBorderWidth.Value = PreviewToastLogic.ClampBorderWidth(s.PreviewToastBorderWidth);
                CmbToastOverlap.SelectedIndex = s.PreviewToastAvoidOverlay ? 0 : 1;
                CmbToastAnimation.SelectedIndex = s.PreviewToastAnimation switch
                {
                    PreviewToastAnimation.Fade => 1,
                    PreviewToastAnimation.None => 2,
                    _ => 0,
                };
                SldToastDuration.Minimum = PreviewToastLogic.MinDurationSeconds;
                SldToastDuration.Maximum = PreviewToastLogic.MaxDurationSeconds;
                SldToastDuration.Value = PreviewToastLogic.ClampDuration(s.PreviewToastDuration);
                CmbToastBurst.SelectedIndex = s.PreviewToastBurst == PreviewToastBurst.Stack ? 1 : 0;
                CmbToastClick.SelectedIndex = s.PreviewToastClick switch
                {
                    PreviewToastClick.OpenFolder => 1,
                    PreviewToastClick.None => 2,
                    _ => 0,
                };
            }
            finally { _suppressToastEvents = false; }
            // 撮影対象のウィンドウは表示前に本体から渡されるので、表示してから確かめる
            Loaded += (_, _) => UpdateToastDetailsNote();
        }

        private string SelectedToastAnimation => CmbToastAnimation.SelectedIndex switch
        {
            1 => PreviewToastAnimation.Fade,
            2 => PreviewToastAnimation.None,
            _ => PreviewToastAnimation.Slide,
        };

        private string SelectedToastPosition
        {
            get
            {
                int i = CmbToastPosition.SelectedIndex;
                string p = i >= 0 && i < PreviewToastPosition.Order.Length ? PreviewToastPosition.Order[i] : PreviewToastPosition.Default;
                return PreviewToastLogic.EffectivePosition(p, _toastCustomAlong.HasValue);
            }
        }

        private void SavePreviewToast()
        {
            _settings.PreviewToastMode = CmbToastMode.SelectedIndex switch
            {
                0 => PreviewToastMode.Off,
                2 => PreviewToastMode.Always,
                _ => PreviewToastMode.MinimizedOnly,
            };
            _settings.PreviewToastShowWhenPoppedOut = ChkToastPopout.IsChecked == true;
            _settings.PreviewToastMonitor = (CmbToastMonitor.SelectedItem as ComboBoxItem)?.Tag as string ?? PreviewToastMonitor.Target;
            _settings.PreviewToastPosition = SelectedToastPosition;
            _settings.PreviewToastCustomEdge = _toastCustomEdge;
            _settings.PreviewToastCustomAlong = _toastCustomAlong;
            _settings.PreviewToastSize = (int)Math.Round(SldToastSize.Value);
            _settings.PreviewToastTransparency = (int)Math.Round(SldToastTransparency.Value);
            _settings.PreviewToastShowDetails = ChkToastDetails.IsChecked == true;
            _settings.PreviewToastShowBorder = ChkToastBorder.IsChecked == true;
            _settings.PreviewToastBorderWidth = (int)Math.Round(SldToastBorderWidth.Value);
            _settings.PreviewToastAvoidOverlay = CmbToastOverlap.SelectedIndex != 1;
            _settings.PreviewToastAnimation = SelectedToastAnimation;
            _settings.PreviewToastDuration = (int)Math.Round(SldToastDuration.Value);
            _settings.PreviewToastBurst = CmbToastBurst.SelectedIndex == 1 ? PreviewToastBurst.Stack : PreviewToastBurst.Replace;
            _settings.PreviewToastClick = CmbToastClick.SelectedIndex switch
            {
                1 => PreviewToastClick.OpenFolder,
                2 => PreviewToastClick.None,
                _ => PreviewToastClick.OpenImage,
            };
        }

        /// <summary>「カスタム」を選んだのに置いた位置がまだ無ければ、その場で配置モードにする。取り消したら元に戻す。</summary>
        private void CmbToastPosition_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressToastEvents) return;
            if (CmbToastPosition.SelectedIndex == ToastCustomIndex && !_toastCustomAlong.HasValue)
            {
                int prev = _prevToastPositionIndex;
                if (!StartToastPlacement())
                {
                    _suppressToastEvents = true;
                    try { CmbToastPosition.SelectedIndex = prev; }
                    finally { _suppressToastEvents = false; }
                }
                return;
            }
            _prevToastPositionIndex = CmbToastPosition.SelectedIndex;
        }

        private void BtnPlaceToast_Click(object sender, RoutedEventArgs e) => StartToastPlacement();

        /// <summary>選んでいるモニター（「撮影したウィンドウのモニター」なら撮影対象のあるモニター）。</summary>
        private (string Name, MonitorEntry? Monitor) SelectedToastMonitor()
        {
            string name = (CmbToastMonitor.SelectedItem as ComboBoxItem)?.Tag as string ?? PreviewToastMonitor.Target;
            var monitor = name == PreviewToastMonitor.Target
                ? MonitorService.FromWindow(ToastTargetWindow?.Invoke() ?? IntPtr.Zero, this)
                : MonitorService.Find(name, this);
            return (name, monitor);
        }

        private void ToastDetailsNote_Changed(object sender, RoutedEventArgs e) => UpdateToastDetailsNote();

        /// <summary>
        /// 詳細がオンでも、選んだモニターでは小さくて出さないときに、そう知らせる。
        /// （オンにしても何も出ず、壊れているように見えるため）
        /// </summary>
        private void UpdateToastDetailsNote()
        {
            if (!IsLoaded) return;
            string? note = null;
            if (SelectedToastMonitor().Monitor is MonitorEntry m)
                note = PreviewToastLogic.DetailsHiddenNote(ChkToastDetails.IsChecked == true, (int)Math.Round(SldToastSize.Value), m.Bounds);
            TxtToastDetailsNote.Text = note ?? "";
            TxtToastDetailsNote.Visibility = note == null ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>
        /// 配置モード：選んだモニター（「撮影したウィンドウのモニター」なら撮影対象のあるモニター）を暗くし、
        /// 通知の見本をドラッグで置く。決定したら位置を「カスタム」にして、その場で保存する。
        /// </summary>
        private bool StartToastPlacement()
        {
            var (monitorName, monitor) = SelectedToastMonitor();
            if (monitor == null) return false;

            var draft = new PreviewToastSettingsDraft(
                CmbToastPosition.SelectedIndex >= 0 ? PreviewToastPosition.Order[CmbToastPosition.SelectedIndex] : PreviewToastPosition.Default,
                _toastCustomEdge, _toastCustomAlong,
                (int)Math.Round(SldToastSize.Value), (int)Math.Round(SldToastTransparency.Value),
                ChkToastDetails.IsChecked == true,
                ChkToastBorder.IsChecked == true, (int)Math.Round(SldToastBorderWidth.Value),
                CmbToastOverlap.SelectedIndex != 1, SelectedToastAnimation);

            double w = PreviewToastLogic.Width(PreviewToastLogic.MaxSizePercent, monitor.Bounds);
            var sample = PreviewToastLayout.LoadImage(ToastSamplePath, w, VisualTreeHelper.GetDpi(this).DpiScaleX);
            string sampleName = string.IsNullOrEmpty(ToastSamplePath) || ToastSampleIsTemp
                ? "（撮影した画像のファイル名）"
                : System.IO.Path.GetFileName(ToastSamplePath);

            var placement = new PreviewToastPlacementWindow(monitor, draft, sample, sampleName, OverlayRectOn?.Invoke(monitor)) { Owner = this };
            if (placement.ShowDialog() != true) return false;

            _toastCustomEdge = placement.Edge.ToString();
            _toastCustomAlong = placement.Along;
            _suppressToastEvents = true;
            try
            {
                CmbToastPosition.SelectedIndex = ToastCustomIndex;
                SldToastSize.Value = placement.SizePercent;
                SldToastTransparency.Value = placement.Transparency;
                ChkToastDetails.IsChecked = placement.ShowDetails;
                ChkToastBorder.IsChecked = placement.ShowBorder;
                SldToastBorderWidth.Value = placement.BorderWidth;
                CmbToastOverlap.SelectedIndex = placement.AvoidOverlay ? 0 : 1;
                CmbToastAnimation.SelectedIndex = placement.Animation switch
                {
                    PreviewToastAnimation.Fade => 1,
                    PreviewToastAnimation.None => 2,
                    _ => 0,
                };
            }
            finally { _suppressToastEvents = false; }
            _prevToastPositionIndex = ToastCustomIndex;

            // 配置モードはそれ自体に決定／取り消しがあるので、決めた内容はその場で保存する
            _settings.PreviewToastPosition = PreviewToastPosition.Custom;
            _settings.PreviewToastCustomEdge = _toastCustomEdge;
            _settings.PreviewToastCustomAlong = _toastCustomAlong;
            _settings.PreviewToastSize = placement.SizePercent;
            _settings.PreviewToastTransparency = placement.Transparency;
            _settings.PreviewToastShowDetails = placement.ShowDetails;
            _settings.PreviewToastShowBorder = placement.ShowBorder;
            _settings.PreviewToastBorderWidth = placement.BorderWidth;
            _settings.PreviewToastAvoidOverlay = placement.AvoidOverlay;
            _settings.PreviewToastAnimation = placement.Animation;
            if (monitorName != PreviewToastMonitor.Target) _settings.PreviewToastMonitor = monitor.DeviceName;
            OverlayPlacementCommitted?.Invoke();
            return true;
        }
    }
}
