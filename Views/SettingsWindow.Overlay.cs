using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace SCtoolGui
{
    /// <summary>
    /// 詳細設定のオーバーレイ（モニター・位置・画面上での配置・見た目）。
    ///
    /// 流れ：まず出すモニターを選び、その中での位置をプリセットか「カスタム位置を設定」で決める。
    /// カスタム位置はモニター内の割合と縦横比で持つので、比が同じモニターに変えても同じ位置に出る。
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
                // カスタム位置を選んでいても、まだ一度も置いていなければ既定の位置にする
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
                _overlayCustomX, _overlayCustomY, _overlayCustomAspect, SelectedOverlayAppearance));
        }

        // ---- 見た目（透明度・色） ----

        private OverlayColorField _overlayIconColor = null!;
        private OverlayColorField _overlayBackColor = null!;

        private OverlayAppearance SelectedOverlayAppearance => new(
            OverlayAppearanceLogic.ClampTransparency((int)System.Math.Round(SldOverlayTransparency.Value)),
            _overlayIconColor.Hex, _overlayBackColor.Hex);

        private void LoadOverlayAppearance(AppSettings settings)
        {
            // 色選択ダイアログで最初に選んでおく色は、既定の色に近いもの
            _overlayIconColor = new OverlayColorField(this, CmbOverlayIconColor, BtnOverlayIconColor,
                OverlayAppearanceLogic.IconPresets, OverlayBrushes.Icon, "#5C6CF0");
            _overlayBackColor = new OverlayColorField(this, CmbOverlayBackColor, BtnOverlayBackColor,
                OverlayAppearanceLogic.BackPresets, OverlayBrushes.BackSwatch, "#14161C");

            _suppressOverlayEvents = true;
            try
            {
                SldOverlayTransparency.Maximum = OverlayAppearanceLogic.MaxTransparency;
                SldOverlayTransparency.Value = OverlayAppearanceLogic.ClampTransparency(settings.OverlayTransparency);
                _overlayIconColor.Load(settings.OverlayIconColor);
                _overlayBackColor.Load(settings.OverlayBackColor);
            }
            finally { _suppressOverlayEvents = false; }

            _overlayIconColor.Changed += () => NotifyOverlayDraft();
            _overlayBackColor.Changed += () => NotifyOverlayDraft();
        }

        private void SaveOverlayAppearance()
        {
            var a = SelectedOverlayAppearance;
            _settings.OverlayTransparency = a.Transparency;
            _settings.OverlayIconColor = a.IconColor;
            _settings.OverlayBackColor = a.BackColor;
        }

        private void SldOverlayTransparency_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => NotifyOverlayDraft();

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

        /// <summary>カスタム位置を、このモニターでそのまま使えるか（縦横比が同じか）。</summary>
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
        /// モニターを変えたとき。カスタム位置を使っていて縦横比が変わる場合は、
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
        /// 「カスタム位置」を選んだのに、このモニターで使える位置がまだ無ければ、その場で配置モードにする。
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
        /// 配置モードで決定したときに呼ばれる。本体はこれで設定ファイルに保存する。
        /// </summary>
        public System.Action? OverlayPlacementCommitted;

        /// <summary>
        /// 配置モード：選んだモニターを暗くし、オーバーレイをドラッグで置く。
        /// 決定したら位置を「カスタム」に切り替えて true を返す。
        ///
        /// 配置モードはそれ自体に決定／取り消しがあるので、決定した位置は詳細設定の保存を待たずに
        /// その場で保存する（詳細設定をキャンセルしても残る）。カスタム位置はモニターに対する割合なので、
        /// 置いたモニターも一緒に保存する。表示モードなど他の項目は保存ボタンまで確定しない。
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
            var placement = new OverlayPlacementWindow(
                monitor, start.CollapsedLeft, start.CollapsedTop, SelectedOverlayAppearance) { Owner = this };
            bool ok = placement.ShowDialog() == true;

            if (ok)
            {
                _overlayCustomX = placement.RatioX;
                _overlayCustomY = placement.RatioY;
                _overlayCustomAspect = placement.Aspect;
                SetPositionIndexSilently(CustomPositionIndex);

                // その場で保存する
                _settings.OverlayMonitor = monitor.DeviceName;
                _settings.OverlayPosition = OverlayPosition.Custom;
                _settings.OverlayCustomX = _overlayCustomX;
                _settings.OverlayCustomY = _overlayCustomY;
                _settings.OverlayCustomAspect = _overlayCustomAspect;
                OverlayPlacementCommitted?.Invoke();
            }
            NotifyOverlayDraft();
            return ok;
        }
    }
}
