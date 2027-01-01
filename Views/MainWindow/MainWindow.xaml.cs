using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using Velopack;

namespace SCtoolGui
{
    public partial class MainWindow : Window
    {
        private SettingsManager _settingsManager = new SettingsManager();
        private DispatcherTimer _statusTimer = new DispatcherTimer();
        // 設定(IncludePrereleases)を反映して生成するため、コンストラクタで設定読込後に初期化する。
        private AppUpdateService _updateService = null!;
        private UpdateInfo? _pendingUpdate;

        /// <summary>アップデート適用中（DL〜再起動待ち）。この間は撮影など主要操作を抑止する。</summary>
        private bool _isUpdating;

        /// <summary>終了処理のうち一回限りの破棄を二重実行しないためのガード。</summary>
        private bool _cleanupDone;

        /// <summary>Prompt を既に出した対象キー（対象ごと1回まで誘導するため）。</summary>
        private readonly System.Collections.Generic.HashSet<string> _autoSwitchPromptedTargets = new();

        public MainWindow()
        {
            InitializeComponent();
            _toastPresenter.Clicked += OnToastClicked;
            // 開発版は「SCtool (開発版)」にして、リリース版と見分けられるようにする。
            this.Title = AppIdentity.MainWindowTitle;
            StateChanged += MainWindow_StateChanged;
            _settingsManager.Load();
            if (_settingsManager.LoadFailed)
            {
                Log(LogLevel.Warning, _settingsManager.BackupPath is string backup
                    ? LogMessages.SettingsLoadFailed(backup)
                    : LogMessages.SettingsLoadFailedNoBackup);
            }
            SpoilerCopy.DeleteOld(AppIdentity.SpoilerCopyFolder, DateTime.UtcNow,
                ex => Log(LogLevel.Warning, LogMessages.SpoilerCopyDeleteFailed(ex.Message)));
            if (StartupArgs.ShouldClearTarget(_settingsManager.Current.ClearTargetOnStartup, Environment.GetCommandLineArgs()))
            {
                _settingsManager.Current.LastSelectedTargetKey = "";
                _settingsManager.Current.LastSelectedWindow = "";
            }
            // prerelease 取り込み設定を反映して更新サービスを生成する（開発者モード用）。
            _updateService = new AppUpdateService(_settingsManager.Current.IncludePrereleases);
            ThemeManager.Apply(_settingsManager.Current.Theme);
            ApplyWindowIcon();

            // 更新再起動で Velopack が .lnk を作り直すと、ユーザー設定アイコンが既定(app.ico)へ
            // 戻ってしまう。従来は詳細設定を保存し直すまで復活しなかったため、起動時に
            // （インストール版かつアイコン設定済みなら）.lnk のアイコンを毎回再適用して自動復活させる。
            // 反映は SHChangeNotify 後、次回起動/サインインで確実化する（Windows の仕様）。
            if (_updateService.IsInstalled && !string.IsNullOrEmpty(_settingsManager.Current.IconPath))
            {
                ApplyIconToShortcuts();
            }

            if (_settingsManager.Current.WindowLeft.HasValue && _settingsManager.Current.WindowTop.HasValue)
            {
                this.WindowStartupLocation = WindowStartupLocation.Manual;
                this.Left = _settingsManager.Current.WindowLeft.Value;
                this.Top = _settingsManager.Current.WindowTop.Value;
            }

            // 最大化状態で終了していた場合は、元の位置（上で設定した Left/Top）を保ったまま最大化で復元する。
            if (_settingsManager.Current.WindowMaximized)
            {
                this.WindowState = WindowState.Maximized;
            }

            this.Topmost = _settingsManager.Current.AppTopmost;

            ApplyPreviewOrientation(CurrentPreviewMode);

            InitializeWindowList();
            InitializeCaptureAndHotKey();

            // 起動直後（プレビュー未表示）でも、既定対象がプレビュー系ならコピー本体を有効にするなど、
            // ボタンの有効/無効と ToolTip を実際の可否に合わせておく。
            UpdateActionButtonsState();
            UpdateToolTips();
            UpdateFolderButton();
            UpdateOverlayToggle();
            UpdateToastToggle();

            CheckUpdates();

            // 表示完了後に、初回セットアップウィザードと起動時前面復帰を順に行う。
            Loaded += OnMainWindowLoaded;
        }

