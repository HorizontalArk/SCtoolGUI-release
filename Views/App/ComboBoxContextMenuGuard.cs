using System.Windows;
using System.Windows.Controls;

namespace SCtoolGui
{
    /// <summary>
    /// プルダウンの右クリックで、意味のないメニューが出ないようにする。
    /// Fluent テーマは、文字を入力できないプルダウンにも「コピー／切り取り／貼り付け」を付けるため。
    /// </summary>
    public static class ComboBoxContextMenuGuard
    {
        /// <summary>アプリ起動時に1回だけ呼ぶ。</summary>
        public static void Register()
            => EventManager.RegisterClassHandler(typeof(ComboBox), FrameworkElement.ContextMenuOpeningEvent,
                new ContextMenuEventHandler(OnContextMenuOpening));

        private static void OnContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            if (sender is not ComboBox combo || combo.IsEditable) return;

            // 画面側で付けたメニュー（Local）だけを出す。一覧を開いている間は、一覧の操作と紛れるので出さない
            bool isOwnMenu = DependencyPropertyHelper.GetValueSource(combo, FrameworkElement.ContextMenuProperty)
                .BaseValueSource == BaseValueSource.Local;
            if (!isOwnMenu || combo.IsDropDownOpen) e.Handled = true;
        }
    }
}
