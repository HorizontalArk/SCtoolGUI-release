using System.Windows.Controls;

namespace SCtoolGui
{
    /// <summary>メニュー項目の有効/無効の切り替え。</summary>
    public static class MenuItemExtensions
    {
        /// <summary>
        /// 有効/無効を切り替え、無効のときは押せない理由をツールチップで出す。
        /// ボタンの <see cref="DisabledMask"/> にあたるもの（メニュー項目には板を重ねられない）。
        /// </summary>
        public static void SetEnabled(this MenuItem item, bool enabled, string disabledReason)
        {
            item.IsEnabled = enabled;
            item.ToolTip = enabled ? null : disabledReason;
            ToolTipService.SetShowOnDisabled(item, true);
        }
    }
}
