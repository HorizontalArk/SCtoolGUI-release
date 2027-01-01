using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace SCtoolGui
{
    public partial class MainWindow
    {
        private bool _isTempPreviewMode = false;
        private bool _isFinalOutputMode = false;
        private bool _isDraggingCutLine = false;

        /// <summary>最後に ShowPreview した画像の向き（自動切替の判定材料）。</summary>
        private PreviewMode? _lastShownImageOrientation;

        private static readonly string TempPreviewPath = Path.Combine(Path.GetTempPath(), AppIdentity.TempFilePrefix + "_temp_preview.jpg");

        /// <summary>最後に保存した画像が実際にディスク上に存在するか。</summary>
        private bool HasLastCapture => !string.IsNullOrEmpty(_lastCapturedPath) && File.Exists(_lastCapturedPath);

        /// <summary>キャプチャ後に自アプリを前面へ戻すべきか（設定に基づく実効値）。</summary>
        private bool ShouldRestoreFocusAfterCapture =>
            FocusRestoreLogic.AfterCapture(_settingsManager.Current.RestoreFocusToToolOnCapture);

        /// <summary>プレビュー取得後に自アプリを前面へ戻すべきか（設定に基づく実効値）。</summary>
        private bool ShouldRestoreFocusAfterPreview =>
            FocusRestoreLogic.AfterPreview(
                _settingsManager.Current.UnifyCaptureAndPreviewFocus,
                _settingsManager.Current.RestoreFocusToToolOnCapture,
                _settingsManager.Current.RestoreFocusToToolOnPreview);

        /// <summary>現在のカット量。カットOFF時や数値が不正な場合は 0。</summary>
        private int CurrentCutValue =>
            (ChkCutTab?.IsChecked == true && int.TryParse(TxtTopCut?.Text, out int val)) ? Math.Max(0, val) : 0;

        /// <summary>選択中のウィンドウを一時プレビューとして撮影し、成功したら表示する。</summary>
        /// <param name="verbose">true の場合、成功／失敗をログに出力する。</param>
        private bool CaptureTempPreview(bool verbose)
        {
            if (CmbWindows.SelectedItem is not WindowItem selected)
            {
                if (verbose) Log(LogLevel.Warning, LogMessages.NoTargetSelected);
                return false;
            }

            if (selected.Handle == IntPtr.Zero)
            {
                if (verbose) Log(LogLevel.Warning, LogMessages.PreviewNoWindow);
                return false;
            }
            if (WindowManager.IsWindowMinimized(selected.Handle))
            {
                if (verbose) Log(LogLevel.Warning, LogMessages.PreviewMinimized);
                return false;
            }

            try
            {
                if (!ScreenCapture.SavePreviewOnly(selected.Handle, TempPreviewPath))
                {
                    // 対象を前面にできなかった場合もここに来る（別画面の写り込みを防ぐため中止している）
                    if (verbose) Log(LogLevel.Error, LogMessages.PreviewCaptureFailed);
                    return false;
                }

                ShowPreview(TempPreviewPath, isTempPreview: true);
                if (verbose) Log(LogMessages.PreviewUpdated);
                return true;
            }
            catch (Exception ex)
            {
                if (verbose) Log(LogLevel.Error, LogMessages.PreviewUpdateError(ex.Message));
                return false;
            }
            finally
            {
                // プレビュー取得のため対象を前面化した可能性がある。設定で有効なときだけツールを前面へ戻す。
                if (ShouldRestoreFocusAfterPreview) BringToolToForeground();
                ReassertOwnTopmost();
            }
        }

        private void UpdateTempPreview() => CaptureTempPreview(verbose: true);

        /// <summary>
        /// 一時プレビューを消す（対象の指定を外したとき）。保存した画像を表示しているときは、そのまま残す。
        /// 画像のファイルも消し、指定を外したウィンドウの画像を後からコピーできないようにする。
        /// </summary>
        private void ClearTempPreview()
        {
            try { File.Delete(TempPreviewPath); }
            catch (Exception ex) { Log(LogLevel.Warning, LogMessages.FileDeleteFailed(ex.Message)); }

            if (!_isTempPreviewMode) return;
            _isTempPreviewMode = false;
            ImgPreview.Source = null;
            UpdateCutOverlay(forceHide: true);
            PreviewWatermarkBorder.Visibility = Visibility.Collapsed;
            UpdateToolTips();
        }

        /// <summary>カット境界線とオーバーレイの表示を現在の状態に合わせて更新する。</summary>
        private void UpdateCutOverlay(bool forceHide = false)
        {
            if (CutOverlayRect == null || CutBoundaryLine == null) return;

            bool show = !forceHide && ChkCutTab?.IsChecked == true && !_isFinalOutputMode;

            if (show)
            {
                int h = CurrentCutValue;
                CutOverlayRect.Height = h;
                CutOverlayRect.Visibility = Visibility.Visible;
                CutBoundaryLine.Y1 = h;
                CutBoundaryLine.Y2 = h;
                CutBoundaryLine.Visibility = Visibility.Visible;
            }
            else
            {
                CutOverlayRect.Visibility = Visibility.Collapsed;
                CutBoundaryLine.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>
        /// 保存画像に対する操作ボタン（開く／コピー／▽／削除）の有効/無効を、実際の可否に合わせて更新する。
        ///
        /// 従来は見た目（Opacity/Cursor）だけを変え IsEnabled は true のままで、
        /// 「禁止表示なのに押せてアプリが判定を返す」という表記と動作の食い違いがあった。
        /// ここでは IsEnabled で本当に無効化し、対象ごとに判定を分ける：
        ///   ・開く／削除     … 保存画像が無ければ無効（保存画像に依存するため）。
        ///   ・コピー本体     … 既定対象が LastSaved かつ保存画像が無いときだけ無効
        ///                      （TempPreview/FreshPreview 既定なら保存前でも使えるので有効）。
        ///   ・▽ボタン       … 常に有効（メニューを開くため）。
        ///   ・▽の各項目      … 「最後に保存した画像」は保存画像に、「最新のプレビュー」は対象の指定に連動。
        ///   ・撮影／更新／名前変更／最前面固定 … 対象が指定されていなければ無効。
        /// </summary>
        private void UpdateActionButtonsState()
        {
            bool hasLastCapture = HasLastCapture;
            bool hasTarget = CurrentTarget != null;

            SetButtonEnabled(BtnCapture, hasTarget);
            SetButtonEnabled(BtnRefreshPreview, hasTarget);
            SetButtonEnabled(BtnRenameTarget, hasTarget);
            SetButtonEnabled(ChkAlwaysOnTop, hasTarget);

            // 開く・削除は保存画像に連動。
            SetButtonEnabled(BtnOpenFile, hasLastCapture);
            SetButtonEnabled(BtnDeleteFile, hasLastCapture);

            // コピー本体は既定対象と保存画像の有無で判定。
            var defaultTarget = CopyTargetResolver.Parse(_settingsManager.Current.CopySource);
            bool copyEnabled = CopyButtonState.IsMainCopyEnabled(defaultTarget, hasLastCapture, hasTarget);
            SetButtonEnabled(BtnCopyClipboard, copyEnabled);
            string copyDisabledReason = CopyDisabledReason(defaultTarget);
            CopyDisabledMask.ToolTip = copyDisabledReason;

            // ▽ボタン自体は常に有効。
            SetButtonEnabled(BtnCopyDropdown, true);
            MenuCopyLastSaved?.SetEnabled(hasLastCapture, UiText.Common_NoImage_DisabledReason);
            MenuCopySpoiler?.SetEnabled(hasLastCapture, UiText.Common_NoImage_DisabledReason);
            MenuCopyFreshPreview?.SetEnabled(hasTarget, UiText.Common_NoTarget_DisabledReason);

            // プレビュー画像はダブルクリックで開けるため、保存画像があるときだけ手のひらカーソルにする。
            PreviewContentGrid.Cursor = hasLastCapture ? Cursors.Hand : Cursors.Arrow;

            // ポップアウトウィンドウのボタンも同じ判定で揃える
            _popout?.SetActionStates(hasLastCapture, copyEnabled, hasTarget, copyDisabledReason);
        }

        /// <summary>コピー本体を押せないときの理由。既定のコピー対象によって、足りないものが違う。</summary>
        private static string CopyDisabledReason(CopyTarget defaultTarget)
            => defaultTarget == CopyTarget.FreshPreview
                ? UiText.Common_NoTarget_DisabledReason
                : UiText.Common_NoImage_DisabledReason;

        /// <summary>
        /// ボタンの IsEnabled と見た目（薄さ）を設定する。
        /// 無効のときの禁止カーソルと理由は、XAML で重ねた <see cref="DisabledMask"/> が出す。
        /// </summary>
        private static void SetButtonEnabled(System.Windows.Controls.Control? btn, bool enabled)
        {
            if (btn == null) return;
            btn.IsEnabled = enabled;
            btn.Opacity = enabled ? 1.0 : 0.4;
        }

        private void UpdateToolTips()
        {
            if (ImgPreview == null) return;

            string noImageMessage = UiText.Common_NoImage_DisabledReason;
            bool hasLastCapture = HasLastCapture;

            // 一時プレビューかどうかに関わらず、保存された画像があるかどうかで案内を変える
            string imgTooltip = hasLastCapture
                ? UiText.Main_PreviewImage_ToolTip
                : noImageMessage;

            if (ChkCutTab.IsChecked == true && !_isFinalOutputMode)
            {
                imgTooltip += UiText.Main_PreviewImage_CutHelp;
            }

            ImgPreview.ToolTip = imgTooltip;

            BtnOpenFile.ToolTip = hasLastCapture ? UiText.Common_OpenLastImage_ToolTip : noImageMessage;
            BtnDeleteFile.ToolTip = hasLastCapture ? UiText.Common_DeleteLastImage_ToolTip : noImageMessage;

            // コピー本体は既定対象(CopySource)に従うため、ToolTip も既定対象に合わせる。
            // 有効/無効判定(CopyButtonState)と文言を一致させ、「無効なのに別案内」を防ぐ。
            var defaultTarget = CopyTargetResolver.Parse(_settingsManager.Current.CopySource);
            BtnCopyClipboard.ToolTip = defaultTarget switch
            {
                CopyTarget.TempPreview => UiText.Main_CopyTempPreview_ToolTip,
                CopyTarget.FreshPreview => UiText.Main_CopyFreshPreview_ToolTip,
                // LastSaved: 保存画像が無いと無効になるため、その場合は理由を示す。
                _ => hasLastCapture ? UiText.Main_CopyLastSaved_ToolTip : noImageMessage,
            };
        }

        /// <summary>プレビュー画像を差し替え、カット表示とボタン状態を現在の状態に合わせる。</summary>
        private void ShowPreview(string filePath, bool isTempPreview = false, bool isFinalOutput = false)
        {
            TxtDeleteMessage.Visibility = Visibility.Collapsed;

            ImgPreview.Source = LoadBitmap(filePath);

            if (ImgPreview.Source is BitmapSource bmp)
            {
                _lastShownImageOrientation =
                    PreviewOrientationLogic.DetectImageOrientation(bmp.PixelWidth, bmp.PixelHeight);
            }

            _isTempPreviewMode = isTempPreview;
            _isFinalOutputMode = isFinalOutput;

            UpdateCutOverlay();

            // ボタンの有効/無効は UpdateActionButtonsState が対象ごとに判定する
            // （開く・削除・コピー本体は保存画像や既定対象に連動、▽は常に有効）。
            UpdateActionButtonsState();

            UpdateToolTips();

            if (PreviewWatermarkBorder != null)
            {
                PreviewWatermarkBorder.Visibility = isTempPreview ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        /// <summary>ファイルを掴んだままにしないよう、メモリ上に読み切った BitmapImage を返す。</summary>
        private static BitmapImage LoadBitmap(string filePath)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bitmap.UriSource = new Uri(filePath);
            bitmap.EndInit();
            return bitmap;
        }

        private void OpenImage(string path)
        {
            if (!File.Exists(path)) return;
            try { ExternalLauncher.Open(path); }
            catch (Exception ex) { Log(LogLevel.Error, LogMessages.OpenImageFailed(ex.Message)); }
        }

        private void BtnOpenFile_Click(object sender, RoutedEventArgs e)
        {
            // _isTempPreviewMode ではなく、画像が存在しない時だけブロックする
            if (!HasLastCapture) return;
            OpenImage(_lastCapturedPath);
        }

        // スプリットボタン左「コピー」本体：詳細設定の既定対象でコピーする。
        private void BtnCopyClipboard_Click(object sender, RoutedEventArgs e)
        {
            var target = CopyTargetResolver.Parse(_settingsManager.Current.CopySource);
            CopyToClipboard(target, isAuto: false);
        }

        // スプリットボタン ▽ メニュー「一時プレビューをコピー」
        private void MenuCopyTempPreview_Click(object sender, RoutedEventArgs e)
            => CopyToClipboard(CopyTarget.TempPreview, isAuto: false);

        // スプリットボタン ▽ メニュー「最後に保存した画像をコピー」
        private void MenuCopyLastSaved_Click(object sender, RoutedEventArgs e)
            => CopyToClipboard(CopyTarget.LastSaved, isAuto: false);

        // スプリットボタン ▽ メニュー「最新のプレビューを取得してコピー」
        private void MenuCopyFreshPreview_Click(object sender, RoutedEventArgs e)
            => CopyToClipboard(CopyTarget.FreshPreview, isAuto: false);

        private void MenuCopySpoiler_Click(object sender, RoutedEventArgs e)
            => CopyToClipboard(CopyTarget.LastSaved, isAuto: false, asSpoiler: true);

        /// <summary>
        /// 保存済みの画像をほかのアプリへ渡すときのパス。ネタバレ用なら名前を変えた複製を作る。
        /// 作れなければ null。元の名前で渡すとネタバレ扱いにならずに投稿されるおそれがあるため、代わりには渡さない。
        /// </summary>
        private string? PathToShare(string path, bool asSpoiler)
        {
            if (!asSpoiler) return path;
            try { return SpoilerCopy.Create(path, AppIdentity.SpoilerCopyFolder, DateTime.UtcNow); }
            catch (Exception ex)
            {
                Log(LogLevel.Error, LogMessages.SpoilerCopyFailed(ex.Message));
                return null;
            }
        }

        /// <summary>
        /// 指定した対象の画像をクリップボードにコピーする。対象が無ければ警告ログを出す。
        /// <paramref name="asSpoiler"/> は、設定に関わらず今回だけネタバレ用の名前にするとき true。
        /// </summary>
        private void CopyToClipboard(CopyTarget target, bool isAuto, bool asSpoiler = false)
        {
            try
            {
                // FreshPreview はその場で一時プレビューを撮り直し、以降は TempPreview と同じ扱いにする。
                if (target == CopyTarget.FreshPreview)
                {
                    if (!CaptureTempPreview(verbose: true)) return; // 失敗理由は CaptureTempPreview がログ済み
                    target = CopyTarget.TempPreview;
                }

                string? path = CopyTargetResolver.Resolve(
                    target,
                    TempPreviewPath, File.Exists(TempPreviewPath),
                    _lastCapturedPath, HasLastCapture);

                if (path == null)
                {
                    Log(target == CopyTarget.TempPreview
                        ? LogMessages.ClipboardNoTempPreview
                        : LogMessages.ClipboardNoSavedImage);
                    return;
                }

                var image = LoadBitmap(path);
                if (CopyTargetResolver.ShouldUseSpoilerName(target, asSpoiler, _settingsManager.Current.AlwaysCopyAsSpoiler))
                {
                    if (PathToShare(path, asSpoiler: true) is not string spoilerPath) return; // 理由は PathToShare がログ済み
                    SetImageAndFileToClipboard(image, spoilerPath);
                    Log(LogMessages.ClipboardCopiedSpoiler(Path.GetFileName(spoilerPath)));
                    return;
                }

                if (CopyTargetResolver.ShouldIncludeFile(target, _settingsManager.Current.CopyAsFileToo))
                    SetImageAndFileToClipboard(image, path);
                else
                    Clipboard.SetImage(image);
                Log(isAuto ? LogMessages.ClipboardCopiedAuto : LogMessages.ClipboardCopied);
            }
            catch (Exception ex) { Log(LogLevel.Error, LogMessages.ClipboardCopyFailed(ex.Message)); }
        }

        /// <summary>画像とファイルの両方をクリップボードに載せる。どちらを受け取るかは貼り付け先のアプリが決める。</summary>
        private static void SetImageAndFileToClipboard(BitmapSource image, string path)
        {
            var data = new DataObject();
            data.SetImage(image);
            data.SetFileDropList(new System.Collections.Specialized.StringCollection { Path.GetFullPath(path) });
            // 貼り付けで元のファイルが移動されないよう、コピーであることを明示する
            data.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes((int)DragDropEffects.Copy)));
            // copy: true でアプリを閉じた後も貼り付けられるようにする
            Clipboard.SetDataObject(data, copy: true);
        }

        // スプリットボタン右「▽」：付属の ContextMenu をボタン位置に開く。
        private void BtnCopyDropdown_Click(object sender, RoutedEventArgs e) => OpenDropdownMenu(sender);

        private void BtnDeleteFile_Click(object sender, RoutedEventArgs e) => DeleteLastCapture(this);

        /// <summary>削除した画像が一時フォルダに残らないよう、ネタバレ用の複製も消す。失敗しても削除後の画面更新は続ける。</summary>
        private void DeleteSpoilerCopy(string path)
        {
            try { SpoilerCopy.Delete(path, AppIdentity.SpoilerCopyFolder); }
            catch (Exception ex) { Log(LogLevel.Warning, LogMessages.SpoilerCopyDeleteFailed(ex.Message)); }
        }

        /// <summary>出している削除の確認。出していなければ null。</summary>
        private DeleteConfirmWindow? _deleteConfirm;

        /// <summary>
        /// 最後に保存した画像を削除する。確認ダイアログは押した側のウィンドウ（本体かポップアウトウィンドウ）の前に出す。
        /// 本体が最小化中でもポップアウトウィンドウから削除できるよう、owner を呼び出し側で選ぶ。
        /// </summary>
        private void DeleteLastCapture(Window owner)
        {
            if (!HasLastCapture) return;

            // 確認を出している間も、ポップアウトやオーバーレイから削除を押せる。二重に出さない
            if (_deleteConfirm != null)
            {
                _deleteConfirm.Activate();
                return;
            }

            // 確認を出している間に撮影すると、最後に保存した画像が変わる。確認画面に出した画像だけを消す
            string path = _lastCapturedPath;

            // 何が消えるのかを目で確かめられるよう、削除対象のプレビュー付きで確認する
            _deleteConfirm = new DeleteConfirmWindow(path) { Owner = owner };
            bool confirmed;
            try { confirmed = _deleteConfirm.ShowDialog() == true; }
            finally { _deleteConfirm = null; }

            if (confirmed) {
                try {
                    File.Delete(path);
                    Log(LogLevel.Success, LogMessages.FileDeleted(Path.GetFileName(path)));
                    DeleteSpoilerCopy(path);

                    // 新しく撮影していれば、画面に出ているのはそちらなので触らない
                    if (_lastCapturedPath != path) return;

                    ImgPreview.Source = null;
                    UpdateCutOverlay(forceHide: true);
                    if (PreviewWatermarkBorder != null) PreviewWatermarkBorder.Visibility = Visibility.Collapsed;

                    TxtDeleteMessage.Visibility = Visibility.Visible;

                    _lastCapturedPath = "";

                    // 削除後は保存画像が無くなるため、ボタンの有効/無効を再判定する
                    // （コピー本体は既定対象しだいで有効のまま残ることもある）。
                    UpdateActionButtonsState();
                    UpdateToolTips(); // 削除後にツールチップも更新
                }
                catch (Exception ex) {
                    Log(LogLevel.Error, LogMessages.FileDeleteFailed(ex.Message));
                }
            }
        }
    }
}