namespace SCtoolGui
{
    /// <summary>撮影ボタンの表示の詰め方。</summary>
    public enum CaptureButtonLabel
    {
        /// <summary>「スクリーンショットを撮る」＋ホットキー。</summary>
        Full,
        /// <summary>「スクリーンショットを撮る」だけ（ホットキーはツールチップで見せる）。</summary>
        NoHotkey,
        /// <summary>「撮影」だけ。</summary>
        Short,
    }

    /// <summary>
    /// 撮影ボタンの幅に収まる表示を決める純粋ロジック。
    /// 同じ行のボタンが増えたり縦モードで操作群を狭めたりしても、文字が途中で切れないようにする。
    /// </summary>
    public static class CaptureButtonLayout
    {
        /// <param name="available">ボタンの中で使える幅。</param>
        /// <param name="labelWidth">アイコン＋「スクリーンショットを撮る」の幅。</param>
        /// <param name="hotkeyWidth">ホットキー表示の幅（左の余白を含む）。</param>
        public static CaptureButtonLabel Decide(double available, double labelWidth, double hotkeyWidth)
        {
            if (available >= labelWidth + hotkeyWidth) return CaptureButtonLabel.Full;
            return available >= labelWidth ? CaptureButtonLabel.NoHotkey : CaptureButtonLabel.Short;
        }
    }
}
