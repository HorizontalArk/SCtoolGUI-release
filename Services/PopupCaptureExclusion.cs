using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace SCtoolGui
{
    /// <summary>
    /// キャプチャから除外したウィンドウ（ポップアウトウィンドウ・オーバーレイ）が開くメニューとツールチップも、
    /// キャプチャから除外する。これらは持ち主とは別のウィンドウ（Popup）として開くため、持ち主の除外が効かない。
    /// </summary>
    internal static class PopupCaptureExclusion
    {
        /// <summary>アプリ起動時に1回だけ呼ぶ。Popup のウィンドウは開くたびに作り直されるので、開くたびに設定する。</summary>
        public static void Register()
        {
            EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent,
                new RoutedEventHandler((s, _) => Apply((ContextMenu)s, ((ContextMenu)s).PlacementTarget)));

            EventManager.RegisterClassHandler(typeof(ToolTip), ToolTip.OpenedEvent,
                new RoutedEventHandler((s, _) => Apply((ToolTip)s, ((ToolTip)s).PlacementTarget)));

            EventManager.RegisterClassHandler(typeof(ContextMenu), MenuItem.SubmenuOpenedEvent,
                new RoutedEventHandler((s, e) =>
                {
                    if (e.OriginalSource is not MenuItem item) return;
                    var target = ((ContextMenu)s).PlacementTarget;

                    // この時点ではサブメニューの Popup がまだ開いていないため、表示された後に設定する
                    item.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
                    {
                        if (item.Items.OfType<Visual>().FirstOrDefault() is Visual child) Apply(child, target);
                    });
                }), handledEventsToo: true);
        }

        private static void Apply(Visual content, UIElement? placementTarget)
        {
            if (placementTarget == null || Window.GetWindow(placementTarget) is not Window owner) return;
            if (!OwnWindowHelper.IsExcludedFromCapture(owner)) return;

            if (PresentationSource.FromVisual(content) is HwndSource source)
                OwnWindowHelper.ExcludeFromCapture(source.Handle);
        }
    }
}
