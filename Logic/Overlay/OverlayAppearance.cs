using System;
using System.Collections.Generic;
using System.Globalization;

namespace SCtoolGui
{
    /// <summary>オーバーレイの見た目（透明度と色）。色は "#RRGGBB"、空なら既定の色。</summary>
    /// <param name="Transparency">透明度（%）。0 で不透明。</param>
    /// <param name="IconColor">アイコンの丸の色。</param>
    /// <param name="BackColor">外側の丸（背景）の色。</param>
    public sealed record OverlayAppearance(int Transparency, string IconColor, string BackColor)
    {
        public static OverlayAppearance From(AppSettings s)
            => new(s.OverlayTransparency, s.OverlayIconColor, s.OverlayBackColor);
    }

    /// <summary>色の選択肢。Hex が空なら既定の色。</summary>
    public readonly record struct OverlayColorPreset(string Name, string Hex);

    /// <summary>オーバーレイの見た目の計算。WPF に触れずにテストできる純粋ロジック。</summary>
    public static class OverlayAppearanceLogic
    {
        /// <summary>
        /// 透明度の上限（%）。完全に透明だと見失ううえ、透明ウィンドウはアルファ 0 の部分が
        /// クリックを受け取らないため、押せる程度に残す。
        /// </summary>
        public const int MaxTransparency = 90;

        /// <summary>アイコンの丸の色の選択肢。先頭が既定。</summary>
        public static readonly IReadOnlyList<OverlayColorPreset> IconPresets = new OverlayColorPreset[]
        {
            new(UiText.Color_IndigoDefault, ""),
            new(UiText.Color_Blue, "#2F7DE1"),
            new(UiText.Color_LightBlue, "#1FA8C9"),
            new(UiText.Color_Green, "#3C9A3C"),
            new(UiText.Color_Yellow, "#E0B400"),
            new(UiText.Color_Orange, "#E67E22"),
            new(UiText.Color_Red, "#D9453D"),
            new(UiText.Color_Pink, "#E0609B"),
            new(UiText.Color_Purple, "#8E5BD6"),
            new(UiText.Color_White, "#F2F2F2"),
            new(UiText.Color_Gray, "#6B7280"),
            new(UiText.Color_Black, "#1C1E24"),
        };

        /// <summary>背景の色の選択肢。先頭が既定。</summary>
        public static readonly IReadOnlyList<OverlayColorPreset> BackPresets = new OverlayColorPreset[]
        {
            new(UiText.Color_BlackDefault, ""),
            new(UiText.Color_Gray, "#5A606B"),
            new(UiText.Color_White, "#F5F5F5"),
            new(UiText.Color_Navy, "#14264D"),
            new(UiText.Color_DarkGreen, "#12382A"),
            new(UiText.Color_Maroon, "#4A1620"),
        };

        public static int ClampTransparency(int transparency) => Math.Clamp(transparency, 0, MaxTransparency);

        /// <summary>透明度（%）を WPF の不透明度（0〜1）にする。</summary>
        public static double ToOpacity(int transparency) => (100 - ClampTransparency(transparency)) / 100.0;

        /// <summary>"#RRGGBB" を読む。形式が違えば false。</summary>
        public static bool TryParse(string? hex, out byte r, out byte g, out byte b)
        {
            r = g = b = 0;
            if (hex is not { Length: 7 } || hex[0] != '#') return false;
            if (!uint.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint v)) return false;
            r = (byte)(v >> 16);
            g = (byte)(v >> 8);
            b = (byte)v;
            return true;
        }

        public static string ToHex(byte r, byte g, byte b) => $"#{r:X2}{g:X2}{b:X2}";

        /// <summary>設定値を "#RRGGBB"（大文字）に揃える。読めない値は既定（空）にする。</summary>
        public static string Normalize(string? hex)
            => TryParse(hex, out byte r, out byte g, out byte b) ? ToHex(r, g, b) : "";

        /// <summary>
        /// 上に載せる記号や縁を暗い色にすべきか（明るい色の上では白が見えないため）。
        /// 中間の色では白のほうが見慣れて読みやすいので、はっきり明るい色だけを対象にする。
        /// </summary>
        public static bool IsLight(byte r, byte g, byte b)
        {
            static double Linear(byte c)
            {
                double v = c / 255.0;
                return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b) > 0.45;
        }

        /// <summary>選択肢の中の位置。無ければ -1（自由に選んだ色）。</summary>
        public static int IndexOfPreset(IReadOnlyList<OverlayColorPreset> presets, string? hex)
        {
            string normalized = Normalize(hex);
            for (int i = 0; i < presets.Count; i++)
                if (presets[i].Hex == normalized) return i;
            return -1;
        }
    }
}
