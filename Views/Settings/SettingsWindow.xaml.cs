using System.Collections.Generic;
using System.Windows;

namespace SCtoolGui
{
    /// <summary>bool を反転する。統一チェック ON のときプレビュー個別項目を無効化するために使う。</summary>
    public class InverseBoolConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, System.Type targetType, object parameter, System.Globalization.CultureInfo culture)
            => value is bool b ? !b : true;
        public object ConvertBack(object value, System.Type targetType, object parameter, System.Globalization.CultureInfo culture)
            => value is bool b ? !b : false;
    }

    public partial class SettingsWindow : Window
    {
        // ダイアログ表示元から渡された設定そのもの。保存ボタン押下時にこの参照へ直接書き戻すため、
        // 呼び出し側は ShowDialog() が true を返した後、追加のコピー作業なしに最新値を参照できる。
        private readonly AppSettings _settings;

        /// <summary>オーバーレイ位置のコンボボックスの並び（左上・上中央・右上・左下・右下・カスタム位置）。</summary>
        private static readonly string[] OverlayPositionOrder =
        {
            OverlayPosition.TopLeft, OverlayPosition.TopCenter, OverlayPosition.TopRight,
            OverlayPosition.BottomLeft, OverlayPosition.BottomRight, OverlayPosition.Custom,
        };

        private static readonly int CustomPositionIndex = System.Array.IndexOf(OverlayPositionOrder, OverlayPosition.Custom);
        private static readonly int DefaultPositionIndex = System.Array.IndexOf(OverlayPositionOrder, OverlayPosition.Default);

        /// <summary>カスタム位置（保存ボタンを押すまでは設定に書かない）。</summary>
        private double? _overlayCustomX, _overlayCustomY, _overlayCustomAspect;

        /// <summary>コンボボックスをコードから切り替えている間は、選択変更の処理をしない。</summary>
        private bool _suppressOverlayEvents;

        /// <summary>位置の直前の選択。配置モードを取り消したときに戻す。</summary>
        private int _prevOverlayPositionIndex;

        public SettingsWindow(AppSettings settings, bool developerUnlocked)
        {
            _settings = settings;
            InitializeComponent();
            TxtSaveDir.Text = settings.SaveDirectory;
            ChkCtrl.IsChecked = (settings.HotkeyModifiers & 0x0002) != 0;
            ChkShift.IsChecked = (settings.HotkeyModifiers & 0x0004) != 0;
            ChkAlt.IsChecked = (settings.HotkeyModifiers & 0x0001) != 0;

            // A〜Z ＋ 0〜9 ＋ F1〜F12 を選択肢にする
            CmbKey.ItemsSource = HotKeyDisplay.SelectableKeys;

            CmbKey.SelectedItem = HotKeyDisplay.KeyText(settings.HotkeyKey);

            ChkAppTopmost.IsChecked = settings.AppTopmost;
            ChkSaveInWindowFolder.IsChecked = settings.SaveInWindowNameFolder;
            ChkResetSettingsOnWindowChange.IsChecked = settings.ResetSettingsOnWindowChange;
            ChkAutoCopyClipboard.IsChecked = settings.AutoCopyClipboard;
            ChkCopyAsFileToo.IsChecked = settings.CopyAsFileToo;

            ChkPlayShutterSound.IsChecked = settings.PlayShutterSound;

            // 0.0〜1.0 の音量を 0〜100 に変換してスライダーにセット
            SldVolume.Value = settings.ShutterVolume * 100;

            ChkAlwaysRunAsAdmin.IsChecked = settings.AlwaysRunAsAdmin;
            if (ProcessElevation.IsCurrentProcessElevated())
            {
                BtnRestartAsAdmin.IsEnabled = false;
                BtnRestartAsAdmin.ToolTip = "すでに管理者として動いています。";
            }

            CmbTheme.SelectedIndex = settings.Theme switch { "Light" => 1, "Dark" => 2, _ => 0 };

            TxtIconPath.Text = settings.IconPath;

            CmbVerticalSide.SelectedIndex = settings.VerticalPreviewSide == "Left" ? 1 : 0;
            CmbAutoSwitch.SelectedIndex = settings.PreviewAutoSwitch switch
            {
                "Off" => 0,
                "Force" => 2,
                _ => 1, // Prompt
            };

            CmbOverlayMode.SelectedIndex = settings.OverlayMode switch
            {
                OverlayMode.MinimizedOnly => 1,
                OverlayMode.Always => 2,
                _ => 0,
            };
            LoadOverlayPlacement(settings);
            LoadOverlayAppearance(settings);
            LoadPreviewToast(settings);

            ChkUseWindowTitleForFileName.IsChecked = settings.UseWindowTitleForFileName;
            CmbSaveFormat.SelectedIndex = CaptureFormat.IsPng(settings.SaveFormat) ? 1 : 0;
            CmbFileNameOrder.SelectedIndex = CaptureFileNameOrder.IsTimeFirst(settings.FileNameOrder) ? 1 : 0;
            CmbCopySource.SelectedIndex = settings.CopySource switch
            {
                "TempPreview" => 1,
                "FreshPreview" => 2,
                _ => 0,
            };

            ChkUnifyFocus.IsChecked = settings.UnifyCaptureAndPreviewFocus;
            ChkRestoreFocusOnCapture.IsChecked = settings.RestoreFocusToToolOnCapture;
            ChkRestoreFocusOnPreview.IsChecked = settings.RestoreFocusToToolOnPreview;

            // マーカー解錠時のみ開発者モードトグルを出す。未解錠なら一切出さない。
            ChkDeveloperMode.Visibility = developerUnlocked ? Visibility.Visible : Visibility.Collapsed;
            ChkDeveloperMode.IsChecked = developerUnlocked && settings.DeveloperModeEnabled;
            ChkIncludePrereleases.IsChecked = settings.IncludePrereleases;
            UpdateDeveloperTabVisibility();
            UpdateDevStatus();
        }

        private void ChkDeveloperMode_Changed(object sender, RoutedEventArgs e)
            => UpdateDeveloperTabVisibility();

        /// <summary>開発者タブは、トグルが表示済み(=解錠)かつ ON のときだけ表示する。判定自体はDeveloperModeGateへ委譲。</summary>
        private void UpdateDeveloperTabVisibility()
        {
            bool unlocked = ChkDeveloperMode.Visibility == Visibility.Visible;
            bool toggleOn = ChkDeveloperMode.IsChecked == true;
            bool show = DeveloperModeGate.ShouldShowDeveloperTab(unlocked, toggleOn);
            if (TabDeveloper != null)
                TabDeveloper.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        }

        private string? _devStatusText;
        private void UpdateDevStatus()
            => TxtDevStatus.Text = _devStatusText ?? "（情報なし）";

        /// <summary>MainWindow から現在バージョン等の状態文言を渡す。</summary>
        public void SetDeveloperStatus(string text) { _devStatusText = text; UpdateDevStatus(); }

        // バージョン一覧・適用は MainWindow 側のサービスに委譲するため、コールバックで橋渡しする。
        public System.Func<System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<string>>>? LoadVersions;
        public System.Func<string, System.Threading.Tasks.Task>? ApplyVersion;

        private async void BtnReloadVersions_Click(object sender, RoutedEventArgs e)
        {
            if (LoadVersions == null) return;
            CmbVersions.ItemsSource = null;
            var list = await LoadVersions();
            CmbVersions.ItemsSource = list;
            if (list.Count > 0) CmbVersions.SelectedIndex = 0;
        }

        private async void BtnApplyVersion_Click(object sender, RoutedEventArgs e)
        {
            if (ApplyVersion == null || CmbVersions.SelectedItem is not string ver) return;
            var ok = MessageBox.Show($"バージョン {ver} へ変更して再起動します。よろしいですか？",
                "バージョン変更", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (ok != MessageBoxResult.Yes) return;
            await ApplyVersion(ver);
        }

        private void BtnBrowseIcon_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "アイコン画像を選択してください",
                Filter = "画像ファイル (*.ico;*.png;*.jpg;*.jpeg;*.bmp)|*.ico;*.png;*.jpg;*.jpeg;*.bmp|すべてのファイル (*.*)|*.*",
            };
            if (dialog.ShowDialog() == true)
            {
                TxtIconPath.Text = dialog.FileName;
            }
        }

        private void BtnClearIcon_Click(object sender, RoutedEventArgs e)
        {
            TxtIconPath.Text = "";
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = "保存フォルダを選択してください",
            };

            // 存在しないパスを渡すとダイアログが既定の場所で開いてしまうため、
            // 実在する場合だけ初期位置として指定する
            if (System.IO.Directory.Exists(TxtSaveDir.Text))
            {
                dialog.InitialDirectory = TxtSaveDir.Text;
            }

            if (dialog.ShowDialog() == true)
            {
                TxtSaveDir.Text = dialog.FolderName;
            }
        }

        /// <summary>「今すぐ管理者として再起動」で確認に「はい」と答えたか。保存のあと、本体が再起動する。</summary>
        public bool RestartAsAdminRequested { get; private set; }

        private void BtnRestartAsAdmin_Click(object sender, RoutedEventArgs e)
        {
            string note = ChkAlwaysRunAsAdmin.IsChecked == true
                ? "「常に管理者として起動する」がオンなので、次回からも管理者で起動します。"
                : "管理者で動くのは今回だけです。次に起動したときは、通常の権限に戻ります。";
            var answer = MessageBox.Show(this,
                "この画面の変更を保存して、SCtool を管理者として再起動します。よろしいですか？\n\n" + note,
                "管理者として再起動",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes) return;

            RestartAsAdminRequested = true;
            SaveAndClose();
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e) => SaveAndClose();

        /// <summary>この画面の内容を設定に書き込んで閉じる。</summary>
        private void SaveAndClose()
        {
            _settings.SaveDirectory = TxtSaveDir.Text;

            uint modifiers = 0;
            if (ChkCtrl.IsChecked == true) modifiers |= 0x0002;
            if (ChkShift.IsChecked == true) modifiers |= 0x0004;
            if (ChkAlt.IsChecked == true) modifiers |= 0x0001;
            _settings.HotkeyModifiers = modifiers;

            _settings.HotkeyKey = HotKeyDisplay.ParseKey(CmbKey.SelectedItem?.ToString());

            _settings.AppTopmost = ChkAppTopmost.IsChecked == true;
            _settings.SaveInWindowNameFolder = ChkSaveInWindowFolder.IsChecked == true;
            _settings.ResetSettingsOnWindowChange = ChkResetSettingsOnWindowChange.IsChecked == true;
            _settings.AutoCopyClipboard = ChkAutoCopyClipboard.IsChecked == true;
            _settings.CopyAsFileToo = ChkCopyAsFileToo.IsChecked == true;
            _settings.PlayShutterSound = ChkPlayShutterSound.IsChecked == true;

            // スライダーの 0〜100 を 0.0〜1.0 に戻して保存
            _settings.ShutterVolume = SldVolume.Value / 100.0;

            _settings.AlwaysRunAsAdmin = ChkAlwaysRunAsAdmin.IsChecked == true;

            _settings.Theme = CmbTheme.SelectedIndex switch { 1 => "Light", 2 => "Dark", _ => "System" };

            _settings.IconPath = TxtIconPath.Text;

            _settings.VerticalPreviewSide = CmbVerticalSide.SelectedIndex == 1 ? "Left" : "Right";
            _settings.PreviewAutoSwitch = CmbAutoSwitch.SelectedIndex switch
            {
                0 => "Off",
                2 => "Force",
                _ => "Prompt",
            };

            _settings.OverlayMode = CmbOverlayMode.SelectedIndex switch
            {
                1 => OverlayMode.MinimizedOnly,
                2 => OverlayMode.Always,
                _ => OverlayMode.Off,
            };
            SaveOverlayPlacement();
            SaveOverlayAppearance();
            WritePreviewToastTo(_settings);

            _settings.UseWindowTitleForFileName = ChkUseWindowTitleForFileName.IsChecked == true;
            _settings.SaveFormat = CmbSaveFormat.SelectedIndex == 1 ? CaptureFormat.Png : CaptureFormat.Jpeg;
            _settings.FileNameOrder = CmbFileNameOrder.SelectedIndex == 1 ? CaptureFileNameOrder.TimeFirst : CaptureFileNameOrder.NameFirst;
            _settings.CopySource = CmbCopySource.SelectedIndex switch
            {
                1 => "TempPreview",
                2 => "FreshPreview",
                _ => "LastSaved",
            };

            _settings.UnifyCaptureAndPreviewFocus = ChkUnifyFocus.IsChecked == true;
            _settings.RestoreFocusToToolOnCapture = ChkRestoreFocusOnCapture.IsChecked == true;
            _settings.RestoreFocusToToolOnPreview = ChkRestoreFocusOnPreview.IsChecked == true;

            _settings.DeveloperModeEnabled = ChkDeveloperMode.IsChecked == true;
            _settings.IncludePrereleases = ChkIncludePrereleases.IsChecked == true;

            this.DialogResult = true;
        }
    }
}