using System;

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

        /// <summary>カスタム位置（配置モードで置いた位置）（モニター内の割合で保存する）。</summary>
        public const string Custom = "Custom";

        /// <summary>既定の位置。縦横比が変わって置いた位置が使えないときもここに戻す。</summary>
        public const string Default = BottomRight;
    }

    /// <summary>オーバーレイが広がるときに動かさない側。アイコンがこの側に残るので押す位置が変わらない。</summary>
    public enum OverlayAnchor { Left, Center, Right }

    /// <summary>画面の端。値は Win32 の ABE_* と同じ。</summary>
    public enum ScreenEdge { Left = 0, Top = 1, Right = 2, Bottom = 3 }

    /// <summary>オーバーレイを押したときに戻すウィンドウ。</summary>
    public enum OverlayRestoreTarget { Main, Popout }

    /// <summary>画面上の矩形（論理ピクセル）。</summary>
    public readonly record struct ScreenArea(double Left, double Top, double Width, double Height)
    {
        public double Right => Left + Width;
        public double Bottom => Top + Height;

        /// <summary>縦横比（幅÷高さ）。高さが 0 なら 0。</summary>
        public double AspectRatio => Height > 0 ? Width / Height : 0;
    }

    /// <summary>オーバーレイの表示判定と配置計算。Win32/WPF に触れずにテストできる純粋ロジック。</summary>
    public static class OverlayLogic
    {
        /// <summary>
        /// 折りたたんだ（アイコンだけの）オーバーレイのウィンドウの一辺。
        /// 丸ボタン 42 ＋ 撮影時のリング用の余白 14×2。OverlayWindow.xaml と一致させる。
        /// </summary>
        public const double CollapsedWindowSize = 70;

        /// <summary>
        /// オーバーレイを表示するか。
        /// 「最小化時のみ」では、ふだん使っている側のウィンドウが最小化されたときに出す。
        /// ポップアウト中はポップアウトウィンドウ側、そうでなければ本体側で判定する
        /// （ポップアウト中に本体だけ最小化しても、プレビューは見えているので出さない）。
        /// 本体の表示切り替えボタンで隠している間（<paramref name="hiddenByUser"/>）は、設定に関わらず出さない。
        /// </summary>
        public static bool ShouldShow(string? mode, bool poppedOut, bool mainMinimized, bool popoutMinimized,
            bool hiddenByUser = false)
        {
            if (hiddenByUser) return false;
            if (mode == OverlayMode.Always) return true;
            if (mode != OverlayMode.MinimizedOnly) return false;
            return poppedOut ? popoutMinimized : mainMinimized;
        }

        /// <summary>
        /// 本体に表示切り替えボタンを出すか。オーバーレイを使わない設定では切り替えるものが無いので出さない。
        /// </summary>
        public static bool ShouldShowToggle(string? mode)
            => mode == OverlayMode.Always || mode == OverlayMode.MinimizedOnly;

        /// <summary>オーバーレイを押したときに戻す先。ポップアウト中はポップアウトウィンドウ。</summary>
        public static OverlayRestoreTarget RestoreTarget(bool poppedOut)
            => poppedOut ? OverlayRestoreTarget.Popout : OverlayRestoreTarget.Main;

        /// <summary>
        /// 縦横比が同じとみなせるか。1366×768 と 1920×1080 のような端数の差は同じ 16:9 として扱う。
        /// </summary>
        public static bool AspectMatches(double a, double b)
            => a > 0 && b > 0 && Math.Abs(a - b) / b < 0.01;

        /// <summary>
        /// 実際に使う位置。カスタム位置は、置いたときと縦横比が同じモニターでだけ使い、
        /// 比が違えば既定の位置（右下）にする。保存値自体は書き換えない（比が戻れば元の位置に戻る）。
        /// </summary>
        public static string EffectivePosition(string? position, bool hasCustom, double savedAspect, double monitorAspect)
        {
            if (position == OverlayPosition.Custom)
                return hasCustom && AspectMatches(savedAspect, monitorAspect) ? OverlayPosition.Custom : OverlayPosition.Default;
            return position switch
            {
                OverlayPosition.TopLeft or OverlayPosition.TopCenter or OverlayPosition.TopRight
                    or OverlayPosition.BottomLeft or OverlayPosition.BottomRight => position,
                _ => OverlayPosition.Default,
            };
        }

        /// <summary>プリセット位置で、広がるときに動かさない側。</summary>
        public static OverlayAnchor AnchorOf(string? position) => position switch
        {
            OverlayPosition.TopRight or OverlayPosition.BottomRight => OverlayAnchor.Right,
            OverlayPosition.TopCenter => OverlayAnchor.Center,
            _ => OverlayAnchor.Left,
        };

        /// <summary>カスタム位置で、広がるときに動かさない側。モニターの右半分なら右（左へ広がる）。</summary>
        public static OverlayAnchor CustomAnchor(double ratioX) => ratioX > 0.5 ? OverlayAnchor.Right : OverlayAnchor.Left;

        /// <summary>
        /// プリセット位置での、折りたたみ時のウィンドウの左上。モニターの作業領域（タスクバーを除く）を基準にする。
        /// </summary>
        public static (double left, double top) PlacePreset(string? position, ScreenArea workArea, double size)
        {
            double leftX = workArea.Left;
            double rightX = workArea.Right - size;
            double centerX = workArea.Left + (workArea.Width - size) / 2;
            double topY = workArea.Top;
            double bottomY = workArea.Bottom - size;

            return position switch
            {
                OverlayPosition.TopLeft => (leftX, topY),
                OverlayPosition.TopCenter => (centerX, topY),
                OverlayPosition.TopRight => (rightX, topY),
                OverlayPosition.BottomLeft => (leftX, bottomY),
                _ => (rightX, bottomY), // BottomRight（既定）
            };
        }

        /// <summary>置いた中心点を、モニター全体に対する割合（0〜1）にする。</summary>
        public static (double ratioX, double ratioY) ToRatio(double centerX, double centerY, ScreenArea bounds)
        {
            double rx = bounds.Width > 0 ? (centerX - bounds.Left) / bounds.Width : 0.5;
            double ry = bounds.Height > 0 ? (centerY - bounds.Top) / bounds.Height : 0.5;
            return (Math.Clamp(rx, 0, 1), Math.Clamp(ry, 0, 1));
        }

        /// <summary>
        /// カスタム位置（モニター全体に対する割合）での、折りたたみ時のウィンドウの左上。
        /// 解像度が変わっても同じ見た目の位置になり、モニターからはみ出さないよう内側に収める。
        /// </summary>
        public static (double left, double top) PlaceCustom(double ratioX, double ratioY, ScreenArea bounds, double size)
        {
            double left = bounds.Left + ratioX * bounds.Width - size / 2;
            double top = bounds.Top + ratioY * bounds.Height - size / 2;
            left = Math.Clamp(left, bounds.Left, Math.Max(bounds.Left, bounds.Right - size));
            top = Math.Clamp(top, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - size));
            return (left, top);
        }

        /// <summary>自動的に隠すタスクバーが、隠れている間も画面に残す厚み（2px 程度）。これ以下なら出ていないとみなす。</summary>
        public const double HiddenBarThickness = 4;

        /// <summary>
        /// 自動的に隠すタスクバーが出ている間、重なるオーバーレイを画面の内側へずらす（下端のタスクバーなら上へ）。
        /// 隠れている間や、もともと重ならない位置なら動かさない。
        /// </summary>
        /// <param name="bounds">オーバーレイを出しているモニター。</param>
        /// <param name="bar">タスクバーのいまの場所。隠れている間はほとんどがモニターの外にある。</param>
        public static (double left, double top) AvoidBar(
            double left, double top, double size, ScreenArea bounds, ScreenEdge edge, ScreenArea bar)
        {
            double thickness = edge switch
            {
                ScreenEdge.Left => bar.Right - bounds.Left,
                ScreenEdge.Top => bar.Bottom - bounds.Top,
                ScreenEdge.Right => bounds.Right - bar.Left,
                _ => bounds.Bottom - bar.Top,
            };
            if (thickness <= HiddenBarThickness) return (left, top);

            switch (edge)
            {
                case ScreenEdge.Left: left = Math.Max(left, bar.Right); break;
                case ScreenEdge.Top: top = Math.Max(top, bar.Bottom); break;
                case ScreenEdge.Right: left = Math.Min(left, bar.Left - size); break;
                default: top = Math.Min(top, bar.Top - size); break;
            }
            return (left, top);
        }

        /// <summary>
        /// 広がった（文字や撮影ボタンが出た）ときの左端。動かさない側を基準にするので、アイコンの位置は変わらない。
        /// </summary>
        public static double ExpandedLeft(double collapsedLeft, OverlayAnchor anchor, double width) => anchor switch
        {
            OverlayAnchor.Right => collapsedLeft + CollapsedWindowSize - width,
            OverlayAnchor.Center => collapsedLeft + (CollapsedWindowSize - width) / 2,
            _ => collapsedLeft,
        };

        /// <summary>モニターのデバイス名（\\.\DISPLAY2 など）から番号を取り出す。取れなければ 0。</summary>
        public static int MonitorNumber(string? deviceName)
        {
            if (string.IsNullOrEmpty(deviceName)) return 0;
            int i = deviceName.Length;
            while (i > 0 && char.IsDigit(deviceName[i - 1])) i--;
            return i < deviceName.Length && int.TryParse(deviceName.Substring(i), out int n) ? n : 0;
        }
    }
}
