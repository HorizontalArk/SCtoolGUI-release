using System.Collections.Generic;

namespace SCtoolGui
{
    /// <summary>
    /// ホットキーの仮想キーコードを画面表示用の文字列に変換する純粋ロジック。
    /// キャプチャボタンのキーキャップ表示(MainWindow)と詳細設定のキー選択(SettingsWindow)の
    /// 両方で同じ変換が必要なため、ここに共通化してある。
    /// </summary>
    public static class HotKeyDisplay
    {
        /// <summary>0x70〜0x7B(VK_F1〜VK_F12)なら "F1"〜"F12"、それ以外は文字そのもの。</summary>
        public static string KeyText(uint virtualKey)
            => (virtualKey >= 0x70 && virtualKey <= 0x7B)
                ? $"F{virtualKey - 0x70 + 1}"
                : ((char)virtualKey).ToString();

        /// <summary>キー選択の選択肢（A〜Z、0〜9、F1〜F12）。詳細設定と初回セットアップで共有する。</summary>
        public static IReadOnlyList<string> SelectableKeys { get; } = BuildSelectableKeys();

        private static List<string> BuildSelectableKeys()
        {
            var keys = new List<string>();
            for (char c = 'A'; c <= 'Z'; c++) keys.Add(c.ToString());
            for (char c = '0'; c <= '9'; c++) keys.Add(c.ToString());
            for (int i = 1; i <= 12; i++) keys.Add($"F{i}");
            return keys;
        }

        /// <summary>
        /// <see cref="KeyText"/> の逆。"F1"〜"F12" はファンクションキー、"F" 単体は通常のキーとして扱う。
        /// 空や null は既定の S にする。
        /// </summary>
        public static uint ParseKey(string? text)
        {
            if (string.IsNullOrEmpty(text)) text = "S";
            return (text.Length > 1 && text[0] == 'F' && int.TryParse(text.Substring(1), out int n))
                ? (uint)(0x70 + n - 1)
                : (uint)text[0];
        }

        /// <summary>修飾キーのビット（RegisterHotKey の MOD_*）。</summary>
        public const uint ModAlt = 0x0001, ModCtrl = 0x0002, ModShift = 0x0004;
    }
}
