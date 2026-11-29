using System.Windows;

namespace SCtoolGui
{
    /// <summary>
    /// アプリの UI テーマ（System=OS追従 / Light / Dark）を適用する。
    /// WPF 標準の Fluent テーマ（ThemeMode）を切り替える。
    /// </summary>
    public static class ThemeManager
    {
        public static void Apply(string? theme)
        {
            if (Application.Current == null) return;

            Application.Current.ThemeMode = theme switch
            {
                "Light" => ThemeMode.Light,
                "Dark" => ThemeMode.Dark,
                _ => ThemeMode.System,
            };

            // テーマを切り替えると Mica が掛け直されることがあるため、表示中のウィンドウに単色背景を適用し直す
            Application.Current.Dispatcher.BeginInvoke(
                new System.Action(SolidBackdrop.ApplyToOpenWindows),
                System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }
}
