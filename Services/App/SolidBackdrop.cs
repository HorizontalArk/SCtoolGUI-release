using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SCtoolGui
{
    /// <summary>
    /// ウィンドウの背景を、アクティブかどうかに関係なく同じ単色にする。
    ///
    /// WPF の Fluent テーマ（ThemeMode）はウィンドウに Mica を掛けるため、アクティブなときは
    /// 壁紙の色がうっすら混ざり、非アクティブになると単色のグレーに変わる。SCtool は撮影のたびに
    /// 対象ウィンドウを前面に出してフォーカスが動くので、そのたびに色味が変わって見えていた。
    /// Mica を切り（DWMSBT_NONE）、背景をテーマの不透明な色で塗ることで色を固定する。
    /// </summary>
    internal static class SolidBackdrop
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
        private const int DWMSBT_NONE = 1;

        /// <summary>Fluent テーマの不透明な背景色（ダーク #202020 / ライト #F3F3F3）。テーマ変更に追従する。</summary>
        private const string BackgroundBrushKey = "SolidBackgroundFillColorBaseBrush";

        /// <summary>アプリ内のすべてのウィンドウに、表示されるたびに適用されるよう登録する。</summary>
        public static void Register()
        {
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
                new RoutedEventHandler((s, _) => { if (s is Window w) Apply(w); }));
        }

        /// <summary>テーマを切り替えた後など、開いているウィンドウに適用し直す。</summary>
        public static void ApplyToOpenWindows()
        {
            if (Application.Current == null) return;
            foreach (Window w in Application.Current.Windows) Apply(w);
        }

        public static void Apply(Window window)
        {
            // オーバーレイや配置モードの暗い画面など、透過ウィンドウは対象外
            if (window.AllowsTransparency) return;

            window.SetResourceReference(Window.BackgroundProperty, BackgroundBrushKey);

            IntPtr h = new WindowInteropHelper(window).Handle;
            if (h == IntPtr.Zero) return;
            try
            {
                int none = DWMSBT_NONE;
                DwmSetWindowAttribute(h, DWMWA_SYSTEMBACKDROP_TYPE, ref none, sizeof(int));
            }
            catch { /* 背景の見た目だけの問題なので、動作は続ける */ }
        }
    }
}
