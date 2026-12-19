using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace SCtoolGui
{
    /// <summary>
    /// 操作行（詳細設定 / フォルダ / オーバーレイの表示切り替え / 撮影）のうち、フォルダボタンと撮影ボタンの見せ方。
    /// </summary>
    public partial class MainWindow
    {
        // -------------------------------------------------------------------
        // フォルダ
        // -------------------------------------------------------------------

        /// <summary>選択中のアプリのフォルダ。登録名のフォルダに分けない設定、または対象が未選択なら null。</summary>
        private string? CurrentAppFolder => SaveFolderResolver.AppFolder(
            _settingsManager.Current.SaveDirectory,
            _settingsManager.Current.SaveInWindowNameFolder,
            CurrentTarget != null ? CurrentFolderName : null);

        private void BtnOpenFolder_Click(object sender, RoutedEventArgs e)
            => OpenFolder(SaveFolderResolver.DefaultToOpen(
                _settingsManager.Current.SaveDirectory, CurrentAppFolder, Directory.Exists));

        // フォルダボタン ▽ メニュー
        private void MenuOpenAppFolder_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentAppFolder is string folder) OpenFolder(folder);
        }

        private void MenuOpenParentFolder_Click(object sender, RoutedEventArgs e)
            => OpenFolder(_settingsManager.Current.SaveDirectory);

        private void OpenFolder(string path)
        {
            if (Directory.Exists(path))
            {
                try { ExternalLauncher.OpenFolder(path); }
                catch (Exception ex) { Log(LogLevel.Error, LogMessages.OpenFolderFailed(ex.Message)); }
            }
            else
            {
                Log(LogLevel.Warning, LogMessages.FolderToOpenMissing);
            }
        }

        private void BtnOpenFolderDropdown_Click(object sender, RoutedEventArgs e) => OpenDropdownMenu(sender);

        /// <summary>メニューを開くたびに、いまの対象に合わせて項目の文言と有効/無効を更新する。</summary>
        private void FolderMenu_Opened(object sender, RoutedEventArgs e)
        {
            string? appFolder = CurrentAppFolder;
            bool exists = appFolder != null && Directory.Exists(appFolder);

            string appText = appFolder == null
                ? UiText.Main_OpenAppFolder_NoTarget
                : string.Format(UiText.Main_OpenAppFolder_Menu, CurrentFolderName) + (exists ? "" : UiText.Main_OpenAppFolder_NotYetSuffix);
            // 登録名の「_」がアクセスキーとして消えないよう、重ねて書く。
            // TextBlock で渡すと、無効のときの文字色が届かず、押せるように見えてしまう
            MenuOpenAppFolder.Header = appText.Replace("_", "__");
            MenuOpenAppFolder.SetEnabled(exists, appFolder == null
                ? UiText.Common_NoTarget_DisabledReason : UiText.Common_FolderMissing_DisabledReason);

            MenuOpenParentFolder.SetEnabled(
                Directory.Exists(_settingsManager.Current.SaveDirectory), UiText.Common_FolderMissing_DisabledReason);
        }

        /// <summary>
        /// フォルダボタンの▽は、登録名のフォルダに分ける設定のときだけ出す
        /// （分けない設定では開く場所が1つしか無い）。
        /// </summary>
        private void UpdateFolderButton()
        {
            var visibility = _settingsManager.Current.SaveInWindowNameFolder ? Visibility.Visible : Visibility.Collapsed;
            FolderDropdownSeparator.Visibility = visibility;
            BtnOpenFolderDropdown.Visibility = visibility;
        }

        /// <summary>スプリットボタン右「▽」：付属の ContextMenu をボタンの下に開く。</summary>
        private static void OpenDropdownMenu(object sender)
        {
            if (sender is Button { ContextMenu: ContextMenu menu } btn)
            {
                menu.PlacementTarget = btn;
                menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                menu.IsOpen = true;
            }
        }

        // -------------------------------------------------------------------
        // 撮影ボタン
        // -------------------------------------------------------------------

        private static string CaptureLabelFull => UiText.Common_TakeScreenshot;
        private static string CaptureLabelShort => UiText.Common_Capture;

        private void BtnCapture_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (e.WidthChanged) UpdateCaptureButtonLayout();
        }

        /// <summary>
        /// 撮影ボタンの幅に合わせて、文字が切れないようホットキー表示を省き、足りなければ「撮影」に縮める。
        /// 省いてもホットキーが分かるよう、ツールチップには常に添える。
        /// </summary>
        private void UpdateCaptureButtonLayout()
        {
            BtnCapture.ToolTip = UiText.Main_Capture_ToolTip + TxtCaptureHotkey.Text;

            if (BtnCapture.ActualWidth <= 0) return; // まだ配置されていない（配置されたら SizeChanged で呼ばれる）

            double available = BtnCapture.ActualWidth
                - BtnCapture.Padding.Left - BtnCapture.Padding.Right
                - BtnCapture.BorderThickness.Left - BtnCapture.BorderThickness.Right;

            double iconWidth = CaptureIcon.FontSize + CaptureIcon.Margin.Left + CaptureIcon.Margin.Right;
            double labelWidth = iconWidth + MeasureText(TxtCaptureLabel, CaptureLabelFull);
            double hotkeyWidth = CaptureHotkeyBadge.Margin.Left
                + CaptureHotkeyBadge.Padding.Left + CaptureHotkeyBadge.Padding.Right
                + MeasureText(TxtCaptureHotkey, TxtCaptureHotkey.Text);

            var label = CaptureButtonLayout.Decide(available, labelWidth, hotkeyWidth);
            TxtCaptureLabel.Text = label == CaptureButtonLabel.Short ? CaptureLabelShort : CaptureLabelFull;
            CaptureHotkeyBadge.Visibility = label == CaptureButtonLabel.Full ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>同じ書式で文字を並べたときの幅（いま隠れている要素でも測れるよう、別に作って測る）。</summary>
        private static double MeasureText(TextBlock like, string text)
        {
            var probe = new TextBlock
            {
                Text = text,
                FontFamily = like.FontFamily,
                FontSize = like.FontSize,
                FontWeight = like.FontWeight,
                FontStyle = like.FontStyle,
                FontStretch = like.FontStretch,
            };
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return probe.DesiredSize.Width;
        }
    }
}
