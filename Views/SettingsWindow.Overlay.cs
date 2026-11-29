using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace SCtoolGui
{
    /// <summary>
    /// 詳細設定のオーバーレイ（モニター・位置・画面上での配置）。
    ///
    /// 流れ：まず出すモニターを選び、その中での位置をプリセットか「画面上で配置」で決める。
    /// 画面上で置いた位置はモニター内の割合と縦横比で持つので、比が同じモニターに変えても同じ位置に出る。
    /// 比が違うモニターに変えたときは位置を右下へ戻し、置き直すかをダイアログで聞く。
    /// 変更は保存ボタンを押すまで設定には書かない。
    /// </summary>
    public partial class SettingsWindow
    {
        /// <summary>
        /// オーバーレイの設定を変えた瞬間に呼ばれる。本体はこれでオーバーレイをその場で動かす
        /// （保存前の仮表示。取り消したら本体側で元の設定に戻す）。
        /// </summary>
        public System.Action<OverlaySettingsDraft>? OverlayDraftChanged;

        private string SelectedOverlayMode => CmbOverlayMode.SelectedIndex switch
        {
            1 => OverlayMode.MinimizedOnly,
            2 => OverlayMode.Always,
            _ => OverlayMode.Off,
        };

        private string SelectedOverlayPosition
        {
            get
            {
                int idx = CmbOverlayPosition.SelectedIndex;
                string position = idx >= 0 && idx < OverlayPositionOrder.Length ? OverlayPositionOrder[idx] : OverlayPosition.Default;
                // 画面上で置いた位置を選んでいても、まだ一度も置いていなければ既定の位置にする
                return position == OverlayPosition.Custom && !HasCustomPlacement ? OverlayPosition.Default : position;
            }
        }

        /// <summary>編集中の内容を本体へ知らせる。hide が true なら一時的に隠す（配置モード中など）。</summary>
        private void NotifyOverlayDraft(bool hide = false)
        {
            if (_suppressOverlayEvents || OverlayDraftChanged == null) return;
            string monitor = (CmbOverlayMonitor.SelectedItem as MonitorEntry)?.DeviceName ?? "";
            OverlayDraftChanged(new OverlaySettingsDraft(
                hide ? OverlayMode.Off : SelectedOverlayMode, monitor, SelectedOverlayPosition,
                _overlayCustomX, _overlayCustomY, _overlayCustomAspect));
        }

        private void CmbOverlayMode_SelectionChanged(object sender, SelectionChangedEventArgs e) => NotifyOverlayDraft();

        private void LoadOverlayPlacement(AppSettings settings)
        {
            _suppressOverlayEvents = true;
            try
            {
                var monitors = MonitorService.GetAll(this);
                CmbOverlayMonitor.ItemsSource = monitors;
                CmbOverlayMonitor.SelectedItem =
                    monitors.FirstOrDefault(m => m.DeviceName == settings.OverlayMonitor)
                    ?? monitors.FirstOrDefault(m => m.IsPrimary)
                    ?? monitors.FirstOrDefault();

                _overlayCustomX = settings.OverlayCustomX;
                _overlayCustomY = settings.OverlayCustomY;
                _overlayCustomAspect = settings.OverlayCustomAspect;

                int idx = System.Array.IndexOf(OverlayPositionOrder, settings.OverlayPosition);
                CmbOverlayPosition.SelectedIndex = idx >= 0 ? idx : DefaultPositionIndex;
                _prevOverlayPositionIndex = CmbOverlayPosition.SelectedIndex;
            }
            finally { _suppressOverlayEvents = false; }
        }

        private void SaveOverlayPlacement()
        {
            if (CmbOverlayMonitor.SelectedItem is MonitorEntry monitor)
                _settings.OverlayMonitor = monitor.DeviceName;

            _settings.OverlayPosition = SelectedOverlayPosition;

            _settings.OverlayCustomX = _overlayCustomX;
            _settings.OverlayCustomY = _overlayCustomY;
            _settings.OverlayCustomAspect = _overlayCustomAspect;
        }

        private bool HasCustomPlacement
            => _overlayCustomX.HasValue && _overlayCustomY.HasValue && _overlayCustomAspect.HasValue;

        /// <summary>画面上で置いた位置を、このモニターでそのまま使えるか（縦横比が同じか）。</summary>
        private bool CustomFits(MonitorEntry monitor)
            => HasCustomPlacement && OverlayLogic.AspectMatches(_overlayCustomAspect!.Value, monitor.Bounds.AspectRatio);

        private void SetPositionIndexSilently(int index)
        {
            _suppressOverlayEvents = true;
            try { CmbOverlayPosition.SelectedIndex = index; }
            finally { _suppressOverlayEvents = false; }
            _prevOverlayPositionIndex = index;
        }

        /// <summary>
        /// モニターを変えたとき。画面上で置いた位置を使っていて縦横比が変わる場合は、
        /// いったん右下へ戻してから、置き直すかを聞く（閉じたら右下のまま）。比が同じならそのまま。
        /// </summary>
        private void CmbOverlayMonitor_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressOverlayEvents) return;
            if (CmbOverlayMonitor.SelectedItem is not MonitorEntry monitor) return;

            bool aspectChanged = CmbOverlayPosition.SelectedIndex == CustomPositionIndex
                && HasCustomPlacement && !CustomFits(monitor);
            if (aspectChanged) SetPositionIndexSilently(DefaultPositionIndex);

            // 切り替えた瞬間にオーバーレイを新しいモニターへ動かす（比が変わったなら右下）
            NotifyOverlayDraft();

            if (aspectChanged)
            {
                var dialog = new OverlayAspectDialog(monitor.DisplayName) { Owner = this };
                if (dialog.ShowDialog() == true) StartOverlayPlacement();
            }
        }

        /// <summary>
        /// 「画面上で置いた位置」を選んだのに、このモニターで使える位置がまだ無ければ、その場で配置モードにする。
        /// 取り消したら元の選択に戻す。
        /// </summary>
        private void CmbOverlayPosition_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressOverlayEvents) return;

            if (CmbOverlayPosition.SelectedIndex == CustomPositionIndex
                && CmbOverlayMonitor.SelectedItem is MonitorEntry monitor
                && !CustomFits(monitor))
            {
                int prev = _prevOverlayPositionIndex;
                if (!StartOverlayPlacement())
                {
                    SetPositionIndexSilently(prev);
                    NotifyOverlayDraft();
                }
                return;
            }
            _prevOverlayPositionIndex = CmbOverlayPosition.SelectedIndex;
            NotifyOverlayDraft();
        }

        private void BtnPlaceOverlay_Click(object sender, RoutedEventArgs e) => StartOverlayPlacement();

        /// <summary>
        /// 配置モード：選んだモニターを暗くし、オーバーレイをドラッグで置く。
        /// 決定したら位置を「画面上で置いた位置」に切り替えて true を返す。
        /// </summary>
        private bool StartOverlayPlacement()
        {
            if (CmbOverlayMonitor.SelectedItem is not MonitorEntry monitor) return false;

            // はじめの位置は、いまの選択（保存前の内容）で出る場所
            int idx = CmbOverlayPosition.SelectedIndex;
            string position = idx >= 0 && idx < OverlayPositionOrder.Length ? OverlayPositionOrder[idx] : OverlayPosition.Default;
            var start = OverlayPlacementResolver.Resolve(
                monitor.DeviceName, position, _overlayCustomX, _overlayCustomY, _overlayCustomAspect, this);

            // 配置中は本物のオーバーレイを隠し、暗い画面の上のつまみだけを動かす
            NotifyOverlayDraft(hide: true);
            var placement = new OverlayPlacementWindow(monitor, start.CollapsedLeft, start.CollapsedTop) { Owner = this };
            bool ok = placement.ShowDialog() == true;

            if (ok)
            {
                _overlayCustomX = placement.RatioX;
                _overlayCustomY = placement.RatioY;
                _overlayCustomAspect = placement.Aspect;
                SetPositionIndexSilently(CustomPositionIndex);
            }
            NotifyOverlayDraft();
            return ok;
        }
    }
}
