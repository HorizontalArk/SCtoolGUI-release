using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Microsoft.Win32;

namespace SCtoolGui
{
    /// <summary>
    /// 初回セットアップウィザード。見せる区画は <see cref="SetupWizardPlan.SectionsToShow"/> で決まり、
    /// 一度済ませた人には増えた区画だけが出る。完了後は <see cref="ApplyTo"/> で、見せた区画の値だけを書き戻す。
    /// </summary>
    public partial class SetupWizardWindow : Window
    {
        private readonly HashSet<SetupSection> _sections;

        public bool CreateDesktopShortcut => ChkDesktop.IsChecked == true;
        public bool CreateStartMenuShortcut => ChkStartMenu.IsChecked == true;

        /// <summary>ショートカット区画を見せたか。見せていなければショートカットは作らない。</summary>
        public bool ShowsShortcuts => _sections.Contains(SetupSection.Shortcuts);

        private string _saveDirectory;

        /// <param name="current">現在の設定。各区画の初期値に使う（ここでは書き換えない）。</param>
        /// <param name="completedVersion">済ませたウィザードの版。0 なら初回。</param>
        public SetupWizardWindow(AppSettings current, int completedVersion)
        {
            InitializeComponent();
            _sections = SetupWizardPlan.SectionsToShow(completedVersion).ToHashSet();

            if (SetupWizardPlan.IsFollowUp(completedVersion))
            {
                Title = UiText.Wizard_Updated_Title;
                TxtHeading.Text = UiText.Wizard_Updated_Heading;
                TxtLead.Text = UiText.Wizard_Updated_Lead;
            }

            SecShortcuts.Visibility = VisibleIf(SetupSection.Shortcuts);
            SecSaveLocation.Visibility = VisibleIf(SetupSection.SaveLocation);
            SecFileName.Visibility = VisibleIf(SetupSection.FileName);
            SecHotkey.Visibility = VisibleIf(SetupSection.Hotkey);
            SecAppearance.Visibility = VisibleIf(SetupSection.Appearance);
            SecOverlay.Visibility = VisibleIf(SetupSection.Overlay);
            SecPreviewToast.Visibility = VisibleIf(SetupSection.PreviewToast);

            _saveDirectory = current.SaveDirectory;
            TxtSaveDir.Text = current.SaveDirectory;
            ChkPerAppFolder.IsChecked = current.SaveInWindowNameFolder;

            CmbSaveFormat.SelectedIndex = CaptureFormat.IsPng(current.SaveFormat) ? 1 : 0;
            CmbFileNameOrder.SelectedIndex = CaptureFileNameOrder.IsTimeFirst(current.FileNameOrder) ? 1 : 0;

            ChkCtrl.IsChecked = (current.HotkeyModifiers & HotKeyDisplay.ModCtrl) != 0;
            ChkShift.IsChecked = (current.HotkeyModifiers & HotKeyDisplay.ModShift) != 0;
            ChkAlt.IsChecked = (current.HotkeyModifiers & HotKeyDisplay.ModAlt) != 0;
            CmbKey.ItemsSource = HotKeyDisplay.SelectableKeys;
            CmbKey.SelectedItem = HotKeyDisplay.KeyText(current.HotkeyKey);

            CmbTheme.SelectedIndex = current.Theme switch { "Light" => 1, "Dark" => 2, _ => 0 };
            CmbOrientation.SelectedIndex = current.PreviewOrientation == "Vertical" ? 1 : 0;

            CmbToastMode.SelectedIndex = current.PreviewToastMode switch
            {
                PreviewToastMode.Off => 0,
                PreviewToastMode.Always => 2,
                _ => 1,
            };

            CmbOverlayMode.SelectedIndex = current.OverlayMode switch
            {
                OverlayMode.MinimizedOnly => 1,
                OverlayMode.Always => 2,
                _ => 0,
            };
        }

        private Visibility VisibleIf(SetupSection section)
            => _sections.Contains(section) ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>見せた区画の値だけを設定へ書き戻す。見せていない区画の設定には触れない。</summary>
        public void ApplyTo(AppSettings s)
        {
            if (_sections.Contains(SetupSection.SaveLocation))
            {
                s.SaveDirectory = _saveDirectory;
                s.SaveInWindowNameFolder = ChkPerAppFolder.IsChecked == true;
            }
            if (_sections.Contains(SetupSection.FileName))
            {
                s.SaveFormat = CmbSaveFormat.SelectedIndex == 1 ? CaptureFormat.Png : CaptureFormat.Jpeg;
                s.FileNameOrder = CmbFileNameOrder.SelectedIndex == 1 ? CaptureFileNameOrder.TimeFirst : CaptureFileNameOrder.NameFirst;
            }
            if (_sections.Contains(SetupSection.Hotkey))
            {
                uint modifiers = 0;
                if (ChkCtrl.IsChecked == true) modifiers |= HotKeyDisplay.ModCtrl;
                if (ChkShift.IsChecked == true) modifiers |= HotKeyDisplay.ModShift;
                if (ChkAlt.IsChecked == true) modifiers |= HotKeyDisplay.ModAlt;
                s.HotkeyModifiers = modifiers;
                s.HotkeyKey = HotKeyDisplay.ParseKey(CmbKey.SelectedItem?.ToString());
            }
            if (_sections.Contains(SetupSection.Appearance))
            {
                s.Theme = CmbTheme.SelectedIndex switch { 1 => "Light", 2 => "Dark", _ => "System" };
                s.PreviewOrientation = CmbOrientation.SelectedIndex == 1 ? "Vertical" : "Horizontal";
            }
            if (_sections.Contains(SetupSection.Overlay))
            {
                s.OverlayMode = CmbOverlayMode.SelectedIndex switch
                {
                    1 => OverlayMode.MinimizedOnly,
                    2 => OverlayMode.Always,
                    _ => OverlayMode.Off,
                };
            }
            if (_sections.Contains(SetupSection.PreviewToast))
            {
                s.PreviewToastMode = CmbToastMode.SelectedIndex switch
                {
                    0 => PreviewToastMode.Off,
                    2 => PreviewToastMode.Always,
                    _ => PreviewToastMode.MinimizedOnly,
                };
            }
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog { Title = UiText.Wizard_PickSaveDirectory_Title };
            if (!string.IsNullOrEmpty(_saveDirectory))
                dlg.InitialDirectory = _saveDirectory;
            if (dlg.ShowDialog() == true)
            {
                _saveDirectory = dlg.FolderName;
                TxtSaveDir.Text = dlg.FolderName;
            }
        }

        private void BtnDone_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }
    }
}
