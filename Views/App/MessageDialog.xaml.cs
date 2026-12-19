using System.Windows;
using System.Windows.Controls;

namespace SCtoolGui
{
    /// <summary>
    /// 確認やエラーのダイアログ。Windows 標準の MessageBox はアプリのテーマ（ライト／ダーク）に従わないため、代わりに使う。
    /// 何が起きるかを読み違えないよう、ボタンには「はい／いいえ」ではなく、押したときの動作を書く。
    /// </summary>
    public partial class MessageDialog : Window
    {
        private const string QuestionGlyph = "\uE9CE";
        private const string ErrorGlyph = "\uEA39";

        private MessageDialog(Window? owner, string title, string message)
        {
            InitializeComponent();
            Title = title;
            TxtMessage.Text = message;

            if (owner is { IsVisible: true } && owner.WindowState != WindowState.Minimized)
            {
                Owner = owner;
                return;
            }
            // 最小化したウィンドウを親にすると、ダイアログまで隠れて操作できなくなる
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Topmost = true;
        }

        /// <summary>確認する。yesLabel のボタンを押したときだけ true（閉じる・Esc は false）。</summary>
        /// <param name="focusNo">最初に noLabel のほうを選んでおくか。うっかり Enter を押しても進まないようにしたいときに使う。</param>
        public static bool Confirm(Window? owner, string title, string message,
            string yesLabel, string noLabel, bool focusNo = false)
        {
            var dialog = new MessageDialog(owner, title, message);
            dialog.SetIcon(QuestionGlyph, "SystemFillColorAttentionBrush");
            dialog.BtnYes.Content = yesLabel;
            dialog.BtnNo.Content = noLabel;
            dialog.FocusOnLoad(focusNo ? dialog.BtnNo : dialog.BtnYes);
            return dialog.ShowDialog() == true;
        }

        /// <summary>エラーを知らせる。</summary>
        public static void ShowError(Window? owner, string title, string message)
        {
            var dialog = new MessageDialog(owner, title, message);
            dialog.SetIcon(ErrorGlyph, "SystemFillColorCriticalBrush");
            dialog.BtnYes.Visibility = Visibility.Collapsed;
            dialog.BtnNo.Content = UiText.Common_Close;
            dialog.FocusOnLoad(dialog.BtnNo);
            dialog.ShowDialog();
        }

        private void SetIcon(string glyph, string brushKey)
        {
            TxtIcon.Text = glyph;
            TxtIcon.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        }

        private void FocusOnLoad(Button button) => Loaded += (_, _) => button.Focus();

        private void BtnYes_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    }
}
