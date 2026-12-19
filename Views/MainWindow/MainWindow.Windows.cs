using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;

namespace SCtoolGui
{
    public partial class MainWindow
    {
        /// <summary>
        /// 現在選択中のターゲット。未選択なら null。
        /// ウィンドウタイトルではなく実行ファイルパスで識別されるため、
        /// アプリ側でタイトルが変化しても対象を見失わない。
        /// </summary>
        private TargetInfo? CurrentTarget =>
            _settingsManager.Current.Targets
                .FirstOrDefault(t => t.Key == _settingsManager.Current.LastSelectedTargetKey);

        /// <summary>直近にターゲットを捕捉できたウィンドウハンドル。タイトル変更を跨いで追跡するために保持する。</summary>
        private IntPtr _trackedHandle = IntPtr.Zero;

        /// <summary>
        /// 選択中のターゲットに対応する、現在起動中のウィンドウを探す。無ければ null。
        /// ハンドル → exeパス → タイトル の順に照合する（WindowMatcher 参照）。
        /// </summary>
        private WindowItem? FindTargetWindow()
        {
            var target = CurrentTarget;
            if (target == null) return null;

            var windows = WindowManager.GetTargetWindows();
            var result = WindowMatcher.Match(
                target,
                _trackedHandle,
                windows.Cast<IWindowSnapshot>().ToList(),
                WindowManager.IsWindowAlive);

            if (result.Window is not WindowItem found)
            {
                _trackedHandle = IntPtr.Zero;
                return null;
            }

            // 次回以降の照合を安定させるため、捕捉できたハンドルと最新タイトルを記録する
            _trackedHandle = found.Handle;
            target.LastKnownTitle = found.Title;

            if (string.IsNullOrEmpty(target.ExecutablePath) && !string.IsNullOrEmpty(found.ExecutablePath))
            {
                // 旧データや取得失敗分に、exeパスを後から補完する
                target.ExecutablePath = found.ExecutablePath;
            }

            return found;
        }

        private void InitializeWindowList()
        {
            RefreshWindowList();
            _statusTimer.Interval = TimeSpan.FromSeconds(2);
            _statusTimer.Tick += (s, e) => UpdateWindowStatus();
            _statusTimer.Start();

            // 起動時にも、初期選択されているウィンドウの一時プレビューを撮影して表示する
            CaptureTempPreview(verbose: false);
        }

        private void CmbWindows_DropDownOpened(object sender, EventArgs e)
        {
            RefreshWindowList();
            UpdateClearTargetButton();
        }

        /// <summary>
        /// 設定を保存して、管理者として再起動する。確認は呼び出し側で済ませておく。
        /// UAC をキャンセルされたら、通常の権限のまま動き続けて false を返す。
        /// </summary>
        private bool TryRestartAsAdmin()
        {
            _settingsManager.Save();

            // 昇格インスタンスが単一起動ガードを取得できるよう、先に手放す。
            SingleInstance.Release();
            if (ProcessElevation.RelaunchAsAdmin(StartupArgs.KeepTarget))
            {
                Application.Current.Shutdown();
                return true;
            }

            SingleInstance.TryAcquire();
            Log(LogMessages.ElevationRestartCanceled);
            return false;
        }

        /// <summary>管理者かどうかを確かめ終えた対象のウィンドウ。同じ対象で何度も知らせないために持つ。</summary>
        private IntPtr _elevationCheckedHandle = IntPtr.Zero;

        /// <summary>起動時の確認を終えたか。終えるまでは、状態の更新（UpdateWindowStatus）からは知らせない。</summary>
        private bool _startupElevationChecked;

        /// <summary>対象が管理者で動いていて、SCtool は通常の権限か（最前面固定などが効かない組み合わせ）。</summary>
        private static bool NeedsElevationFor(IntPtr handle)
            => !ProcessElevation.IsCurrentProcessElevated() && ProcessElevation.IsWindowProcessElevated(handle);

