using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace SCtoolGui
{
    /// <summary>
    /// プレビューのポップアウトウィンドウと、画面の隅のオーバーレイ。
    ///
    /// ポップアウト中は本体のプレビュー画像部分（PreviewImageArea）をそのままポップアウトウィンドウへ
    /// 付け替える。画像の差し替え・カット線の表示や操作は本体の既存処理がそのまま効く。
    /// ホットキーは本体ウィンドウに登録しているので、本体は隠さず最小化で扱う（最小化中も撮影できる）。
    /// </summary>
    public partial class MainWindow
    {
        private PreviewPopoutWindow? _popout;
        private OverlayWindow? _appOverlay;

        /// <summary>設定から決めたオーバーレイの位置（タスクバーを避ける前）。</summary>
        private OverlayPlacement _overlayPlacement;

        /// <summary>自動的に隠すタスクバーの出し入れ。オーバーレイを出している間だけ見張る。</summary>
        private AutoHideBarWatcher? _taskbarWatcher;

        /// <summary>詳細設定で編集中（保存前）のオーバーレイ設定。開いている間だけ入る。</summary>
        private OverlaySettingsDraft? _overlayDraft;

        /// <summary>
        /// 本体の表示切り替えボタンでオーバーレイを隠しているか。設定（使う／使わない）とは別の一時的なもので、
        /// 保存しない。起動したときは設定どおりに表示する。
        /// </summary>
        private bool _overlayHiddenByUser;

        /// <summary>最小化する直前の状態。オーバーレイから戻すときに最大化も復元するため。</summary>
        private WindowState _stateBeforeMinimize = WindowState.Normal;

        /// <summary>終了処理中。ポップアウトを閉じても本体のレイアウトを組み替えない（終了するので不要）。</summary>
        private bool _isShuttingDown;

        /// <summary>本体のウィンドウの最小高さ（XAML の MinHeight）。ポップアウト中は高さを詰めるため外す。</summary>
        private const double MainMinHeight = 470;

        private bool IsPreviewPoppedOut => _popout != null;

        private void BtnPopoutPreview_Click(object sender, RoutedEventArgs e) => PopOutPreview();

        private void BtnDockPreview_Click(object sender, RoutedEventArgs e) => _popout?.Close();

        /// <summary>プレビューをポップアウトウィンドウに切り離す。</summary>
        private void PopOutPreview()
        {
            if (_popout != null) { _popout.Activate(); return; }

            // 詰める前の本体サイズを覚えておき、戻したときに元の大きさへ戻す
            SaveWindowSizeForCurrentMode();

            var s = _settingsManager.Current;
            var popout = new PreviewPopoutWindow();
            PlacePopout(popout);

            PreviewCardGrid.Children.Remove(PreviewImageArea);
            PreviewImageArea.Margin = new Thickness(0);
            popout.AttachPreview(PreviewImageArea);

            popout.RefreshRequested += UpdateTempPreview;
            popout.OpenRequested += () => { if (HasLastCapture) OpenImage(_lastCapturedPath); };
            popout.CopyRequested += () => CopyToClipboard(CopyTargetResolver.Parse(_settingsManager.Current.CopySource), isAuto: false);
            popout.CopyTargetRequested += target => CopyToClipboard(target, isAuto: false);
            popout.SpoilerCopyRequested += () => CopyToClipboard(CopyTarget.LastSaved, isAuto: false, asSpoiler: true);
            popout.DeleteRequested += () => DeleteLastCapture(popout);
            popout.CaptureRequested += ExecuteCapture;
            popout.StateChanged += (_, _) => RefreshAppOverlay();
            popout.Closed += Popout_Closed;
            popout.SetCaptureHotkeyText(TxtCaptureHotkey.Text);

            _popout = popout;

            ApplyPreviewOrientation(CurrentPreviewMode);
            popout.Show();
            popout.SetToolbarCollapsed(s.PopoutToolbarCollapsed, adjustHeight: false);

            UpdateActionButtonsState();
            RefreshAppOverlay();
            _settingsManager.Save();
        }

        /// <summary>保存済みの位置・サイズで置く。無い（または画面外になった）ときは本体の右隣に置く。</summary>
        private void PlacePopout(PreviewPopoutWindow popout)
        {
            var s = _settingsManager.Current;
            if (s.PopoutWidth is double w && s.PopoutHeight is double h)
            {
                popout.Width = w;
                popout.Height = h;
            }

            if (s.PopoutLeft is double left && s.PopoutTop is double top && IsOnScreen(left, top, popout.Width))
            {
                popout.Left = left;
                popout.Top = top;
                return;
            }

            // 既定：本体の右上の隣。画面からはみ出す場合は本体の内側右上に重ねる
            double x = this.Left + this.ActualWidth + 8;
            if (x + popout.Width > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth)
                x = this.Left + Math.Max(0, this.ActualWidth - popout.Width - 24);
            popout.Left = x;
            popout.Top = this.Top + 40;
        }

        /// <summary>タイトルバー付近が仮想画面内にあるか（モニター構成が変わって見えなくなるのを防ぐ）。</summary>
        private static bool IsOnScreen(double left, double top, double width)
        {
            double vl = SystemParameters.VirtualScreenLeft, vt = SystemParameters.VirtualScreenTop;
            double vr = vl + SystemParameters.VirtualScreenWidth, vb = vt + SystemParameters.VirtualScreenHeight;
            return left + width - 60 > vl && left + 60 < vr && top >= vt - 10 && top + 30 < vb;
        }

        /// <summary>ポップアウトウィンドウの位置・サイズ・折りたたみ状態を設定に書く。</summary>
        private void SavePopoutBounds(PreviewPopoutWindow popout)
        {
            var s = _settingsManager.Current;
            Rect r = popout.WindowState == WindowState.Normal
                ? new Rect(popout.Left, popout.Top, popout.Width, popout.Height)
                : popout.RestoreBounds;
            if (!r.IsEmpty && r.Width > 0 && r.Height > 0)
            {
                s.PopoutLeft = r.Left; s.PopoutTop = r.Top;
                s.PopoutWidth = r.Width; s.PopoutHeight = r.Height;
            }
            s.PopoutToolbarCollapsed = popout.ToolbarCollapsed;
        }

        /// <summary>ポップアウトウィンドウが閉じられたら、プレビューを本体へ戻し、本体を開く。</summary>
        private void Popout_Closed(object? sender, EventArgs e)
        {
            if (sender is not PreviewPopoutWindow popout) return;

            SavePopoutBounds(popout);
            popout.DetachPreview();
            PreviewImageArea.Margin = new Thickness(0, 0, 0, 8);
            // 見出し行(0)の次に戻す。Grid.Row は付け替えても保持されている
            PreviewCardGrid.Children.Insert(Math.Min(1, PreviewCardGrid.Children.Count), PreviewImageArea);
            _popout = null;

            if (!_isShuttingDown)
            {
                // レイアウトと窓サイズは、最小化を解いてから戻す
                RestoreFromMinimized();
                ApplyPreviewOrientation(CurrentPreviewMode);
                _settingsManager.Save();
                RefreshAppOverlay();
                BringToolToForeground();
            }
        }

        /// <summary>
        /// ポップアウト中の本体レイアウト：操作群 → 「表示中＋戻す」の帯 → ログ を縦に並べ、
        /// プレビュー欄が抜けた分だけ本体の高さ（縦モードなら幅も）を詰める。
        /// </summary>
        private void ApplyPoppedOutLayout(PreviewMode mode)
        {
            RootLayoutGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RootLayoutGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RootLayoutGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RootLayoutGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Grid.SetRow(OperationsPanel, 0); Grid.SetColumn(OperationsPanel, 0);
            Grid.SetRow(PreviewDockedBar, 1); Grid.SetColumn(PreviewDockedBar, 0);
            Grid.SetRow(PreviewCard, 1); Grid.SetColumn(PreviewCard, 0);

            RootLayoutGrid.Children.Add(LogCard);
            Grid.SetRow(LogCard, 2); Grid.SetColumn(LogCard, 0);
            LogCard.Margin = new Thickness(0, 12, 0, 0);

            PreviewCard.Visibility = Visibility.Collapsed;
            PreviewDockedBar.Visibility = Visibility.Visible;

            if (this.WindowState == WindowState.Normal)
            {
                var s = _settingsManager.Current;
                if (mode == PreviewMode.Vertical)
                {
                    // 縦モードはプレビュー列が抜けるので、操作群の幅まで詰める
                    double opWidth = s.VerticalOperationsWidth ?? DefaultOperationsColumnWidth;
                    this.Width = Math.Max(opWidth, OperationsColumnMinWidth) + RootMargin;
                }
                else if (s.HorizontalWindowWidth.HasValue)
                {
                    this.Width = s.HorizontalWindowWidth.Value;
                }
            }

            this.MinHeight = 0;
            this.SizeToContent = SizeToContent.Height;
        }

        /// <summary>ポップアウトしていない通常のレイアウトに戻す前処理（ApplyPreviewOrientation から呼ぶ）。</summary>
        private void ResetPoppedOutLayout()
        {
            PreviewCard.Visibility = Visibility.Visible;
            PreviewDockedBar.Visibility = Visibility.Collapsed;
            this.SizeToContent = SizeToContent.Manual;
            this.MinHeight = MainMinHeight;
        }

        private void MainWindow_StateChanged(object? sender, EventArgs e)
        {
            if (this.WindowState != WindowState.Minimized) _stateBeforeMinimize = this.WindowState;
            RefreshAppOverlay();
        }

        /// <summary>設定と各ウィンドウの状態に合わせて、オーバーレイを出す／隠す。</summary>
        private void RefreshAppOverlay()
        {
            if (_isShuttingDown) return;

            var s = _settingsManager.Current;
            var draft = _overlayDraft;

            // 詳細設定で編集中は、編集中の内容で仮表示する。「最小化したときだけ」でも
            // 本体は開いているので、位置を確かめられるよう表示する（「表示しない」なら隠す）。
            bool show = draft != null
                ? draft.Mode != OverlayMode.Off
                : OverlayLogic.ShouldShow(
                    s.OverlayMode,
                    IsPreviewPoppedOut,
                    this.WindowState == WindowState.Minimized,
                    _popout?.WindowState == WindowState.Minimized,
                    _overlayHiddenByUser);

            if (!show)
            {
                _appOverlay?.Hide();
                _taskbarWatcher?.Watch(null);
                return;
            }

            if (_appOverlay == null)
            {
                _appOverlay = new OverlayWindow();
                _appOverlay.OpenRequested += RestoreFromOverlay;
                _appOverlay.CaptureRequested += CaptureFromOverlay;
                _appOverlay.MenuOpening += UpdateOverlayMenuState;
                _appOverlay.OpenImageRequested += () => { if (HasLastCapture) OpenImage(_lastCapturedPath); };
                _appOverlay.CopyRequested += () => CopyToClipboard(CopyTargetResolver.Parse(_settingsManager.Current.CopySource), isAuto: false);
                _appOverlay.DeleteRequested += () => { if (_appOverlay != null) DeleteLastCapture(_appOverlay); };
                _appOverlay.PositionRequested += SetOverlayPositionFromMenu;
                _appOverlay.PlaceCustomRequested += () => PlaceOverlayCustomFromMenu();
                _appOverlay.PlaceToastRequested += PlaceToastCustomFromMenu;
                _appOverlay.ToastVisibleRequested += shown => SetToastHidden(!shown);
            }
            // 選んだモニターの中で置く。カスタム位置は、縦横比が同じモニターのときだけ使う
            // （違えば右下。保存値は残すので、比が戻れば元の位置に戻る）。
            var placement = draft != null
                ? OverlayPlacementResolver.Resolve(
                    draft.Monitor, draft.Position, draft.CustomX, draft.CustomY, draft.CustomAspect, this)
                : OverlayPlacementResolver.Resolve(
                    s.OverlayMonitor, s.OverlayPosition, s.OverlayCustomX, s.OverlayCustomY, s.OverlayCustomAspect, this);
            _appOverlay.ApplyAppearance(draft?.Appearance ?? OverlayAppearance.From(s));

            _overlayPlacement = placement;
            if (_taskbarWatcher == null)
            {
                _taskbarWatcher = new AutoHideBarWatcher();
                _taskbarWatcher.Moved += PlaceOverlayAvoidingTaskbar;
            }
            _taskbarWatcher.Watch(placement.Monitor);
            PlaceOverlayAvoidingTaskbar();

            if (!_appOverlay.IsVisible) _appOverlay.Show();
            _appOverlay.Reposition();
            OwnWindowHelper.ReassertTopmost(_appOverlay);
        }

        /// <summary>
        /// オーバーレイを設定の位置に置く。自動的に隠すタスクバーが出ていて重なるなら、その分だけ内側へずらす。
        /// タスクバーの出し入れの間、動きの1段ごとに呼ばれるので、オーバーレイもタスクバーに合わせて動く。
        /// </summary>
        private void PlaceOverlayAvoidingTaskbar()
        {
            if (_appOverlay == null) return;

            var p = _overlayPlacement;
            double left = p.CollapsedLeft, top = p.CollapsedTop;
            if (p.Monitor != null && _taskbarWatcher != null)
            {
                foreach (var (edge, area) in _taskbarWatcher.CurrentBars())
                {
                    (left, top) = OverlayLogic.AvoidBar(
                        left, top, OverlayLogic.CollapsedWindowSize, p.Monitor.Bounds, edge, area);
                }
            }
            _appOverlay.SetPlacement(left, top, p.Anchor);
        }

        /// <summary>本体の表示切り替えボタン。設定は変えず、オーバーレイを隠す／表示に戻すだけ。</summary>
        private void BtnOverlayVisible_Changed(object sender, RoutedEventArgs e)
        {
            // コードから状態を合わせただけ（UpdateOverlayToggle）なら何もしない。XAML の初期値でも呼ばれる
            bool hidden = BtnOverlayVisible.IsChecked != true;
            if (hidden == _overlayHiddenByUser) return;

            _overlayHiddenByUser = hidden;
            Log(_overlayHiddenByUser ? LogMessages.OverlayHidden : LogMessages.OverlayShown);
            UpdateOverlayToggle();
            RefreshAppOverlay();
        }

        /// <summary>表示切り替えボタンの有無・状態・色を、設定といまの状態に合わせる。</summary>
        private void UpdateOverlayToggle()
        {
            var s = _settingsManager.Current;
            BtnOverlayVisible.Visibility = OverlayLogic.ShouldShowToggle(s.OverlayMode)
                ? Visibility.Visible : Visibility.Collapsed;
            BtnOverlayVisible.IsChecked = !_overlayHiddenByUser;

            // オーバーレイ本体と同じ色にして、どれを切り替えるボタンか分かるようにする
            OverlayToggleBadge.Background = OverlayBrushes.Icon(s.OverlayIconColor);
            OverlayToggleGlyph.Foreground = OverlayBrushes.Glyph(s.OverlayIconColor);

            string when = s.OverlayMode == OverlayMode.MinimizedOnly ? UiText.Main_MinimizedOnly_Suffix : "";
            BtnOverlayVisible.ToolTip = _overlayHiddenByUser
                ? UiText.Main_OverlayHidden_ToolTip
                : string.Format(UiText.Main_OverlayShown_ToolTip, when);
        }

        /// <summary>オーバーレイの右クリックメニューを開いたとき、項目の有効/無効と位置のチェックを合わせる。</summary>
        private void UpdateOverlayMenuState()
        {
            if (_appOverlay == null) return;
            var s = _settingsManager.Current;
            var placement = OverlayPlacementResolver.Resolve(
                s.OverlayMonitor, s.OverlayPosition, s.OverlayCustomX, s.OverlayCustomY, s.OverlayCustomAspect, this);
            var copySource = CopyTargetResolver.Parse(s.CopySource);
            bool copyEnabled = CopyButtonState.IsMainCopyEnabled(copySource, HasLastCapture, CurrentTarget != null);
            // 詳細設定を開いている間は、そちらの編集と食い違わないよう位置は変えさせない
            _appOverlay.SetMenuState(CurrentTarget != null, HasLastCapture, copyEnabled, CopyDisabledReason(copySource), placement.EffectivePosition, _overlayDraft == null,
                PreviewToastLogic.ShouldShowToggle(s.PreviewToastMode), !_toastHiddenByUser);
        }

        /// <summary>右クリックメニューの「位置」。選んだ瞬間に反映して保存する。</summary>
        private void SetOverlayPositionFromMenu(string position)
        {
            var s = _settingsManager.Current;
            if (position == OverlayPosition.Custom)
            {
                // このモニターで使えるカスタム位置が無ければ、その場で設定してもらう
                var monitor = MonitorService.Find(s.OverlayMonitor, this);
                bool fits = monitor != null && s.OverlayCustomX.HasValue && s.OverlayCustomY.HasValue
                    && s.OverlayCustomAspect.HasValue
                    && OverlayLogic.AspectMatches(s.OverlayCustomAspect.Value, monitor.Bounds.AspectRatio);
                if (!fits) { PlaceOverlayCustomFromMenu(); return; }
            }
            s.OverlayPosition = position;
            _settingsManager.Save();
            RefreshAppOverlay();
        }

        /// <summary>配置モードを開いているか。開いている間もオーバーレイを操作できるので、重ねて開かないために見る。</summary>
        private static bool IsPlacementOpen
            => Application.Current.Windows.OfType<OverlayPlacementWindow>().Any()
                || Application.Current.Windows.OfType<PreviewToastPlacementWindow>().Any();

        /// <summary>
        /// 右クリックメニューの「カスタム位置を設定...」。オーバーレイを出しているモニターを暗くしてドラッグで置き、
        /// 決定したらその場で保存する。
        /// </summary>
        private bool PlaceOverlayCustomFromMenu()
        {
            if (IsPlacementOpen) return false;
            var s = _settingsManager.Current;
            var start = OverlayPlacementResolver.Resolve(
                s.OverlayMonitor, s.OverlayPosition, s.OverlayCustomX, s.OverlayCustomY, s.OverlayCustomAspect, this);
            if (start.Monitor == null) return false;

            // 配置中は本物のオーバーレイを隠し、暗い画面の上のつまみだけを動かす
            _appOverlay?.Hide();
            var placement = new OverlayPlacementWindow(
                start.Monitor, start.CollapsedLeft, start.CollapsedTop, OverlayAppearance.From(s));
            bool ok = placement.ShowDialog() == true;
            if (ok)
            {
                s.OverlayMonitor = start.Monitor.DeviceName;
                s.OverlayPosition = OverlayPosition.Custom;
                s.OverlayCustomX = placement.RatioX;
                s.OverlayCustomY = placement.RatioY;
                s.OverlayCustomAspect = placement.Aspect;
                _settingsManager.Save();
            }
            RefreshAppOverlay();
            return ok;
        }

        /// <summary>エクスプローラーが再起動してタスクバーが作り直されたときに届くメッセージ。</summary>
        private static readonly int TaskbarCreatedMessage = (int)RegisterWindowMessage("TaskbarCreated");

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string name);

        /// <summary>
        /// 解像度の変更・モニターの抜き差し（WM_DISPLAYCHANGE）、タスクバーの設定や大きさの変更
        /// （作業領域の WM_SETTINGCHANGE）、タスクバーの作り直しで、オーバーレイを置き直す。
        /// 縦横比が変わって置いた位置が使えなくなった場合は右下に出す（ダイアログは出さない）。
        /// </summary>
        private IntPtr DisplayChangeHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_DISPLAYCHANGE = 0x007E;
            const int WM_SETTINGCHANGE = 0x001A;
            const int SPI_SETWORKAREA = 0x002F;
            if (msg == WM_DISPLAYCHANGE
                || (msg == WM_SETTINGCHANGE && wParam.ToInt64() == SPI_SETWORKAREA)
                || (msg == TaskbarCreatedMessage && TaskbarCreatedMessage != 0))
            {
                // モニター情報の更新を待ってから置き直す
                Dispatcher.BeginInvoke(new Action(RefreshAppOverlay), System.Windows.Threading.DispatcherPriority.Background);
            }
            return IntPtr.Zero;
        }

        /// <summary>オーバーレイの「開く」。ポップアウト中はポップアウトウィンドウ、そうでなければ本体を戻す。</summary>
        private void RestoreFromOverlay()
        {
            if (OverlayLogic.RestoreTarget(IsPreviewPoppedOut) == OverlayRestoreTarget.Popout && _popout != null)
            {
                if (_popout.WindowState == WindowState.Minimized) _popout.WindowState = WindowState.Normal;
                _popout.Activate();
                return;
            }

            RestoreFromMinimized();
            BringToolToForeground();
        }

        /// <summary>本体が最小化されていれば、最小化する直前の状態（最大化を含む）に戻す。</summary>
        private void RestoreFromMinimized()
        {
            if (this.WindowState == WindowState.Minimized) this.WindowState = _stateBeforeMinimize;
        }

        /// <summary>オーバーレイのダブルクリックで撮影。オーバーレイはアクティブにならないので、ゲームのフォーカスはそのまま。</summary>
        private void CaptureFromOverlay() => ExecuteCapture();

        /// <summary>撮影できたことをオーバーレイで知らせる（表示中のときだけ。ホットキー撮影でも同じ）。</summary>
        private void NotifyCaptureOnOverlay()
        {
            if (_appOverlay != null && _appOverlay.IsVisible)
                _appOverlay.PlaySnap();
        }

        /// <summary>
        /// 対象ウィンドウの前面化や最前面固定のあとに、ポップアウトウィンドウとオーバーレイを
        /// 最前面の一番手前へ置き直す（後から最前面になった対象の下に隠れないようにする）。
        /// </summary>
        private void ReassertOwnTopmost()
        {
            OwnWindowHelper.ReassertTopmost(_popout);
            OwnWindowHelper.ReassertTopmost(_appOverlay);
            _toastPresenter.ReassertTopmost();
        }

        /// <summary>終了時：ポップアウトウィンドウの位置を保存して、補助ウィンドウを閉じる（次回起動時は本体表示）。</summary>
        private void CloseAuxiliaryWindows()
        {
            _isShuttingDown = true;
            if (_popout != null)
            {
                SavePopoutBounds(_popout);
                _popout.Close();
            }
            _taskbarWatcher?.Dispose();
            _taskbarWatcher = null;
            _appOverlay?.Close();
            _appOverlay = null;
            _toastPresenter.CloseAll();
        }
    }
}