        /// <summary>
        /// メイン表示後の初期処理。初回セットアップウィザードを（必要なら）メインの前面に
        /// モーダル表示し、その後に起動時前面復帰を行う。
        ///
        /// ウィザードを出す場合は、前面復帰（<see cref="BringToolToForeground"/>）を行わない。
        /// 前面復帰はメインを前面へ持ち上げるため、モーダル中に走るとウィザードが背面へ回ってしまう。
        /// ウィザード終了時点でメインは前面に戻っているため、その場合の前面復帰は不要でもある。
        /// </summary>
        private void OnMainWindowLoaded(object sender, RoutedEventArgs e)
        {
            Loaded -= OnMainWindowLoaded; // 一度きり

            bool wizardShown = ShowSetupWizardIfNeeded();

            if (!wizardShown)
            {
                // 起動時プレビュー撮影で対象ウィンドウを前面化した結果 SCtool が背面へ回ることがあるため、
                // 表示完了後に一度だけツールを前面へ戻す（HWND 確定後でないと効かないためここで行う）。
                Dispatcher.BeginInvoke(new Action(BringToolToForeground),
                    System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }

            // 起動時は常にプレビューを本体に表示する（ポップアウトは押したときだけ）。
            // オーバーレイは「常に表示」設定なら起動直後から出す。
            RefreshAppOverlay();

            // 上の前面復帰のあとに出す（先に出すと、確認ダイアログの表示中に前面復帰が走ってしまう）
            Dispatcher.BeginInvoke(new Action(ConfirmElevationAtStartup),
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        /// <summary>
        /// 済ませた版が古く、かつインストール版のときだけ、初回セットアップウィザードをメインの前面に
        /// モーダル表示する（済ませた人には増えた区画だけ）。完了時は（メイン自身の設定に）保存して反映し、
        /// ショートカット区画を見せた場合は選択に従ってショートカットを作成する。
        /// 表示したら true。設定は MainWindow 自身の <see cref="_settingsManager"/> を使うため、
        /// 保存内容はこの起動セッションのメインにも即反映される。
        /// </summary>
        private bool ShowSetupWizardIfNeeded()
        {
            try
            {
                bool isInstalled = _updateService.IsInstalled;
                var s = _settingsManager.Current;
                if (!SetupWizardPlan.ShouldShow(s.SetupVersion, isInstalled))
                    return false;

                var wizard = new SetupWizardWindow(s, s.SetupVersion)
                {
                    Owner = this,
                };

                if (wizard.ShowDialog() == true)
                {
                    PreviewMode oldMode = CurrentPreviewMode;
                    string oldOverlayMode = s.OverlayMode;
                    string oldToastMode = s.PreviewToastMode;

                    wizard.ApplyTo(s);
                    s.SetupVersion = SetupWizardPlan.CurrentVersion;
                    s.SetupCompleted = true; // 古い版に戻したときに再表示しないため
                    _settingsManager.Save();

                    // 詳細設定を保存したときと同じく、変更が UI に効く箇所へ反映する。
                    ThemeManager.Apply(s.Theme);
                    RegisterHotKey();
                    UpdateButtonText();
                    UpdateCurrentSavePathDisplay();
                    UpdateFolderButton();
                    if (s.OverlayMode != oldOverlayMode) _overlayHiddenByUser = false;
                    UpdateOverlayToggle();
                    if (s.PreviewToastMode != oldToastMode) _toastHiddenByUser = false;
                    UpdateToastToggle();

                    // 向きの切替はサイズ保存を伴うため、いったん元の向きに戻してから切替処理に任せる。
                    PreviewMode newMode = CurrentPreviewMode;
                    if (newMode != oldMode)
                    {
                        s.PreviewOrientation = oldMode == PreviewMode.Vertical ? "Vertical" : "Horizontal";
                        SwitchOrientationTo(newMode);
                    }

                    if (wizard.ShowsShortcuts)
                    {
                        var choice = ShortcutLocationResolver.Resolve(
                            wizard.CreateDesktopShortcut, wizard.CreateStartMenuShortcut);
                        ShortcutInstaller.Create(choice, isInstalled);

                        // ShortcutInstaller は exe 埋め込みアイコンで .lnk を作るため、既にユーザー
                        // アイコンが設定済みなら、今作った .lnk にもそれを反映しておく（未設定なら何もしない）。
                        ApplyIconToShortcuts();
                    }
                }
                // キャンセル/閉じるは SetupVersion を上げない（次回再表示）
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// 終了時のクリーンアップ。ウィンドウ状態・設定の保存（冪等）と、
        /// 対象ウィンドウの最前面固定解除、HotKey 破棄（一回限り）を行う。
        /// 通常終了（OnClosed）と更新再起動の直前の両方から呼ぶ。
        /// Velopack の再起動は WPF の終了フローを経由しないため、更新前に明示的に呼ぶ必要がある。
        /// </summary>
        private void PerformShutdownCleanup()
        {
            // 位置・サイズ保存は冪等なので毎回行う。
            // 最大化中は RestoreBounds（元の位置）を保存し、次回は最大化で復元する。
            bool isMaximized = this.WindowState == WindowState.Maximized;
            var placement = WindowPlacementLogic.Resolve(
                isMaximized,
                this.Left, this.Top,
                this.RestoreBounds.Left, this.RestoreBounds.Top);
            _settingsManager.Current.WindowLeft = placement.left;
            _settingsManager.Current.WindowTop = placement.top;
            _settingsManager.Current.WindowMaximized = placement.maximized;

            SaveWindowSizeForCurrentMode();

            // ポップアウトウィンドウとオーバーレイを閉じる（ポップアウトウィンドウの位置・サイズは次回のため保存する）
            CloseAuxiliaryWindows();

            try
            {
                // 終了時に、対象ウィンドウへ掛けた最前面固定を解除しておく
                var targetWindow = FindTargetWindow();
                if (targetWindow != null && targetWindow.Handle != IntPtr.Zero)
                {
                    WindowManager.SetAlwaysOnTop(targetWindow.Handle, false);
                }
            }
            catch { /* 対象が先に終了していることがある。解除できなくても終了処理を続ける */ }

            _settingsManager.Save();

            // HotKey 破棄は一回限り。二重実行を避ける。
            if (!_cleanupDone)
            {
                _hotKeyManager?.Dispose();
                _cleanupDone = true;
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            PerformShutdownCleanup();
            base.OnClosed(e);
        }

        /// <summary>
        /// 撮影のため対象を前面化した後、ツール自身を前面へ戻す。
        /// SetForegroundWindow のフォアグラウンドロック回避手法は ForegroundWindowHelper に
        /// 共通化してある(ScreenCapture の対象ウィンドウ前面化と同じ手法)。
        ///
        /// なお対象が管理者権限ウィンドウで SCtool が非管理者の場合、UIPI により
        /// AttachThreadInput/SetForegroundWindow はブロックされる。ただし管理者対象の選択時は
        /// CmbWindows_SelectionChanged で昇格を促しており（承諾すれば両者管理者になり成立）、
        /// 昇格を断った場合は catch で握りつぶし、前面復帰しないだけに留める（クラッシュしない）。
        /// </summary>
        private void BringToolToForeground()
        {
            try
            {
                // 最小化中は前面に戻さない（最小化したまま撮影を続けられるようにする）
                if (this.WindowState == WindowState.Minimized) return;

                var self = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                if (self == IntPtr.Zero) { Activate(); return; }

                ForegroundWindowHelper.TryForegroundOnce(self);
                Activate();
            }
            catch { /* 前面に戻せなくても撮影には影響しない（上の説明のとおり、昇格を断った場合など） */ }
        }

        /// <summary>情報ログ（プレフィックスなし）を出す。</summary>
        private void Log(string msg)
        {
            TxtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\r\n");
            TxtLog.ScrollToEnd();
        }

        /// <summary>重大度付きでログを出す。プレフィックスは LogFormatter に一元化。</summary>
        private void Log(LogLevel level, string msg) => Log(LogFormatter.Format(level, msg));

        /// <summary>設定を保存し、成功時に情報ログを出す（メッセージ省略時は無出力）。</summary>
        private void SaveAndLog(string? logMessage = null)
        {
            if (_settingsManager.Save()) {
                if (logMessage != null) Log(logMessage);
            } else {
                Log(LogLevel.Error, LogMessages.SettingsSaveFailed);
            }
        }

        /// <summary>設定を保存し、成功時に重大度付きログを出す。</summary>
        private void SaveAndLog(LogLevel level, string logMessage)
        {
            if (_settingsManager.Save()) {
                Log(level, logMessage);
            } else {
                Log(LogLevel.Error, LogMessages.SettingsSaveFailed);
            }
        }

        /// <summary>設定のアイコン画像パスを Window.Icon に反映する。空/不正なら埋め込み既定に戻す。</summary>
        private void ApplyWindowIcon()
        {
            string path = _settingsManager.Current.IconPath;
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    this.Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri(path));
                else
                    this.Icon = null; // 埋め込み既定に戻す
            }
            catch { this.Icon = null; }
        }

        /// <summary>
        /// 設定のアイコンをショートカット(.lnk)群へ反映する。タスクバー等の表示は .lnk の
        /// IconLocation が支配するため、ウィンドウの <see cref="ApplyWindowIcon"/> とは別に行う。
        /// IconPath が空なら既定(app.ico)へ戻す。変換に失敗したらログで通知する。
        /// ウィザード完了時・詳細設定保存時の両方から呼ぶ共通処理。
        /// </summary>
        private void ApplyIconToShortcuts()
        {
            try
            {
                if (!string.IsNullOrEmpty(_settingsManager.Current.IconPath))
                {
                    if (!ShortcutIconUpdater.ApplyUserIcon(_settingsManager.Current.IconPath, out string iconErr))
                        Log(LogLevel.Warning, LogMessages.IconTaskbarConvertFailed(iconErr));
                }
                else
                {
                    ShortcutIconUpdater.ResetToDefault();
                }
            }
            catch (Exception ex) { Log(LogLevel.Warning, LogMessages.IconTaskbarConvertFailed(ex.Message)); }
        }

        private PreviewMode CurrentPreviewMode =>
            _settingsManager.Current.PreviewOrientation == "Vertical"
                ? PreviewMode.Vertical : PreviewMode.Horizontal;

        /// <summary>ルート Grid の左右マージン合計（Margin="16" × 2）。</summary>
        private const double RootMargin = 32;
        /// <summary>縦モード初期表示時に追加するプレビュー列の幅。</summary>
        private const double DefaultVerticalPreviewWidth = 380;

        /// <summary>縦モードの操作群カラムの最小幅（キャプチャボタン行が見切れない下限）。</summary>
        private const double OperationsColumnMinWidth = 500;
        /// <summary>縦モード初期表示時の操作群カラム幅（下限より少し広め。ここから可変）。</summary>
        private const double DefaultOperationsColumnWidth = 540;

        /// <summary>縦モードで操作群とプレビューの間に置く境界ドラッグ用スプリッター。
        /// 横モードでは不要なので都度生成・除去する。</summary>
        private GridSplitter? _verticalSplitter;

        /// <summary>LogCard を現在の親から外す（付け替えの前処理）。</summary>
        private void DetachLogCard()
        {
            if (LogCard.Parent is Panel p) p.Children.Remove(LogCard);
            else if (LogCard.Parent is Grid g) g.Children.Remove(LogCard);
        }

        /// <summary>スプリッターがあればルートから外す。</summary>
        private void RemoveVerticalSplitter()
        {
            if (_verticalSplitter != null)
            {
                RootLayoutGrid.Children.Remove(_verticalSplitter);
                _verticalSplitter = null;
            }
        }

        /// <summary>プレビューの向きに応じてルートレイアウトを組み替え、窓サイズを合わせる。</summary>
        private void ApplyPreviewOrientation(PreviewMode mode)
        {
            RootLayoutGrid.RowDefinitions.Clear();
            RootLayoutGrid.ColumnDefinitions.Clear();
            DetachLogCard();
            RemoveVerticalSplitter();

            // ポップアウト中はプレビュー欄を抜いて詰めたレイアウトにする（MainWindow.Popout.cs）
            if (IsPreviewPoppedOut)
            {
                ApplyPoppedOutLayout(mode);
                return;
            }
            ResetPoppedOutLayout();

            if (mode == PreviewMode.Horizontal)
            {
                // 1列3行: 操作群(上) → プレビュー(中・可変) → ログ(下)。従来の並びを維持。
                RootLayoutGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                RootLayoutGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                RootLayoutGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                RootLayoutGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Grid.SetRow(OperationsPanel, 0); Grid.SetColumn(OperationsPanel, 0);
                Grid.SetRow(PreviewCard, 1); Grid.SetColumn(PreviewCard, 0);
                PreviewCard.Margin = new Thickness(0);

                // ログはプレビューの下（ウィンドウ最下部）へ
                RootLayoutGrid.Children.Add(LogCard);
                Grid.SetRow(LogCard, 2); Grid.SetColumn(LogCard, 0);
                LogCard.Margin = new Thickness(0, 12, 0, 0);
            }
            else
            {
                // 縦モードは3列: 操作群 / スプリッター(境界ドラッグ) / プレビュー。
                // 操作群列はピクセル幅（保存値または既定）で、スプリッターで自由に変えられる。
                RootLayoutGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                bool previewRight = _settingsManager.Current.VerticalPreviewSide != "Left";

                double opWidth = _settingsManager.Current.VerticalOperationsWidth ?? DefaultOperationsColumnWidth;
                var opCol = new ColumnDefinition { Width = new GridLength(opWidth), MinWidth = OperationsColumnMinWidth };
                var splitterCol = new ColumnDefinition { Width = GridLength.Auto };
                var prevCol = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 200 };

                _verticalSplitter = new GridSplitter
                {
                    Width = 6,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Background = System.Windows.Media.Brushes.Transparent,
                    ResizeBehavior = GridResizeBehavior.PreviousAndNext,
                    ShowsPreview = true,
                    Cursor = System.Windows.Input.Cursors.SizeWE,
                    ToolTip = UiText.Main_Splitter_ToolTip
                };
                _verticalSplitter.DragCompleted += VerticalSplitter_DragCompleted;

                if (previewRight)
                {
                    // Col0=操作 / Col1=スプリッター / Col2=プレビュー
                    RootLayoutGrid.ColumnDefinitions.Add(opCol);
                    RootLayoutGrid.ColumnDefinitions.Add(splitterCol);
                    RootLayoutGrid.ColumnDefinitions.Add(prevCol);
                    Grid.SetColumn(OperationsPanel, 0);
                    Grid.SetColumn(_verticalSplitter, 1);
                    Grid.SetColumn(PreviewCard, 2);
                    PreviewCard.Margin = new Thickness(6, 0, 0, 0);
                }
                else
                {
                    // Col0=プレビュー / Col1=スプリッター / Col2=操作
                    RootLayoutGrid.ColumnDefinitions.Add(prevCol);
                    RootLayoutGrid.ColumnDefinitions.Add(splitterCol);
                    RootLayoutGrid.ColumnDefinitions.Add(opCol);
                    Grid.SetColumn(PreviewCard, 0);
                    Grid.SetColumn(_verticalSplitter, 1);
                    Grid.SetColumn(OperationsPanel, 2);
                    PreviewCard.Margin = new Thickness(0, 0, 6, 0);
                }
                Grid.SetRow(OperationsPanel, 0);
                Grid.SetRow(_verticalSplitter, 0);
                Grid.SetRow(PreviewCard, 0);
                RootLayoutGrid.Children.Add(_verticalSplitter);

                // 縦モードではログを操作群（縦積み）の末尾に置く
                OperationsPanel.Children.Add(LogCard);
                LogCard.Margin = new Thickness(0, 0, 0, 0);
            }

            ApplyWindowSizeForMode(mode);
        }

        /// <summary>スプリッターのドラッグ完了時、操作群カラムの実幅を保存する。</summary>
        private void VerticalSplitter_DragCompleted(object sender,
            System.Windows.Controls.Primitives.DragCompletedEventArgs e)
        {
            // ドラッグ直後は列の ActualWidth がまだ更新前のことがあるため、
            // レイアウト確定後（Loaded 相当の低優先度）に読み取って保存する。
            Dispatcher.BeginInvoke(new Action(() =>
            {
                int opColIndex = Grid.GetColumn(OperationsPanel);
                if (opColIndex >= 0 && opColIndex < RootLayoutGrid.ColumnDefinitions.Count)
                {
                    double w = RootLayoutGrid.ColumnDefinitions[opColIndex].ActualWidth;
                    if (w > 0)
                    {
                        _settingsManager.Current.VerticalOperationsWidth = w;
                        _settingsManager.Save();
                    }
                }
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        /// <summary>モードに対応する保存済み窓サイズを適用する（無ければ既定サイズ）。</summary>
        private void ApplyWindowSizeForMode(PreviewMode mode)
        {
            var s = _settingsManager.Current;
            if (mode == PreviewMode.Horizontal)
            {
                if (s.HorizontalWindowWidth.HasValue) this.Width = s.HorizontalWindowWidth.Value;
                if (s.HorizontalWindowHeight.HasValue) this.Height = s.HorizontalWindowHeight.Value;
            }
            else
            {
                // 縦モード既定: 操作群（控えめ幅）＋スプリッター＋プレビュー列を「横に追加」した幅。
                // 高さは縦長スクショが大きく見えるよう縦長めに。
                double opWidth = s.VerticalOperationsWidth ?? DefaultOperationsColumnWidth;
                double defaultWidth = opWidth + 6 + DefaultVerticalPreviewWidth + RootMargin;
                this.Width = s.VerticalWindowWidth ?? defaultWidth;
                this.Height = s.VerticalWindowHeight ?? 900;
            }
        }

        /// <summary>現在の窓サイズを現在モードのサイズとして記憶する。</summary>
        private void SaveWindowSizeForCurrentMode()
        {
            // ポップアウト中は詰めたサイズなので保存しない（ポップアウト前のサイズを保つ）。
            if (IsPreviewPoppedOut) return;

            // 最大化中は RestoreBounds（元のサイズ）を保存する。最小化中は保存しない。
            double width, height;
            if (this.WindowState == WindowState.Maximized)
            {
                width = this.RestoreBounds.Width; height = this.RestoreBounds.Height;
            }
            else if (this.WindowState == WindowState.Normal)
            {
                width = this.Width; height = this.Height;
            }
            else
            {
                return; // 最小化中はサイズを更新しない
            }

            var s = _settingsManager.Current;
            if (CurrentPreviewMode == PreviewMode.Horizontal)
            {
                s.HorizontalWindowWidth = width; s.HorizontalWindowHeight = height;
            }
            else
            {
                s.VerticalWindowWidth = width; s.VerticalWindowHeight = height;
            }
        }

        private void BtnTogglePreviewOrientation_Click(object sender, RoutedEventArgs e)
        {
            // 切替前に現在モードのサイズを保存
            SaveWindowSizeForCurrentMode();

            var next = CurrentPreviewMode == PreviewMode.Horizontal
                ? PreviewMode.Vertical : PreviewMode.Horizontal;
            _settingsManager.Current.PreviewOrientation =
                next == PreviewMode.Vertical ? "Vertical" : "Horizontal";
            ApplyPreviewOrientation(next);
            _settingsManager.Save();
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            bool wasAlwaysAdmin = _settingsManager.Current.AlwaysRunAsAdmin;
            string oldOverlayMode = _settingsManager.Current.OverlayMode;
            string oldToastMode = _settingsManager.Current.PreviewToastMode;

            // 開発者モードのマーカー(developer.key)を読み、解錠されているか判定する。
            string? devKey = null;
            try
            {
                string keyPath = SettingsManager.ResolveDeveloperKeyPath(
                    AppIdentity.DataRoot);
                if (File.Exists(keyPath)) devKey = File.ReadAllText(keyPath);
            }
            catch { /* 読めなければ解錠しない */ }
            bool developerUnlocked = DeveloperModeGate.IsUnlocked(devKey);

            // SettingsWindowには_settingsManager.Currentをそのまま渡す。保存時にこの参照へ直接
            // 書き戻されるため、ここでの個別コピーは不要(下のShowDialog後も同様)。
            var settingsWin = new SettingsWindow(_settingsManager.Current, developerUnlocked) { Owner = this };

            // 開発者タブの状態表示とバージョン一覧・適用のコールバックを配線する。
            settingsWin.SetDeveloperStatus(
                string.Format(UiText.Developer_Status, _updateService.CurrentVersion ?? "(dev)", _updateService.IsInstalled, SettingsManager.ResolveDeveloperKeyPath(AppIdentity.DataRoot)));
            settingsWin.LoadVersions = async () =>
            {
                var assets = await _updateService.GetAvailableReleasesAsync();
                // 1バージョンにつきフル/デルタ等 複数アセットが返るため、バージョン番号で重複を除く。
                return (System.Collections.Generic.IReadOnlyList<string>)assets
                    .Select(a => a.Version?.ToString() ?? "")
                    .Where(v => v.Length > 0)
                    .Distinct()
                    .ToList();
            };
            settingsWin.ApplyVersion = async (ver) =>
            {
                var assets = await _updateService.GetAvailableReleasesAsync();
                var target = assets.FirstOrDefault(a => (a.Version?.ToString() ?? "") == ver);
                if (target != null) await _updateService.DownloadAndApplyAssetAsync(target);
            };

            // オーバーレイの設定は、変えた瞬間にその場で反映する（保存前の仮表示）
            settingsWin.OverlayDraftChanged = draft =>
            {
                _overlayDraft = draft;
                RefreshAppOverlay();
            };

            // 配置モードで決定したカスタム位置は、詳細設定の保存を待たずにその場で保存する
            settingsWin.OverlayPlacementCommitted = () => _settingsManager.Save();

            // プレビュー通知の配置モードで使う：撮影対象のモニター・見本の画像・出ているオーバーレイ
            settingsWin.ToastTargetWindow = () => (CmbWindows.SelectedItem as WindowItem)?.Handle ?? IntPtr.Zero;
            // 見本の画像は、いまプレビューに出ているもの（一時プレビューならそれ、無ければ最後に撮った画像）
            (settingsWin.ToastSamplePath, settingsWin.ToastSampleIsTemp) = ToastSample();
            settingsWin.OverlayRectOn = CurrentOverlayRectOn;

            bool saved = settingsWin.ShowDialog() == true;

            // 仮表示を終える。取り消した場合は保存済みの設定でオーバーレイを置き直す
            _overlayDraft = null;
            if (!saved)
            {
                RefreshAppOverlay();
                _settingsManager.Save(); // 取り消しても、ウィンドウの大きさだけは覚える（ほかの項目は書き戻されていない）
            }

            if (saved) {
                // _settingsManager.Current は保存時に既に更新済み(SettingsWindowが直接書き戻す)。
                // ここでは値の変化に伴う副作用の反映だけを行う。
                ThemeManager.Apply(_settingsManager.Current.Theme);

                ApplyWindowIcon();
                // タスクバー等の .lnk 群にも反映する（反映は次回起動/サインインで確実化）。
                ApplyIconToShortcuts();

                // 縦時の左右が変わった場合、縦モードなら再適用して反映する
                if (CurrentPreviewMode == PreviewMode.Vertical) ApplyPreviewOrientation(PreviewMode.Vertical);

                this.Topmost = _settingsManager.Current.AppTopmost;

                SaveAndLog(LogMessages.SettingsUpdated);
                RegisterHotKey();
                UpdateButtonText();

                // コピーの既定対象が変わると、保存画像が無い状態でもコピー本体ボタンの
                // 有効/無効が変わる（LastSaved→無効、プレビュー系→有効）ため再評価する。
                // ToolTip も既定対象に応じて変わるので合わせて更新する。
                UpdateActionButtonsState();
                UpdateToolTips();

                UpdateCurrentSavePathDisplay();
                UpdateFolderButton();

                // 表示のしかたを設定し直したときは、一時的に隠していたのを解除して設定どおりに出す
                if (_settingsManager.Current.OverlayMode != oldOverlayMode) _overlayHiddenByUser = false;
                if (_settingsManager.Current.PreviewToastMode != oldToastMode) _toastHiddenByUser = false;
                UpdateToastToggle();

                // オーバーレイの表示・位置・見た目の設定を反映する
                UpdateOverlayToggle();
                RefreshAppOverlay();

                // 「今すぐ管理者として再起動」を押した場合は、設定画面で確認済み。
                if (settingsWin.RestartAsAdminRequested)
                {
                    TryRestartAsAdmin();
                    return;
                }

                // 「常に管理者として起動」を新たにONにした場合は、今すぐ再起動するか確認する。
                if (_settingsManager.Current.AlwaysRunAsAdmin && !wasAlwaysAdmin
                    && !ProcessElevation.IsCurrentProcessElevated())
                {
                    if (MessageDialog.Confirm(this, UiText.Elevation_Restart_Button,
                            UiText.Main_RestartNow_Message,
                            UiText.Main_RestartNow_Button, UiText.Common_Later))
                        TryRestartAsAdmin();
                }
            }
        }

        private async void CheckUpdates()
        {
            // Velopack でインストールされていない（dev実行など）場合は更新確認しない。
            if (!_updateService.IsInstalled)
            {
                Log(LogMessages.UpdateSkippedNotInstalled);
                return;
            }

            Log(LogMessages.UpdateChecking);
            try
            {
                var found = await _updateService.CheckAsync();

                // ダウングレード(例: プレリリース実行中にプレリリース対象をOFFにすると、
                // 直近の安定版が「より古いバージョン」として見つかる)は自動更新バナーの対象外にする。
                // 意図的なバージョン変更は「開発者」タブの「バージョンを選んで変更」で行う。
                if (found != null && found.IsDowngrade) found = null;

                _pendingUpdate = found;
                if (_pendingUpdate != null)
                {
                    string version = _pendingUpdate.TargetFullRelease.Version?.ToString() ?? "?";
                    RunUpdateAvailable.Text = string.Format(UiText.Main_UpdateAvailable_WithVersion, version);
                    HlnkUpdateDetails.NavigateUri =
                        new Uri(ReleaseLinks.ReleasePageUrl(AppUpdateService.ReleasesRepoUrl, version));

                    UpdateBanner.Visibility = Visibility.Visible;
                    Log(LogMessages.UpdateAvailable(version));
                }
                else
                {
                    Log(LogMessages.UpdateUpToDate(_updateService.CurrentVersion ?? "(dev)"));
                }
            }
            catch
            {
                // ネットワーク不通などは黙って諦める（起動を妨げない）。
                Log(LogMessages.UpdateCheckFailed);
            }
        }

        /// <summary>アップデート通知内の「詳細はこちら」リンク。既定ブラウザでGitHub Releaseページを開く。</summary>
        private void HlnkUpdateDetails_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Hyperlink { NavigateUri: Uri uri }) return;
            try { ExternalLauncher.Open(uri.ToString()); }
            catch (Exception ex) { Log(LogLevel.Warning, LogMessages.OpenLinkFailed(ex.Message)); }
        }

        private async void BtnUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (_pendingUpdate == null || _isUpdating) return;

            // 更新は再起動を伴い、処理中は操作できないため、実行前に確認する。
            if (!MessageDialog.Confirm(this, LogMessages.UpdateConfirmTitle, LogMessages.UpdateConfirmBody,
                    UiText.Main_UpdateConfirm_Button, UiText.Common_Later))
                return;

            // 押下と同時に（DL開始前に）操作をロックする。DLに時間がかかっても
            // 「押したのに無反応」に見えないよう、オーバーレイを先に出す。
            _isUpdating = true;
            BtnUpdate.IsEnabled = false;
            ShowUpdateOverlay();
            Log(LogMessages.UpdateDownloading);

            try
            {
                // 更新再起動は WPF の終了フローを経由しないため、UpdateFlow で
                // 終了処理(PerformShutdownCleanup=位置・設定の保存)を必ず DL より先に実行する
                // （保存漏れ防止。順序は UpdateFlow が保証し、UpdateFlowTests で検証している）。
                IProgress<int> progress = new Progress<int>(UpdateOverlayProgress);
                await UpdateFlow.RunAsync(
                    cleanup: PerformShutdownCleanup,
                    downloadAndApply: () => _updateService.DownloadAndApplyAsync(_pendingUpdate, progress.Report));
                // 成功時はここに戻らず再起動する。
            }
            catch (Exception ex)
            {
                // 失敗時はロックを解除し、再挑戦できるようボタンを戻す。
                _isUpdating = false;
                HideUpdateOverlay();
                BtnUpdate.IsEnabled = true;
                MessageDialog.ShowError(this, UiText.Common_Error_Title, string.Format(UiText.Main_UpdateFailed_Message, ex.Message));
            }
        }

        /// <summary>操作ロックのオーバーレイを表示し、進捗を初期化する。</summary>
        private void ShowUpdateOverlay()
        {
            UpdateProgressBar.Value = 0;
            TxtUpdateProgress.Text = UiText.Main_UpdateDownloading_Initial;
            UpdateOverlay.Visibility = Visibility.Visible;
        }

        private void HideUpdateOverlay() => UpdateOverlay.Visibility = Visibility.Collapsed;

        /// <summary>DL進捗(0〜100)をオーバーレイへ反映する。Progress 経由でUIスレッドに戻る。</summary>
        private void UpdateOverlayProgress(int percent)
        {
            UpdateProgressBar.Value = percent;
            TxtUpdateProgress.Text = percent >= 100
                ? UiText.Main_UpdateApplying_Message
                : string.Format(UiText.Main_UpdateDownloading_Progress, percent);
        }
    }
}