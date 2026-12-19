using System.Windows;
using System.Windows.Input;

namespace SCtoolGui
{
    /// <summary>ターゲットの登録名（DisplayName）を編集するダイアログ。</summary>
    public partial class RenameWindow : Window
    {
        private readonly string _defaultName;
        private readonly string _windowTitle;

        /// <summary>入力された登録名。OKで閉じた場合のみ有効。</summary>
        public string ResultName { get; private set; } = "";

        /// <param name="currentName">現在の登録名。</param>
        /// <param name="defaultName">「既定に戻す」で復元する名前（実行ファイル名由来）。</param>
        /// <param name="windowTitle">「ウィンドウ名を貼り付け」で入れる、現在のウィンドウ名。分からなければ空。</param>
        public RenameWindow(string currentName, string defaultName, string windowTitle)
        {
            InitializeComponent();
            _defaultName = defaultName;
            _windowTitle = windowTitle;
            if (windowTitle.Length == 0)
            {
                BtnPasteWindowName.IsEnabled = false;
                BtnPasteWindowName.Opacity = 0.4;
            }

            TxtName.Text = currentName;
            TxtName.SelectAll();
            TxtName.Focus();
        }

        private void TxtName_KeyDown(object sender, KeyEventArgs e)
        {
            if (TxtError.Visibility == Visibility.Visible) TxtError.Visibility = Visibility.Collapsed;
        }

        private void BtnReset_Click(object sender, RoutedEventArgs e) => FillName(_defaultName);

        // 登録名はフォルダ名にも使うので、使えない文字を置き換え、長すぎる分を切り詰めて入れる
        private void BtnPasteWindowName_Click(object sender, RoutedEventArgs e) => FillName(FileNameUtil.ToSafeName(_windowTitle));

        /// <summary>入力欄に名前を入れる。確定はしない（続けて直せるよう、全体を選んでおく）。</summary>
        private void FillName(string name)
        {
            TxtError.Visibility = Visibility.Collapsed;
            TxtName.Text = name;
            TxtName.SelectAll();
            TxtName.Focus();
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            string name = TxtName.Text.Trim();

            if (string.IsNullOrEmpty(name))
            {
                ShowError(UiText.Rename_Empty_Error);
                return;
            }

            // フォルダ名にも使うため、パスとして成立しない名前は弾く
            if (!FileNameUtil.IsValidFolderName(name))
            {
                ShowError(UiText.Rename_InvalidChars_Error);
                return;
            }

            // 表示欄が際限なく伸びるのを防ぐ。保存フォルダ名の上限(FileNameUtil.ToSafeName)とも揃える
            if (name.Length > FileNameUtil.MaxLength)
            {
                ShowError(string.Format(UiText.Rename_TooLong_Error, FileNameUtil.MaxLength));
                return;
            }

            ResultName = name;
            DialogResult = true;
        }

        private void ShowError(string message)
        {
            TxtError.Text = message;
            TxtError.Visibility = Visibility.Visible;
            TxtName.Focus();
        }
    }
}
