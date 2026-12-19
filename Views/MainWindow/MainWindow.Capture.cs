using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace SCtoolGui
{
    public partial class MainWindow
    {
        private HotKeyManager? _hotKeyManager;
        private string _lastCapturedPath = "";
        private MediaPlayer _shutterPlayer = new MediaPlayer();

        /// <summary>撮影時に ScreenCapture がカット前の全体像を書き出す一時ファイル。</summary>
        private static readonly string CapturePreviewPath = Path.Combine(Path.GetTempPath(), AppIdentity.TempFilePrefix + "_preview.jpg");

        private void InitializeCaptureAndHotKey()
        {
            UpdateButtonText();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            RegisterHotKey();

            // 解像度の変更やモニターの抜き差しで、オーバーレイの位置を置き直す
            var source = System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle);
            source?.AddHook(DisplayChangeHook);
        }

        private void RegisterHotKey()
        {
            if (_hotKeyManager != null) { _hotKeyManager.OnHotKeyPressed -= ExecuteCapture; _hotKeyManager.Dispose(); }
            try {
                _hotKeyManager = new HotKeyManager(this, _settingsManager.Current.HotkeyModifiers, _settingsManager.Current.HotkeyKey);
                _hotKeyManager.OnHotKeyPressed += ExecuteCapture;

                if (!_hotKeyManager.IsRegistered)
                {
                    Log(LogLevel.Warning, LogMessages.HotkeyRegisterFailedInUse);
                }
            }
            catch { Log(LogLevel.Warning, LogMessages.HotkeyRegisterFailed); }
        }

        private void UpdateButtonText()
        {
            List<string> keys = new List<string>();
            if ((_settingsManager.Current.HotkeyModifiers & 0x0002) != 0) keys.Add("Ctrl");
            if ((_settingsManager.Current.HotkeyModifiers & 0x0004) != 0) keys.Add("Shift");
            if ((_settingsManager.Current.HotkeyModifiers & 0x0001) != 0) keys.Add("Alt");
            
            string keyStr = HotKeyDisplay.KeyText(_settingsManager.Current.HotkeyKey);

            keys.Add(keyStr);
            // ボタンの静的テキストとアイコンは XAML 側。ここではホットキー表示(キーキャップ)だけ更新する。
            TxtCaptureHotkey.Text = string.Join(" + ", keys);
            _popout?.SetCaptureHotkeyText(TxtCaptureHotkey.Text);
            UpdateCaptureButtonLayout();
        }

        private void BtnCapture_Click(object sender, RoutedEventArgs e) => ExecuteCapture();

        /// <summary>表示中の ToolTip を閉じ、対象ウィンドウへの写り込みを防ぐ。</summary>
        private void DismissOpenToolTip()
        {
            var btn = BtnCapture;
            if (btn == null) return;

            // ToolTip がオブジェクトなら直接閉じる
            if (btn.ToolTip is System.Windows.Controls.ToolTip tip)
            {
                tip.IsOpen = false;
            }
            // 文字列 ToolTip も含め、一時無効化→再有効化で確実に閉じる
            System.Windows.Controls.ToolTipService.SetIsEnabled(btn, false);
            System.Windows.Controls.ToolTipService.SetIsEnabled(btn, true);

            // 閉じた状態を描画へ反映させる（レンダリング優先度で1サイクル回す）
            Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
        }

        private void ExecuteCapture()
        {
            // アップデート適用中はホットキー・ボタンいずれの撮影も抑止する（両経路ともここに集約）。
            if (_isUpdating) return;

            if (CmbWindows.SelectedItem == null) Log(LogLevel.Warning, LogMessages.NoTargetSelected);

            if (CmbWindows.SelectedItem is WindowItem selected) {
                // プルダウン項目の Title/Handle はプルダウンを開いた時点で固定され、その後アプリ側で
                // タイトルが変わっても追随しない。撮影の直前に実ウィンドウを取り直し、最新の
                // タイトル・ハンドルへ更新してからファイル名を決める（古いタイトルが残る不具合の対策）。
                if (FindTargetWindow() is WindowItem latest)
                {
                    selected.Title = latest.Title;
                    selected.Handle = latest.Handle;
                }

                if (selected.Handle == IntPtr.Zero) {
                    Log(LogLevel.Warning, LogMessages.CaptureTargetNotRunning(LogFormatter.Target(TargetLogName)));
                    return;
                }

                if (WindowManager.IsWindowMinimized(selected.Handle)) {
                    Log(LogLevel.Warning, LogMessages.CaptureTargetMinimized(LogFormatter.Target(TargetLogName)));
                    return;
                }

                try {
                    // ボタン上のマウスで開いた ToolTip が対象ウィンドウに重なると写り込むため、先に閉じる
                    DismissOpenToolTip();

                    string baseDir = _settingsManager.Current.SaveDirectory;
                    string targetDir = baseDir;

                    // フォルダ名は常に登録名（表示名）を使う。フォルダ振り分けはタイトル変化で乱れさせない。
                    string folderName = CurrentFolderName;

                    if (_settingsManager.Current.SaveInWindowNameFolder)
                    {
                        targetDir = Path.Combine(baseDir, folderName);
                    }

                    if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);

                    // ファイル名ベースは設定に応じて登録名か実ウィンドウタイトルを使う。
                    // 保存先プレビュー(UpdateCurrentSavePathDisplay)と同じ導出を共有し、表示と実結果を一致させる。
                    string fileBase = ResolveCurrentFileBase(folderName);

                    string saveFormat = _settingsManager.Current.SaveFormat;
                    string fileName = CaptureFileName.Build(fileBase, DateTime.Now.ToString("yyyyMMdd_HHmmss"), saveFormat, _settingsManager.Current.FileNameOrder);
                    string fullPath = Path.Combine(targetDir, fileName);
                    int topCut = CurrentCutValue;

                    ScreenCapture.SaveWindowCaptureWithExif(selected.Handle, fullPath, CapturePreviewPath, topCut, saveFormat);
                    _lastCapturedPath = fullPath;

                    if (CurrentTarget is TargetInfo target) target.TopCut = topCut;
                    // 対象名を統一表記で示し、保存先はフルパスで見せる（fileBase は fullPath に含まれるため単独表示しない）。
                    SaveAndLog(LogLevel.Success, LogMessages.CaptureSucceeded(LogFormatter.Target(TargetLogName), fullPath));

                    if (_settingsManager.Current.PlayShutterSound)
                    {
                        PlayAppShutterSound();
                    }

                    // previewPath ではなく fullPath(本番画像) を表示し、isFinalOutputフラグを付ける
                    ShowPreview(fullPath, isTempPreview: false, isFinalOutput: true);

                    if (_settingsManager.Current.AutoCopyClipboard)
                    {
                        // 撮影直後は保存した本番画像が正しいので、設定に依らず LastSaved を対象にする。
                        CopyToClipboard(CopyTarget.LastSaved, isAuto: true);
                    }

                    // オーバーレイ表示中なら、プレビューを見なくても撮れたとわかるよう知らせる
                    NotifyCaptureOnOverlay();

                    // 設定に応じて、撮った画像を画面の端に一時的に出す
                    ShowPreviewToast(fullPath, selected.Handle);

                } catch (Exception ex) { Log(LogLevel.Error, LogMessages.CaptureFailed(ex.Message)); }
                finally
                {
                    // 撮影のため対象を前面化した可能性がある。設定で有効なときだけツールを前面へ戻す。
                    // 既定は対象ウィンドウをアクティブのままにする（連続撮影しやすくするため）。
                    if (ShouldRestoreFocusAfterCapture) BringToolToForeground();
                    // 前面化した対象の下にポップアウトウィンドウ・オーバーレイが隠れないようにする
                    ReassertOwnTopmost();
                }
            }
        }

        private void PlayAppShutterSound()
        {
            try
            {
                string? targetSound = ResolveShutterSoundPath();

                if (targetSound == null)
                {
                    System.Media.SystemSounds.Asterisk.Play();
                    return;
                }

                _shutterPlayer.Volume = _settingsManager.Current.ShutterVolume;
                _shutterPlayer.Open(new Uri(targetSound));
                _shutterPlayer.Position = TimeSpan.Zero;
                _shutterPlayer.Play();
            }
            catch
            {
                System.Media.SystemSounds.Asterisk.Play();
            }
        }

        /// <summary>アプリ同梱音 → Windows標準音 の順に、最初に見つかった音源のパスを返す。</summary>
        private static string? ResolveShutterSoundPath()
        {
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            string mediaDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");

            string[] candidates =
            {
                Path.Combine(appDir, "shutter.wav"),
                Path.Combine(appDir, "shutter.mp3"),
                Path.Combine(mediaDir, "Windows Navigation Start.wav"),
                Path.Combine(mediaDir, "Windows Default.wav"),
            };

            return candidates.FirstOrDefault(File.Exists);
        }
    }
}