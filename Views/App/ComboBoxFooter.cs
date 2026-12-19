using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace SCtoolGui
{
    /// <summary>プルダウンの一覧の下に、スクロールしても動かない部品を付ける。</summary>
    public static class ComboBoxFooter
    {
        /// <summary>
        /// 一覧の下に footer を固定する。テーマの内部の作りに頼るので、作りが変わって付けられなければ false を返す。
        /// </summary>
        public static bool TryAttach(ComboBox combo, FrameworkElement footer)
        {
            combo.ApplyTemplate();
            if (combo.Template?.FindName("PART_Popup", combo) is not Popup { Child: DependencyObject root }) return false;
            if (FindScrollViewer(root) is not { Parent: Panel panel } list) return false;

            int index = panel.Children.IndexOf(list);
            panel.Children.RemoveAt(index);

            var dock = new DockPanel();
            DockPanel.SetDock(footer, Dock.Bottom);
            dock.Children.Add(footer);
            dock.Children.Add(list);
            panel.Children.Insert(index, dock);
            return true;
        }

        private static ScrollViewer? FindScrollViewer(DependencyObject element)
        {
            if (element is ScrollViewer found) return found;
            foreach (object child in LogicalTreeHelper.GetChildren(element))
            {
                if (child is DependencyObject d && FindScrollViewer(d) is ScrollViewer result) return result;
            }
            return null;
        }
    }
}
