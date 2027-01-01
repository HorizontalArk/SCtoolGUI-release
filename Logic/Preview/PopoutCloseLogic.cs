using System;

namespace SCtoolGui
{
    /// <summary>ポップアウトウィンドウの閉じ方の判定。</summary>
    public static class PopoutCloseLogic
    {
        private const int WM_SYSCOMMAND = 0x0112;
        private const long SC_CLOSE = 0xF060;

        /// <summary>WM_SYSCOMMAND の wParam の下位4ビットは Windows が内部で使うので、比べる前に落とす。</summary>
        private const long SysCommandMask = 0xFFF0;

        /// <summary>
        /// 閉じる指示を受けてから、実際に閉じるまで待つ時間。タスクバーは1ミリ秒ほどで次のウィンドウへ指示を送るので、
        /// 余裕を見ても待たされたと感じない長さにする。
        /// </summary>
        public static readonly TimeSpan TaskbarCloseDelay = TimeSpan.FromMilliseconds(200);

        /// <summary>
        /// タスクバーから届いた閉じる指示か。タイトルバーの × ではマウスの位置が lParam に入り、タスクバーからは 0 になる。
        /// Alt+F4 も 0 だが、閉じるのが少し遅れるだけなので区別しない。
        /// </summary>
        public static bool IsTaskbarClose(int msg, long wParam, long lParam)
            => msg == WM_SYSCOMMAND && (wParam & SysCommandMask) == SC_CLOSE && lParam == 0;
    }
}
