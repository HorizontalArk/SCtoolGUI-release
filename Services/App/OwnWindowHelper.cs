using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SCtoolGui
{
    /// <summary>
    /// 自アプリの補助ウィンドウ（ポップアウトウィンドウ・オーバーレイ）に掛ける Win32 設定。
    ///
    /// 撮影は画面の該当範囲を切り出す方式（CopyFromScreen）なので、対象に重なった最前面の
    /// 自ウィンドウはそのまま写り込む。WDA_EXCLUDEFROMCAPTURE（Windows 10 2004 以降）を付けると
    /// 画面キャプチャから除外される（副作用として画面共有や他のスクショツールにも写らない）。
    /// </summary>
    internal static class OwnWindowHelper
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetWindowDisplayAffinity(IntPtr hWnd, out uint pdwAffinity);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool EnableWindow(IntPtr hWnd, bool bEnable);

        private const int WM_ENABLE = 0x000A;
        private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;
        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_TOOLWINDOW = 0x00000080;
        private const long WS_EX_NOACTIVATE = 0x08000000;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;

        private static IntPtr HandleOf(Window window) => new WindowInteropHelper(window).Handle;

        /// <summary>
        /// 本体がダイアログ（詳細設定や確認など）を出している間も、このウィンドウを操作できるようにする。
        /// WPF の ShowDialog は、同じアプリのほかのウィンドウをすべて操作不能にする。最前面のウィンドウが
        /// ダイアログに重なると、動かすこともできず行き詰まるため。OnSourceInitialized で呼ぶ。
        /// </summary>
        public static void KeepUsableDuringDialogs(Window window)
        {
            HwndSource.FromHwnd(HandleOf(window))?.AddHook((IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
            {
                // 操作不能にされたら、その処理が終わってから元に戻す
                if (msg == WM_ENABLE && wParam == IntPtr.Zero)
                    window.Dispatcher.BeginInvoke(() => EnableWindow(hwnd, true));
                return IntPtr.Zero;
            });
        }

        /// <summary>画面キャプチャから除外する。非対応の OS では何もしない（写り込むだけで動作は続ける）。</summary>
        public static void ExcludeFromCapture(Window window) => ExcludeFromCapture(HandleOf(window));

        /// <inheritdoc cref="ExcludeFromCapture(Window)"/>
        public static void ExcludeFromCapture(IntPtr h)
        {
#if SCTOOL_DEV
            // 開発版だけ：見た目をスクショで確認できるよう、環境変数で除外を止められる
            if (Environment.GetEnvironmentVariable("SCTOOL_DEV_NO_CAPTURE_EXCLUDE") == "1") return;
#endif
            if (h == IntPtr.Zero) return;
            try { SetWindowDisplayAffinity(h, WDA_EXCLUDEFROMCAPTURE); }
            catch { /* 除外できなくても写り込むだけなので、動作は続ける */ }
        }

        /// <summary>画面キャプチャから除外済みのウィンドウか。</summary>
        public static bool IsExcludedFromCapture(Window window)
        {
            IntPtr h = HandleOf(window);
            return h != IntPtr.Zero
                && GetWindowDisplayAffinity(h, out uint affinity)
                && affinity == WDA_EXCLUDEFROMCAPTURE;
        }

        /// <summary>
        /// クリックしてもアクティブにならず（ゲームからフォーカスを奪わない）、
        /// Alt+Tab とタスクバーに出ないウィンドウにする。
        /// </summary>
        public static void MakeNoActivateToolWindow(Window window)
        {
            IntPtr h = HandleOf(window);
            if (h == IntPtr.Zero) return;
            long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(h, GWL_EXSTYLE, new IntPtr(ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE));
        }

        /// <summary>
        /// 最前面の中で一番手前に置き直す。対象ウィンドウ側も最前面（最前面固定や前面化）になると
        /// 後から最前面になった方が手前に来るため、撮影や最前面固定の後に呼んで重なり順を取り戻す。
        /// </summary>
        public static void ReassertTopmost(Window? window)
        {
            if (window == null || !window.IsVisible) return;
            IntPtr h = HandleOf(window);
            if (h == IntPtr.Zero) return;
            SetWindowPos(h, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
    }
}