        /// <param name="noLabel">断るボタンの文言。断ったときにどうなるかを書く。</param>
        private bool AskRestartAsAdminFor(string title, string noLabel)
            => MessageDialog.Confirm(this, UiText.Elevation_Title,
                string.Format(UiText.Elevation_Message, title),
                UiText.Elevation_Restart_Button, noLabel);

        /// <summary>
        /// 起動時：前回から引き継いだ対象が管理者で動いていれば、昇格するか確認する。断られたら対象の指定を外す。
        /// 引き継ぐときは選択変更の処理（CmbWindows_SelectionChanged）を通らないため、ここで確かめる。
        /// </summary>
        private void ConfirmElevationAtStartup()
        {
            if (_isShuttingDown) return;
            _startupElevationChecked = true;

            var window = FindTargetWindow();
            if (window == null) return;
            _elevationCheckedHandle = window.Handle;

            if (!NeedsElevationFor(window.Handle)) return;
            if (AskRestartAsAdminFor(window.Title, UiText.Elevation_ClearTarget_Button) && TryRestartAsAdmin()) return;
            ClearTarget();
        }

        /// <summary>対象の指定を外し、何も選んでいない状態にする。登録名やカット設定などの登録内容は残す。</summary>
        private void ClearTarget()
        {
            string name = LogFormatter.Target(TargetLogName);
            // 対象を外したあとでは解除できないので、掛けた最前面固定を先に解いておく
            if (ChkAlwaysOnTop.IsChecked == true && FindTargetWindow() is WindowItem window)
                WindowManager.SetAlwaysOnTop(window.Handle, false);
            _settingsManager.Current.LastSelectedTargetKey = "";
            _settingsManager.Current.LastSelectedWindow = ""; // 残すと、次の起動時に旧形式からの移行で選び直される
            _trackedHandle = IntPtr.Zero;
            _elevationCheckedHandle = IntPtr.Zero;
            ChkAlwaysOnTop.IsChecked = false;
            ChkCutTab.IsChecked = false;
            SaveAndLog(LogMessages.TargetCleared(name));
            ClearTempPreview();

            RefreshWindowList();
            UpdateCurrentSavePathDisplay();
            UpdateFolderButton();
            UpdateActionButtonsState();
        }

        /// <summary>
        /// 使っている途中で、対象が管理者で起動した（起動し直した）ときに知らせる。
        /// 始めたばかりのゲームなどの操作を遮らないよう、ダイアログではなくログに1回だけ出す。
        /// </summary>
        private void WarnIfTargetBecameElevated(WindowItem window)
        {
            if (!_startupElevationChecked || window.Handle == _elevationCheckedHandle) return;
            _elevationCheckedHandle = window.Handle;
            if (NeedsElevationFor(window.Handle))
                Log(LogLevel.Warning, LogMessages.TargetIsElevated(LogFormatter.Target(TargetLogName)));
        }

        /// <summary>
        /// 管理者権限で動く対象を選んだ時に、昇格するか確認する。
        /// 「はい」で管理者として再起動（この後アプリは終了）、「いいえ」で選択を元の対象に戻す。
        /// 戻り値 true = そのまま通常権限で選択を続行してよい / false = 中断（呼び出し側は return する）。
        /// </summary>
        private bool ConfirmAndElevateForTarget(WindowItem selected, SelectionChangedEventArgs e)
        {
            if (AskRestartAsAdminFor(selected.Title, UiText.Elevation_KeepPrevious_Button))
            {
                // 昇格後にも同じ対象を復元できるよう、先に登録・保存してから再起動する。
                var t = TargetRegistry.GetOrAdd(
                    _settingsManager.Current.Targets, selected.ExecutablePath, selected.Title);
                _settingsManager.Current.LastSelectedTargetKey = t.Key;
                _settingsManager.Current.LastSelectedWindow = selected.Title;

                // 昇格をキャンセルされたら、通常権限のまま選択を続行する
                return !TryRestartAsAdmin();
            }

            // いいえ → 選択を元の対象に戻す（再帰的なイベント発火を避けるため一時的に購読解除）
            CmbWindows.SelectionChanged -= CmbWindows_SelectionChanged;
            try
            {
                CmbWindows.SelectedItem = e.RemovedItems.Count > 0 ? e.RemovedItems[0] : null;
            }
            finally
            {
                CmbWindows.SelectionChanged += CmbWindows_SelectionChanged;
            }
            return false;
        }

