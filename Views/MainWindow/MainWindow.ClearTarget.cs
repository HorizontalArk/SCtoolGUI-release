using System.Windows;
using System.Windows.Controls;

namespace SCtoolGui
{
    /// <summary>ウィンドウの指定を自分で外す操作（プルダウンの右クリックメニューと、一覧の下のボタン）。</summary>
    public partial class MainWindow
    {
        /// <summary>一覧の下の「ウィンドウの指定を外す」。一覧を初めて開くときに作る。</summary>
        private Button? _clearTargetButton;

        private void TargetMenu_Opened(object sender, RoutedEventArgs e)
            => MenuClearTarget.SetEnabled(CurrentTarget != null, UiText.Main_ClearTarget_DisabledReason);

        private void ClearTarget_Click(object sender, RoutedEventArgs e)
        {
            CmbWindows.IsDropDownOpen = false;
            if (CurrentTarget != null) ClearTarget();
        }

        private void UpdateClearTargetButton()
        {
            if (_clearTargetButton == null)
            {
                _clearTargetButton = new Button
                {
                    Content = UiText.Main_ClearTarget_Button,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Margin = new Thickness(6),
                    Focusable = false, // 一覧の矢印キーでの操作を妨げない
                };
                _clearTargetButton.Click += ClearTarget_Click;

                var footer = new Grid();
                footer.Children.Add(_clearTargetButton);
                footer.Children.Add(new DisabledMask
                {
                    Target = _clearTargetButton,
                    ToolTip = UiText.Main_ClearTarget_DisabledReason,
                });
                // 付けられなくても、右クリックメニューからは外せる
                ComboBoxFooter.TryAttach(CmbWindows, footer);
            }
            SetButtonEnabled(_clearTargetButton, CurrentTarget != null);
        }
    }
}
