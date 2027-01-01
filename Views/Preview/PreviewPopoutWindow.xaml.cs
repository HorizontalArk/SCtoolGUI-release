using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace SCtoolGui
{
    /// <summary>
    /// 本体のプレビュー欄を切り離して表示する、常に最前面の小さなウィンドウ。
    /// プレビュー画像の部分は本体の要素をそのまま付け替えて使う（カット線の操作なども本体と同じ）。
    /// ボタンは押されたことを通知するだけで、処理は本体（MainWindow.Popout.cs）が行う。
    /// </summary>
    public partial class PreviewPopoutWindow : Window
    {
        public event Action? RefreshRequested;
        public event Action? OpenRequested;
        public event Action? CopyRequested;
        public event Action<CopyTarget>? CopyTargetRequested;
        public event Action? SpoilerCopyRequested;
        public event Action? DeleteRequested;
        public event Action? CaptureRequested;

        /// <summary>ボタン行を折りたたんでいるか。</summary>
        public bool ToolbarCollapsed { get; private set; }

        /// <summary>折りたたみで縮めた高さ。戻すときに同じだけ伸ばす。</summary>
        private double _collapsedHeightDelta;

        /// <summary>タスクバーから閉じられて、実際に閉じるのを待っている間だけ動く。</summary>
        private DispatcherTimer? _taskbarCloseTimer;

        public PreviewPopoutWindow()
        {
            InitializeComponent();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            // 対象ウィンドウに重なっても撮影画像に写り込まないようにする
            OwnWindowHelper.ExcludeFromCapture(this);
            OwnWindowHelper.KeepUsableDuringDialogs(this);
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(TaskbarCloseHook);
        }

        /// <summary>
        /// タスクバーから閉じられたときは、少し待ってから閉じる。タスクバーの「すべてのウィンドウを閉じる」は、
        /// 先に指示したウィンドウがすぐ消えると残りに指示を送らず、本体が閉じられないため（実機の記録で確認）。
        /// 待つ間に本体が閉じればそのまま終了し、閉じなければ本体に戻る。
        /// </summary>
        private IntPtr TaskbarCloseHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (!PopoutCloseLogic.IsTaskbarClose(msg, wParam.ToInt64(), lParam.ToInt64())) return IntPtr.Zero;

            handled = true;
            if (_taskbarCloseTimer != null) return IntPtr.Zero;

            _taskbarCloseTimer = new DispatcherTimer { Interval = PopoutCloseLogic.TaskbarCloseDelay };
            _taskbarCloseTimer.Tick += (_, _) =>
            {
                _taskbarCloseTimer.Stop();
                Close();
            };
            _taskbarCloseTimer.Start();
            return IntPtr.Zero;
        }

        protected override void OnClosed(EventArgs e)
        {
            _taskbarCloseTimer?.Stop();
            base.OnClosed(e);
        }

        /// <summary>本体のプレビュー画像部分を受け取って表示する。</summary>
        public void AttachPreview(FrameworkElement content) => PreviewHost.Child = content;

        /// <summary>表示中のプレビュー画像部分を手放す（本体へ戻すため）。</summary>
        public void DetachPreview() => PreviewHost.Child = null;

        /// <summary>保存画像や撮影対象の有無に合わせて、ボタンの有効/無効を本体と揃える。</summary>
        public void SetActionStates(bool hasImage, bool copyEnabled, bool hasTarget, string copyDisabledReason)
        {
            SetEnabled(BtnOpen, hasImage);
            SetEnabled(BtnCopy, copyEnabled);
            CopyDisabledMask.ToolTip = copyDisabledReason;
            SetEnabled(BtnDelete, hasImage);
            SetEnabled(BtnCapture, hasTarget);
            SetEnabled(BtnRefresh, hasTarget);
            MenuCopyLastSaved.SetEnabled(hasImage, UiText.Common_NoImage_DisabledReason);
            MenuCopySpoiler.SetEnabled(hasImage, UiText.Common_NoImage_DisabledReason);
            MenuCopyFresh.SetEnabled(hasTarget, UiText.Common_NoTarget_DisabledReason);
        }

        private static void SetEnabled(Control c, bool enabled)
        {
            c.IsEnabled = enabled;
            c.Opacity = enabled ? 1.0 : 0.4;
        }

        /// <summary>撮影ボタンのツールチップにホットキーを添える。</summary>
        public void SetCaptureHotkeyText(string hotkey)
            => BtnCapture.ToolTip = string.Format(UiText.Popout_Capture_ToolTip, hotkey);

        /// <summary>
        /// ボタン行の表示を切り替える。adjustHeight が true なら、画像のサイズと位置を変えないよう
        /// ボタン行の分だけウィンドウの高さを縮める／伸ばす（下側だけが動く）。
        /// </summary>
        public void SetToolbarCollapsed(bool collapsed, bool adjustHeight)
        {
            if (collapsed == ToolbarCollapsed) return;

            // 縮める量＝ボタン行の高さ − つまみの行の高さ（つまみは画像の下に専用の行を持つので画像に重ならない）
            double expanderHeight = BtnExpandToolbar.Height + BtnExpandToolbar.Margin.Top;

            if (collapsed)
            {
                double delta = ToolbarRow.ActualHeight + ToolbarRow.Margin.Top + ToolbarRow.Margin.Bottom - expanderHeight;
                ToolbarRow.Visibility = Visibility.Collapsed;
                BtnExpandToolbar.Visibility = Visibility.Visible;
                if (adjustHeight && delta > 0 && WindowState == WindowState.Normal)
                {
                    _collapsedHeightDelta = delta;
                    Height = Math.Max(MinHeight, Height - delta);
                }
            }
            else
            {
                ToolbarRow.Visibility = Visibility.Visible;
                BtnExpandToolbar.Visibility = Visibility.Collapsed;
                if (adjustHeight && WindowState == WindowState.Normal)
                {
                    // 起動時から折りたたんでいた場合は縮めた量が分からないので、実際のボタン行の高さで伸ばす
                    if (_collapsedHeightDelta <= 0)
                    {
                        ToolbarRow.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                        _collapsedHeightDelta = ToolbarRow.DesiredSize.Height + ToolbarRow.Margin.Top - expanderHeight;
                    }
                    Height += Math.Max(0, _collapsedHeightDelta);
                }
            }
            ToolbarCollapsed = collapsed;
        }

        private void BtnToggleToolbar_Click(object sender, RoutedEventArgs e)
            => SetToolbarCollapsed(!ToolbarCollapsed, adjustHeight: true);

        private void BtnRefresh_Click(object sender, RoutedEventArgs e) => RefreshRequested?.Invoke();
        private void BtnOpen_Click(object sender, RoutedEventArgs e) => OpenRequested?.Invoke();
        private void BtnCopy_Click(object sender, RoutedEventArgs e) => CopyRequested?.Invoke();
        private void BtnDelete_Click(object sender, RoutedEventArgs e) => DeleteRequested?.Invoke();
        private void BtnCapture_Click(object sender, RoutedEventArgs e)
        {
            // ToolTip は別ウィンドウなのでキャプチャ除外が効かない。対象に重なると写り込むため先に閉じる
            DismissToolTip(BtnCapture);
            CaptureRequested?.Invoke();
        }

        /// <summary>表示中の ToolTip を閉じ、閉じた状態を描画へ反映させる。</summary>
        internal static void DismissToolTip(FrameworkElement element)
        {
            ToolTipService.SetIsEnabled(element, false);
            ToolTipService.SetIsEnabled(element, true);
            element.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
        }

        private void BtnCopyDropdown_Click(object sender, RoutedEventArgs e)
        {
            if (BtnCopyDropdown.ContextMenu is ContextMenu menu)
            {
                menu.PlacementTarget = BtnCopyDropdown;
                menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                menu.IsOpen = true;
            }
        }

        private void MenuCopyFresh_Click(object sender, RoutedEventArgs e) => CopyTargetRequested?.Invoke(CopyTarget.FreshPreview);
        private void MenuCopyTemp_Click(object sender, RoutedEventArgs e) => CopyTargetRequested?.Invoke(CopyTarget.TempPreview);
        private void MenuCopyLastSaved_Click(object sender, RoutedEventArgs e) => CopyTargetRequested?.Invoke(CopyTarget.LastSaved);
        private void MenuCopySpoiler_Click(object sender, RoutedEventArgs e) => SpoilerCopyRequested?.Invoke();
    }
}