        private void CmbWindows_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.RemovedItems.Count > 0 && e.RemovedItems[0] is WindowItem oldItem && oldItem.Handle != IntPtr.Zero)
            {
                WindowManager.SetAlwaysOnTop(oldItem.Handle, false);
            }

            if (CmbWindows.SelectedItem is WindowItem selected) {
                // 管理者権限で動く対象は、非管理者のままだと最前面固定などが効かない。
                // 選択の時点で判定し、昇格するか確認する（撮影自体は非管理者でも可能）。
                if (NeedsElevationFor(selected.Handle))
                {
                    if (!ConfirmAndElevateForTarget(selected, e)) return;
                }
                _elevationCheckedHandle = selected.Handle;

                // タイトルではなく実行ファイルパスでターゲットを登録・特定する
                var target = TargetRegistry.GetOrAdd(
                    _settingsManager.Current.Targets, selected.ExecutablePath, selected.Title);

                _settingsManager.Current.LastSelectedTargetKey = target.Key;
                _settingsManager.Current.LastSelectedWindow = selected.Title; // 旧バージョン互換
                _trackedHandle = selected.Handle;

                SaveAndLog(LogMessages.WindowSwitched(LogFormatter.Target(TargetLogName)));

                ChkAlwaysOnTop.IsChecked = false;

                if (_settingsManager.Current.ResetSettingsOnWindowChange)
                {
                    ChkCutTab.IsChecked = false;
                }
                else if (target.TopCut > 0)
                {
                    ChkCutTab.IsChecked = true;
                    TxtTopCut.Text = target.TopCut.ToString();
                    Log(LogMessages.CutSettingRestored(LogFormatter.Target(TargetLogName), target.TopCut));
                }
                else
                {
                    ChkCutTab.IsChecked = false;
                }

                CaptureTempPreview(verbose: false);

                MaybeAutoSwitchOrientation(target);
            }
            UpdateWindowStatus();
            UpdateActionButtonsState();
        }

        /// <summary>ウィンドウ切替時に、対象画像の向きに応じて自動切替（Off/Prompt/Force）を行う。</summary>
        private void MaybeAutoSwitchOrientation(TargetInfo target)
        {
            if (_lastShownImageOrientation is not PreviewMode imageMode) return;

            var decision = PreviewOrientationLogic.Decide(
                _settingsManager.Current.PreviewAutoSwitch, CurrentPreviewMode, imageMode);

            if (decision == AutoSwitchDecision.None) return;

            if (decision == AutoSwitchDecision.Switch)
            {
                SwitchOrientationTo(imageMode);
                return;
            }

            // Prompt: 対象ごとに1回だけ
            if (_autoSwitchPromptedTargets.Contains(target.Key)) return;
            _autoSwitchPromptedTargets.Add(target.Key);

            string dir = imageMode == PreviewMode.Vertical ? UiText.Orientation_Vertical : UiText.Orientation_Horizontal;
            if (MessageDialog.Confirm(this, UiText.Orientation_Title,
                    string.Format(UiText.Orientation_Message, dir), UiText.Orientation_Switch_Button, UiText.Orientation_Keep_Button))
                SwitchOrientationTo(imageMode);
        }

        /// <summary>指定モードへ切替（手動切替と同じくサイズ保存→適用→設定保存）。</summary>
        private void SwitchOrientationTo(PreviewMode mode)
        {
            if (CurrentPreviewMode == mode) return;
            SaveWindowSizeForCurrentMode();
            _settingsManager.Current.PreviewOrientation =
                mode == PreviewMode.Vertical ? "Vertical" : "Horizontal";
            ApplyPreviewOrientation(mode);
            _settingsManager.Save();
        }

        private void RefreshWindowList()
        {
            CmbWindows.SelectionChanged -= CmbWindows_SelectionChanged;

            try
            {
                var activeWindows = WindowManager.GetTargetWindows();
                var target = CurrentTarget;

                // 選択中ターゲットに対応するウィンドウを、タイトル変更を跨いで特定する
                var matched = target == null
                    ? null
                    : WindowMatcher.Match(
                        target,
                        _trackedHandle,
                        activeWindows.Cast<IWindowSnapshot>().ToList(),
                        WindowManager.IsWindowAlive).Window as WindowItem;

                if (matched != null)
                {
                    _trackedHandle = matched.Handle;
                }
                else if (target != null)
                {
                    // 未起動でも一覧に残し、選択状態を維持できるようにする
                    activeWindows.Insert(0, new WindowItem
                    {
                        Title = target.DisplayName,
                        Handle = IntPtr.Zero,
                        ExecutablePath = target.ExecutablePath,
                        Icon = ProcessIconCache.Get(target.ExecutablePath, IntPtr.Zero),
                    });
                    matched = activeWindows[0];
                    _trackedHandle = IntPtr.Zero;
                }

                CmbWindows.ItemsSource = activeWindows;
                // 対象が無ければ何も選ばない。先頭を選んだように見せると、選んでいないウィンドウを撮ってしまう
                CmbWindows.SelectedItem = matched;

                UpdateWindowStatus();
            }
            finally 
            { 
                CmbWindows.SelectionChanged += CmbWindows_SelectionChanged;
            }
        }

        private void UpdateWindowStatus()
        {
            var target = CurrentTarget;
            if (target == null) {
                TxtWindowStatus.Text = UiText.Main_Status_NoTarget;
                TxtWindowStatus.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
                UpdateCurrentSavePathDisplay();
                return;
            }

            var targetWindow = FindTargetWindow();
            // 状態表示には「選んだウィンドウ名(タイトル)」を出す。
            // 保存フォルダ名に使う DisplayName(登録名=exe名) とは別物なので分ける。
            string name = !string.IsNullOrEmpty(target.LastKnownTitle) ? target.LastKnownTitle : target.DisplayName;

            if (targetWindow != null) {
                WarnIfTargetBecameElevated(targetWindow);

                if (CmbWindows.SelectedItem is WindowItem selected)
                {
                    selected.Handle = targetWindow.Handle;
                    // プルダウンを開き直さなくても、選択中項目のウィンドウ名を最新へ追随させる
                    // （WindowItem.Title の変更通知でバインディングが自動更新される）。
                    RefreshSelectedWindowTitle(selected, targetWindow.Title);
                }

                if (WindowManager.IsWindowMinimized(targetWindow.Handle)) {
                    TxtWindowStatus.Text = string.Format(UiText.Main_Status_Minimized, name);
                    TxtWindowStatus.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorCautionBrush");
                } else {
                    TxtWindowStatus.Text = string.Format(UiText.Main_Status_Running, name);
                    TxtWindowStatus.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorSuccessBrush");

                    if (ChkAlwaysOnTop.IsChecked == true)
                    {
                        WindowManager.SetAlwaysOnTop(targetWindow.Handle, true);
                    }
                }
            } else {
                if (CmbWindows.SelectedItem is WindowItem selected)
                {
                    selected.Handle = IntPtr.Zero;
                }
                TxtWindowStatus.Text = string.Format(UiText.Main_Status_NotRunning, name);
                TxtWindowStatus.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorCriticalBrush");

                if (ChkAlwaysOnTop.IsChecked == true)
                {
                    ChkAlwaysOnTop.IsChecked = false;
                    Log(LogMessages.TopmostReleased(LogFormatter.Target(TargetLogName)));
                }
            }

            UpdateCurrentSavePathDisplay();
        }

        private void ChkAlwaysOnTop_Click(object sender, RoutedEventArgs e)
        {
            string targetName = LogFormatter.Target(TargetLogName);

            if (ChkAlwaysOnTop.IsChecked == true)
            {
                var targetWindow = FindTargetWindow();

                if (targetWindow == null)
                {
                    Log(LogLevel.Warning, LogMessages.TopmostCanceledNotRunning(targetName));
                    ChkAlwaysOnTop.IsChecked = false;
                    return;
                }

                if (WindowManager.IsWindowMinimized(targetWindow.Handle))
                {
                    Log(LogLevel.Warning, LogMessages.TopmostCanceledMinimized(targetName));
                    ChkAlwaysOnTop.IsChecked = false;
                    return;
                }

                if (CmbWindows.SelectedItem is WindowItem selected)
                {
                    selected.Handle = targetWindow.Handle;
                }

                bool success = WindowManager.SetAlwaysOnTop(targetWindow.Handle, true);

                if (success)
                {
                    Log(LogMessages.TopmostSet(targetName));
                    // 対象が最前面になると、ポップアウトウィンドウ・オーバーレイより手前に来るので置き直す
                    ReassertOwnTopmost();
                }
                else
                {
                    int errorCode = Marshal.GetLastWin32Error();
                    Log(LogLevel.Warning, LogMessages.TopmostBlocked(targetName, errorCode));
                    ChkAlwaysOnTop.IsChecked = false;
                }
            }
            else
            {
                IntPtr handleToUnset = FindTargetWindow()?.Handle ?? IntPtr.Zero;

                if (handleToUnset != IntPtr.Zero)
                {
                    WindowManager.SetAlwaysOnTop(handleToUnset, false);
                }
                Log(LogMessages.TopmostReleased(targetName));
            }
        }

        private void UpdateCurrentSavePathDisplay()
        {
            string baseDir = _settingsManager.Current.SaveDirectory;

            string folderName = CurrentFolderName;

            string dirPath = baseDir;
            if (_settingsManager.Current.SaveInWindowNameFolder)
            {
                // フォルダ名は登録名を使うため、アプリ側でタイトルが変わっても保存先フォルダは一定に保たれる
                dirPath = System.IO.Path.Combine(baseDir, folderName);
            }

            // ファイル名まで含めて見せる。可変なのは時刻部分だけなので、そこはプレースホルダで示す。
            string fileBase = ResolveCurrentFileBase(folderName);
            string fileName = CaptureFileName.Build(fileBase, CaptureFileName.TimePlaceholder, _settingsManager.Current.SaveFormat, _settingsManager.Current.FileNameOrder);
            string displayPath = System.IO.Path.Combine(dirPath, fileName);

            if (TxtCurrentSavePath != null)
            {
                TxtCurrentSavePath.Text = string.Format(UiText.Main_SavePath_WithPath, displayPath);
            }
        }

        private void BtnRenameTarget_Click(object sender, RoutedEventArgs e)
        {
            var target = CurrentTarget;
            if (target == null)
            {
                Log(LogLevel.Warning, LogMessages.NoTargetSelected);
                return;
            }

            string defaultName = TargetInfo.DeriveDisplayName(target.ExecutablePath, target.LastKnownTitle);
            var dialog = new RenameWindow(target.DisplayName, defaultName, CurrentWindowTitle) { Owner = this };

            if (dialog.ShowDialog() != true) return;

            string oldName = target.DisplayName;
            if (dialog.ResultName == oldName) return;
            string newName = dialog.ResultName;

            // アプリごとフォルダ分けが有効なら、旧名フォルダを新名へ移せるか判定する
            var plan = FolderRenamePlanner.Plan(
                _settingsManager.Current.SaveDirectory, oldName, newName,
                _settingsManager.Current.SaveInWindowNameFolder,
                System.IO.Directory.Exists);

            if (plan.Action == FolderRenameAction.Move)
            {
                if (MessageDialog.Confirm(this, UiText.MoveFolder_Title,
                        string.Format(UiText.MoveFolder_Message, oldName, newName),
                        UiText.MoveFolder_Move_Button, UiText.MoveFolder_Keep_Button))
                {
                    try
                    {
                        System.IO.Directory.Move(plan.OldPath!, plan.NewPath!);
                        Log(LogMessages.FolderMoved(LogFormatter.Target(oldName), LogFormatter.Target(newName)));
                    }
                    catch (Exception ex)
                    {
                        Log(LogLevel.Warning, LogMessages.FolderMoveFailed(ex.Message));
                    }
                }
            }
            else if (plan.Action == FolderRenameAction.ConflictSkip)
            {
                Log(LogLevel.Warning, LogMessages.FolderMoveSkippedConflict(LogFormatter.Target(newName)));
            }

            // フォルダを移動したときだけ、最後に保存した画像（開く・コピー・削除の対象）を移動先に付け替える
            _lastCapturedPath = FolderRenamePlanner.LocateAfterRename(_lastCapturedPath, plan, System.IO.File.Exists);
            UpdateActionButtonsState();
            UpdateToolTips();

            target.DisplayName = newName;
            SaveAndLog(LogMessages.TargetRenamed(LogFormatter.Target(oldName), LogFormatter.Target(target.DisplayName)));

            UpdateCurrentSavePathDisplay();
            UpdateWindowStatus();
        }

        /// <summary>
        /// 選択中ターゲットの保存フォルダ名。表示名を元にするため、
        /// アプリのタイトルが変化しても同じフォルダに保存され続ける。
        /// </summary>
        private string CurrentFolderName
        {
            get
            {
                string name = CurrentTarget?.DisplayName ?? "";
                return string.IsNullOrEmpty(name) ? UiText.Main_TargetName_Placeholder : FileNameUtil.ToSafeName(name);
            }
        }

        /// <summary>
        /// 選択中の一覧項目のウィンドウ名を、実ウィンドウの最新タイトルへ更新する。
        /// 変化があった時だけ ComboBox を再描画する（毎周期の Refresh を避けるため）。
        /// Items.Refresh は選択変更を再発火しうるので、その間だけ購読を外す。
        /// </summary>
        private void RefreshSelectedWindowTitle(WindowItem selected, string latestTitle)
        {
            if (string.IsNullOrEmpty(latestTitle) || selected.Title == latestTitle) return;

            // WindowItem.Title は INotifyPropertyChanged 対応なので、代入するだけで
            // ドロップダウン内・選択ボックス（閉じた状態の表示）の両方が追随する。
            selected.Title = latestTitle;
        }

        /// <summary>
        /// 現在の設定・対象から、スクショのファイル名ベース（時刻・拡張子を除く部分）を決める。
        /// 撮影本体と保存先プレビューで共有し、両者を必ず一致させる。
        /// ウィンドウ名採用時は最新の実タイトル(LastKnownTitle)を使う。空ならフォルダ名(登録名)にフォールバック。
        /// </summary>
        private string ResolveCurrentFileBase(string folderName)
            => FileBaseNameResolver.Resolve(
                _settingsManager.Current.UseWindowTitleForFileName,
                CurrentTarget?.LastKnownTitle ?? "",
                folderName);

        /// <summary>
        /// ログ表示に使う対象ウィンドウ名。状態表示（「〜は起動中です」）と同じく実タイトル
        /// (LastKnownTitle) を基準にし、アプリ全体で表記を揃える。未取得なら登録名にフォールバック。
        /// </summary>
        private string TargetLogName
        {
            get
            {
                var t = CurrentTarget;
                if (t == null) return "";
                return !string.IsNullOrEmpty(t.LastKnownTitle) ? t.LastKnownTitle : t.DisplayName;
            }
        }
    }
}