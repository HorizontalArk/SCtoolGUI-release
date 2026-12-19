using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace SCtoolGui
{
    /// <summary>
    /// 無効なボタンに重ねる透明な板。禁止カーソルと、押せない理由のツールチップを出す。
    /// WPF は無効なコントロールのカーソル指定を無視するため、ボタンの代わりにこの板がマウスを受ける。
    /// ボタンと同じ場所（同じ Grid のセルで、ボタンより後）に置き、ToolTip に押せない理由を書く。
    /// </summary>
    public sealed class DisabledMask : Border
    {
        /// <summary>覆う相手。無効の間だけ板を出す。</summary>
        public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(
            nameof(Target), typeof(FrameworkElement), typeof(DisabledMask), new PropertyMetadata(null, OnTargetChanged));

        public FrameworkElement? Target
        {
            get => (FrameworkElement?)GetValue(TargetProperty);
            set => SetValue(TargetProperty, value);
        }

        public DisabledMask()
        {
            Background = Brushes.Transparent; // 塗りが無い（null）とマウスを受けられない
            Cursor = Cursors.No;
            Visibility = Visibility.Collapsed;
        }

        private static void OnTargetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var mask = (DisabledMask)d;
            if (e.NewValue is not FrameworkElement target) return;
            mask.SetBinding(VisibilityProperty, new Binding(nameof(IsEnabled)) { Source = target, Converter = VisibleWhenDisabled.Instance });
            // ボタンの外側の余白では、禁止カーソルを出さない
            mask.SetBinding(MarginProperty, new Binding(nameof(Margin)) { Source = target });
        }

        private sealed class VisibleWhenDisabled : IValueConverter
        {
            public static readonly VisibleWhenDisabled Instance = new();

            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
                => value is true ? Visibility.Collapsed : Visibility.Visible;

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
                => throw new NotSupportedException();
        }
    }
}
