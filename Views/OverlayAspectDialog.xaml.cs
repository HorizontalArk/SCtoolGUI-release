using System.Windows;

namespace SCtoolGui
{
    /// <summary>
    /// モニターを変えて縦横比が変わったときの案内。位置はすでに右下（既定）へ戻してあり、
    /// 「カスタム位置を設定し直す」を選んだときだけ true を返す。選ばずに閉じたら右下のまま。
    /// </summary>
    public partial class OverlayAspectDialog : Window
    {
        public OverlayAspectDialog(string monitorName)
        {
            InitializeComponent();
            TxtMessage.Text =
                $"{monitorName} は、カスタム位置を設定したときのモニターと縦横比が違うため、位置を右下に戻しました。\n" +
                "このモニターでカスタム位置を設定し直しますか？";
        }

        private void BtnReplace_Click(object sender, RoutedEventArgs e) => DialogResult = true;

        private void BtnKeep_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}
