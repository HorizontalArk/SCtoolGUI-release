using System.Windows.Media;

namespace SCtoolGui
{
    /// <summary>オーバーレイを実際に置く場所（論理ピクセル）。</summary>
    public readonly record struct OverlayPlacement(
        double CollapsedLeft, double CollapsedTop, OverlayAnchor Anchor, MonitorEntry? Monitor, string EffectivePosition);

    /// <summary>
    /// 詳細設定で編集中（保存前）のオーバーレイ設定。変えた瞬間に本体へ渡し、オーバーレイをその場で動かす。
    /// </summary>
    public sealed record OverlaySettingsDraft(
        string Mode, string Monitor, string Position, double? CustomX, double? CustomY, double? CustomAspect,
        OverlayAppearance Appearance);

    /// <summary>
    /// 設定（モニター・位置・カスタム位置）から、オーバーレイを置く場所を決める。
    /// カスタム位置は縦横比が同じモニターでだけ使い、違えば既定の位置（右下）に置く。
    /// </summary>
    public static class OverlayPlacementResolver
    {
        public static OverlayPlacement Resolve(
            string? monitorName, string? position,
            double? customX, double? customY, double? customAspect,
            Visual? dpiSource = null)
        {
            const double size = OverlayLogic.CollapsedWindowSize;
            var monitor = MonitorService.Find(monitorName, dpiSource);
            if (monitor == null)
                return new OverlayPlacement(0, 0, OverlayAnchor.Left, null, OverlayPosition.Default);

            bool hasCustom = customX.HasValue && customY.HasValue && customAspect.HasValue;
            string effective = OverlayLogic.EffectivePosition(
                position, hasCustom, customAspect ?? 0, monitor.Bounds.AspectRatio);

            if (effective == OverlayPosition.Custom)
            {
                var (l, t) = OverlayLogic.PlaceCustom(customX!.Value, customY!.Value, monitor.Bounds, size);
                return new OverlayPlacement(l, t, OverlayLogic.CustomAnchor(customX.Value), monitor, effective);
            }

            var (left, top) = OverlayLogic.PlacePreset(effective, monitor.WorkArea, size);
            return new OverlayPlacement(left, top, OverlayLogic.AnchorOf(effective), monitor, effective);
        }
    }
}
