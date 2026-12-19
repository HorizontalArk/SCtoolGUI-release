using System.Windows.Media;

namespace SCtoolGui
{
    /// <summary>
    /// オーバーレイの各部を塗るブラシ。オーバーレイ本体・配置モードのつまみ・本体の表示切り替えボタン・
    /// 詳細設定の色見本で共有し、見た目を揃える。
    /// </summary>
    internal static class OverlayBrushes
    {
        /// <summary>背景の濃さ。既定の背景（#C014161C）と同じだけ透かす。</summary>
        private const byte BackAlpha = 0xC0;

        private static readonly Color DefaultBack = Color.FromRgb(0x14, 0x16, 0x1C);
        private static readonly Color DarkGlyph = Color.FromRgb(0x1C, 0x1E, 0x24);
        private static readonly Brush DefaultIcon = CreateDefaultIcon();

        private static Brush CreateDefaultIcon()
        {
            var brush = new LinearGradientBrush(
                Color.FromRgb(0x3D, 0x7B, 0xF0), Color.FromRgb(0x7A, 0x5C, 0xF0),
                new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
            brush.Freeze();
            return brush;
        }

        /// <summary>アイコンの丸。既定は青紫のグラデーション。</summary>
        public static Brush Icon(string? hex)
            => TryColor(hex, out Color c) ? Solid(c) : DefaultIcon;

        /// <summary>アイコンの丸に載せるカメラの記号。明るい色の上では暗くする。</summary>
        public static Brush Glyph(string? iconHex)
            => TryColor(iconHex, out Color c) && IsLight(c) ? Solid(DarkGlyph) : Brushes.White;

        /// <summary>外側の丸（背景）。</summary>
        public static Brush Back(string? hex)
        {
            Color c = BackColor(hex);
            return Solid(Color.FromArgb(BackAlpha, c.R, c.G, c.B));
        }

        /// <summary>詳細設定の色見本に使う、透かさない背景色。</summary>
        public static Brush BackSwatch(string? hex) => Solid(BackColor(hex));

        /// <summary>外側の丸の縁。明るい背景では暗い縁にする。ポインタを乗せたときは濃くする。</summary>
        public static Brush Edge(string? backHex, bool hover)
        {
            byte v = IsLight(BackColor(backHex)) ? (byte)0x00 : (byte)0xFF;
            return Solid(Color.FromArgb(hover ? (byte)0x88 : (byte)0x33, v, v, v));
        }

        private static Color BackColor(string? hex) => TryColor(hex, out Color c) ? c : DefaultBack;

        private static bool IsLight(Color c) => OverlayAppearanceLogic.IsLight(c.R, c.G, c.B);

        private static bool TryColor(string? hex, out Color color)
        {
            bool ok = OverlayAppearanceLogic.TryParse(hex, out byte r, out byte g, out byte b);
            color = Color.FromRgb(r, g, b);
            return ok;
        }

        private static Brush Solid(Color c)
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }
    }
}
