namespace SCtoolGui
{
    /// <summary>オーバーレイの表示設定（AppSettings.OverlayMode の値）。</summary>
    public static class OverlayMode
    {
        public const string Off = "Off";
        public const string MinimizedOnly = "MinimizedOnly";
        public const string Always = "Always";
    }

    /// <summary>オーバーレイの表示位置（AppSettings.OverlayPosition の値）。</summary>
    public static class OverlayPosition
    {
        public const string TopLeft = "TopLeft";
        public const string TopCenter = "TopCenter";
        public const string TopRight = "TopRight";
        public const string BottomLeft = "BottomLeft";
        public const string BottomRight = "BottomRight";

        /// <summary>右端に寄せる位置か。右寄せでは左へ広がるように並びを反転する（見切れ防止）。</summary>
        public static bool IsRightAnchored(string? position)
            => position == TopRight || position == BottomRight;
    }

    /// <summary>オーバーレイを押したときに戻すウィンドウ。</summary>
    public enum OverlayRestoreTarget { Main, Popout }

    /// <summary>オーバーレイの表示判定と配置計算。Win32/WPF に触れずにテストできる純粋ロジック。</summary>
    public static class OverlayLogic
    {
        /// <summary>
        /// オーバーレイを表示するか。
        /// 「最小化時のみ」では、ふだん使っている側のウィンドウが最小化されたときに出す。
        /// ポップアウト中はポップアウトウィンドウ側、そうでなければ本体側で判定する
        /// （ポップアウト中に本体だけ最小化しても、プレビューは見えているので出さない）。
        /// </summary>
        public static bool ShouldShow(string? mode, bool poppedOut, bool mainMinimized, bool popoutMinimized)
        {
            if (mode == OverlayMode.Always) return true;
            if (mode != OverlayMode.MinimizedOnly) return false;
            return poppedOut ? popoutMinimized : mainMinimized;
        }

        /// <summary>オーバーレイを押したときに戻す先。ポップアウト中はポップアウトウィンドウ。</summary>
        public static OverlayRestoreTarget RestoreTarget(bool poppedOut)
            => poppedOut ? OverlayRestoreTarget.Popout : OverlayRestoreTarget.Main;

        /// <summary>
        /// 作業領域内でのオーバーレイの左上座標を求める。
        /// 右寄せは右端、上中央は中心を基準にするので、幅が変わっても基準の端は動かない。
        /// </summary>
        public static (double left, double top) Place(
            string? position,
            double areaLeft, double areaTop, double areaWidth, double areaHeight,
            double width, double height, double margin)
        {
            double leftX = areaLeft + margin;
            double rightX = areaLeft + areaWidth - margin - width;
            double centerX = areaLeft + (areaWidth - width) / 2;
            double topY = areaTop + margin;
            double bottomY = areaTop + areaHeight - margin - height;

            return position switch
            {
                OverlayPosition.TopLeft => (leftX, topY),
                OverlayPosition.TopCenter => (centerX, topY),
                OverlayPosition.BottomLeft => (leftX, bottomY),
                OverlayPosition.BottomRight => (rightX, bottomY),
                _ => (rightX, topY), // TopRight（既定）
            };
        }
    }
}
