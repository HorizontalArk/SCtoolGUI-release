using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace SCtoolGui
{
    public class AppSettings
    {
        /// <summary>
        /// 旧形式（タイトル→カット量）。Targets へ移行済みで、読み込み時の互換のためだけに残している。
        /// </summary>
        public Dictionary<string, int> CutSettings { get; set; } = new();

        /// <summary>キャプチャ対象アプリの一覧。実行ファイルパスで識別する。</summary>
        public List<TargetInfo> Targets { get; set; } = new();

        /// <summary>最後に選択していたターゲットの識別子（exeパス、旧データではタイトル）。</summary>
        public string LastSelectedTargetKey { get; set; } = "";

        public string SaveDirectory { get; set; } = "";
        public uint HotkeyModifiers { get; set; } = 0x0006;
        public uint HotkeyKey { get; set; } = 0x53;

        /// <summary>旧形式の最終選択ウィンドウ名。LastSelectedTargetKey へ移行済み。</summary>
        public string LastSelectedWindow { get; set; } = "";
        public double? WindowLeft { get; set; } = null;
        public double? WindowTop { get; set; } = null;

        /// <summary>最後に最大化状態で終了したか。true なら次回起動時に最大化して復元する。</summary>
        public bool WindowMaximized { get; set; } = false;

        /// <summary>詳細設定のウィンドウの大きさ。一度も変えていなければ null（既定の大きさで開く）。</summary>
        public double? SettingsWindowWidth { get; set; }
        public double? SettingsWindowHeight { get; set; }

        public bool AppTopmost { get; set; } = false;

        /// <summary>
        /// 登録名（TargetInfo.DisplayName）のフォルダに分けて保存するか。ウィンドウタイトルではない。
        /// 名前が実態と違うが、既存の設定ファイルと互換を保つためプロパティ名は変えない。
        /// </summary>
        public bool SaveInWindowNameFolder { get; set; } = false;
        public bool ResetSettingsOnWindowChange { get; set; } = true;

        /// <summary>起動するたびにウィンドウの指定を外すか。アプリ自身による再起動では外さない（StartupArgs.KeepTarget）。</summary>
        public bool ClearTargetOnStartup { get; set; } = false;

        public bool AutoCopyClipboard { get; set; } = true;

        /// <summary>
        /// 保存済みの画像をコピーするとき、画像に加えてファイルとしても載せるか。
        /// ON ならエクスプローラーにも貼れ、ファイルを受け取るアプリには元のファイル名が伝わる。
        /// </summary>
        public bool CopyAsFileToo { get; set; } = false;

        /// <summary>
        /// 保存済みの画像を、常にネタバレ用の名前（SPOILER_元のファイル名）でコピーするか。
        /// 名前を伝えるにはファイルが要るので、ON なら <see cref="CopyAsFileToo"/> に関わらずファイルとしても載せる。
        /// </summary>
        public bool AlwaysCopyAsSpoiler { get; set; } = false;

        /// <summary>キャプチャとプレビューのフォーカス復帰設定を統一するか。ON ならプレビューはキャプチャ側に追従する。</summary>
        public bool UnifyCaptureAndPreviewFocus { get; set; } = true;

        /// <summary>キャプチャ後に自アプリを前面へ戻すか。false なら対象ウィンドウをアクティブのまま。</summary>
        public bool RestoreFocusToToolOnCapture { get; set; } = false;

        /// <summary>プレビュー取得後に自アプリを前面へ戻すか（統一 OFF のときのみ有効）。</summary>
        public bool RestoreFocusToToolOnPreview { get; set; } = false;

        /// <summary>ファイル名に実ウィンドウタイトルを使うか。false なら登録名（従来どおり）。フォルダ名は常に登録名。</summary>
        public bool UseWindowTitleForFileName { get; set; } = false;

        /// <summary>コピーボタンの既定対象。"LastSaved"（最後に保存した画像）/ "TempPreview"（一時プレビュー）。</summary>
        public string CopySource { get; set; } = "LastSaved";

        /// <summary>スクショの保存形式。"Jpeg"（既定）/ "Png"（撮影日時は eXIf と XMP に書く）。</summary>
        public string SaveFormat { get; set; } = CaptureFormat.Jpeg;

        /// <summary>
        /// ファイル名の並び順。"NameFirst"（保存名_時刻）/ "TimeFirst"（時刻_保存名）。
        /// ここの初期値は「項目を持たない古い設定」を読んだときの値なので NameFirst のままにする。
        /// 新規インストールの既定（TimeFirst）は <see cref="SettingsManager.CreateFreshSettings"/> で入れる。
        /// </summary>
        public string FileNameOrder { get; set; } = CaptureFileNameOrder.NameFirst;

        public bool PlayShutterSound { get; set; } = true;
        // ★追加: シャッター音量 (0.0 ～ 1.0)
        public double ShutterVolume { get; set; } = 1.0;

        /// <summary>常に管理者として起動するか。管理者権限のアプリを常用する人向け。</summary>
        public bool AlwaysRunAsAdmin { get; set; } = false;

        /// <summary>UIテーマ。"System"（OS追従）/ "Light" / "Dark"。</summary>
        public string Theme { get; set; } = "System";

        /// <summary>ユーザー指定のウィンドウアイコン画像パス。空なら埋め込み既定を使う。</summary>
        public string IconPath { get; set; } = "";

        /// <summary>
        /// 初回セットアップウィザードを完了したか（版を持つ前の形式）。判定には <see cref="SetupVersion"/> を使う。
        /// 古い版に戻したときに再表示されないよう、完了時は true も書く。
        /// </summary>
        public bool SetupCompleted { get; set; } = false;

        /// <summary>済ませたセットアップウィザードの版。0 は未実施。<see cref="SetupWizardPlan"/> 参照。</summary>
        public int SetupVersion { get; set; } = 0;

        /// <summary>プレビューの向き。"Horizontal"（下部・全幅）/ "Vertical"（片側・縦長）。</summary>
        public string PreviewOrientation { get; set; } = "Horizontal";

        /// <summary>縦モード時にプレビューを置く側。"Right" / "Left"。</summary>
        public string VerticalPreviewSide { get; set; } = "Right";

        /// <summary>縦横比による自動切替の動作。"Off" / "Prompt"（確認）/ "Force"（強制）。</summary>
        public string PreviewAutoSwitch { get; set; } = "Prompt";

        /// <summary>横モード時に記憶する窓サイズ（null なら既定サイズ）。</summary>
        public double? HorizontalWindowWidth { get; set; } = null;
        public double? HorizontalWindowHeight { get; set; } = null;

        /// <summary>縦モード時に記憶する窓サイズ（null なら既定サイズ）。</summary>
        public double? VerticalWindowWidth { get; set; } = null;
        public double? VerticalWindowHeight { get; set; } = null;

        /// <summary>縦モード時の操作群カラム幅（スプリッターのドラッグ結果。null なら既定幅）。</summary>
        public double? VerticalOperationsWidth { get; set; } = null;

        /// <summary>
        /// ポップアウトウィンドウの位置とサイズ（null なら既定）。閉じたときに保存し、次にポップアウトしたときに使う。
        /// ポップアウトしているかどうか自体は保存しない（起動時は常に本体表示）。
        /// </summary>
        public double? PopoutLeft { get; set; } = null;
        public double? PopoutTop { get; set; } = null;
        public double? PopoutWidth { get; set; } = null;
        public double? PopoutHeight { get; set; } = null;

        /// <summary>ポップアウトウィンドウのボタン行を折りたたんでいるか。</summary>
        public bool PopoutToolbarCollapsed { get; set; } = false;

        /// <summary>オーバーレイの表示。"Off" / "MinimizedOnly" / "Always"（OverlayMode）。</summary>
        public string OverlayMode { get; set; } = SCtoolGui.OverlayMode.Off;

        /// <summary>
        /// オーバーレイを出すモニターのデバイス名（\\.\DISPLAY2 など）。空ならメインモニター。
        /// つながっていないモニターが指定されていればメインに出す。
        /// </summary>
        public string OverlayMonitor { get; set; } = "";

        /// <summary>オーバーレイの表示位置（OverlayPosition）。プリセットか "Custom"（カスタム位置）。</summary>
        public string OverlayPosition { get; set; } = SCtoolGui.OverlayPosition.Default;

        /// <summary>カスタム位置。モニター全体に対する中心点の割合（0〜1）。未設定なら null。</summary>
        public double? OverlayCustomX { get; set; } = null;
        public double? OverlayCustomY { get; set; } = null;

        /// <summary>カスタム位置を設定したときのモニターの縦横比。比が違うモニターでは置いた位置を使わず既定の位置にする。</summary>
        public double? OverlayCustomAspect { get; set; } = null;

        /// <summary>オーバーレイの透明度（%）。0 で不透明（従来の見た目）、上限は OverlayAppearanceLogic.MaxTransparency。</summary>
        public int OverlayTransparency { get; set; } = 0;

        /// <summary>オーバーレイのアイコンの丸の色（"#RRGGBB"）。空なら既定（青紫のグラデーション）。</summary>
        public string OverlayIconColor { get; set; } = "";

        /// <summary>オーバーレイの外側の丸（背景）の色（"#RRGGBB"）。空なら既定（黒）。</summary>
        public string OverlayBackColor { get; set; } = "";

        // ===== 撮影後のプレビュー通知（PreviewToastLogic） =====

        /// <summary>プレビュー通知の表示。"Off" / "MinimizedOnly" / "Always"（PreviewToastMode）。</summary>
        public string PreviewToastMode { get; set; } = SCtoolGui.PreviewToastMode.MinimizedOnly;

        /// <summary>プレビューをポップアウトしているときも通知を出すか。既定はオフ（プレビューが見えているため）。</summary>
        public bool PreviewToastShowWhenPoppedOut { get; set; } = false;

        /// <summary>通知を出すモニター。空ならメイン、"Target" なら撮影したウィンドウのモニター、ほかはデバイス名。</summary>
        public string PreviewToastMonitor { get; set; } = SCtoolGui.PreviewToastMonitor.Target;

        /// <summary>通知の位置（PreviewToastPosition）。プリセットか "Custom"。</summary>
        public string PreviewToastPosition { get; set; } = SCtoolGui.PreviewToastPosition.Default;

        /// <summary>カスタム位置でくっつける端（"Left" / "Top" / "Right" / "Bottom"）。</summary>
        public string PreviewToastCustomEdge { get; set; } = "Right";

        /// <summary>カスタム位置の、端に沿った中心の割合（0〜1）。未設定なら null。</summary>
        public double? PreviewToastCustomAlong { get; set; } = null;

        /// <summary>通知の大きさ。モニターの幅に対する割合（%）。</summary>
        public int PreviewToastSize { get; set; } = PreviewToastLogic.DefaultSizePercent;

        /// <summary>通知の透明度（%）。ポインタを乗せている間は透けさせない。</summary>
        public int PreviewToastTransparency { get; set; } = 0;

        /// <summary>「保存しました」とファイル名を出すか。</summary>
        public bool PreviewToastShowDetails { get; set; } = true;

        /// <summary>通知のまわりに縁を付けるか。</summary>
        public bool PreviewToastShowBorder { get; set; } = true;

        /// <summary>縁の太さ（px）。縁を付けるときだけ使う。</summary>
        public int PreviewToastBorderWidth { get; set; } = PreviewToastLogic.DefaultBorderWidth;

        /// <summary>オーバーレイと重なったとき、端に沿ってずらすか（false なら重ねて出す）。</summary>
        public bool PreviewToastAvoidOverlay { get; set; } = true;

        /// <summary>出し方（PreviewToastAnimation）。</summary>
        public string PreviewToastAnimation { get; set; } = SCtoolGui.PreviewToastAnimation.Slide;

        /// <summary>表示する時間（秒）。</summary>
        public int PreviewToastDuration { get; set; } = 4;

        /// <summary>続けて撮ったとき（PreviewToastBurst）。</summary>
        public string PreviewToastBurst { get; set; } = SCtoolGui.PreviewToastBurst.Replace;

        /// <summary>通知をクリックしたとき（PreviewToastClick）。</summary>
        public string PreviewToastClick { get; set; } = SCtoolGui.PreviewToastClick.OpenImage;

        /// <summary>開発者モードトグルの状態。マーカー解錠時のみ UI から変更でき、通常は false。</summary>
        public bool DeveloperModeEnabled { get; set; } = false;

        /// <summary>更新チェックとバージョン一覧で prerelease を対象にするか。開発者モード用。</summary>
        public bool IncludePrereleases { get; set; } = false;
    }

    public class SettingsManager
    {
        // 開発版は別フォルダ（SCtoolGui-dev）に設定を持ち、リリース版の設定を書き換えない。
        // 初回だけリリース版の設定を引き継ぐ。
        private readonly string _settingsFile;

        /// <summary>読み込めなかった設定ファイルの控えを、まだ残せていないか。残すまでは上書き保存しない。</summary>
        private bool _needsBackup;

        /// <summary>設定ファイルがあるのに読み込めなかったか（初期設定で動いている）。</summary>
        public bool LoadFailed { get; private set; }

        /// <summary>読み込めなかった設定ファイルの控え。残せていなければ null。</summary>
        public string? BackupPath { get; private set; }

        /// <summary>開発者モードのマーカーファイル(developer.key)のパスを解決する。</summary>
        public static string ResolveDeveloperKeyPath(string appDataRoot)
            => Path.Combine(appDataRoot, "SCtoolGui", "developer.key");

        /// <summary>
        /// 設定ファイルの保存先を決める。Velopackはバージョンごとに別フォルダへ
        /// インストールするため、exe隣ではなく %AppData%\SCtoolGui に置く。
        /// 設定がまだ無ければ、<paramref name="seedFolderName"/>（開発版ならリリース版のフォルダ）、
        /// 旧位置（exe隣）の順に探して、最初に見つかった設定を一度だけコピーする。
        /// </summary>
        public static string ResolveSettingsFile(
            string appDataRoot, string legacyDir,
            string folderName = AppIdentity.ReleaseDataFolderName, string? seedFolderName = null)
        {
            string dir = Path.Combine(appDataRoot, folderName);
            Directory.CreateDirectory(dir);
            string newPath = Path.Combine(dir, "cut_settings.json");

            if (!File.Exists(newPath))
            {
                var candidates = new List<string>();
                if (!string.IsNullOrEmpty(seedFolderName))
                    candidates.Add(Path.Combine(appDataRoot, seedFolderName, "cut_settings.json"));
                candidates.Add(Path.Combine(legacyDir, "cut_settings.json"));

                foreach (string source in candidates)
                {
                    if (!File.Exists(source)) continue;
                    try { File.Copy(source, newPath); }
                    catch { /* 引き継げなくても、初期設定で起動はできる */ }
                    break;
                }
            }
            return newPath;
        }

        public AppSettings Current { get; private set; }

        public SettingsManager() : this(ResolveSettingsFile(
            AppIdentity.DataRoot,
            AppDomain.CurrentDomain.BaseDirectory,
            AppIdentity.DataFolderName,
            AppIdentity.IsDevBuild && !AppIdentity.IsUiTest ? AppIdentity.ReleaseDataFolderName : null))
        {
        }

        /// <summary>設定ファイルの場所を指定して作る（テスト用）。</summary>
        public SettingsManager(string settingsFile)
        {
            _settingsFile = settingsFile;
            Current = CreateFreshSettings();
        }

        /// <summary>
        /// 設定ファイルが無いとき（新規インストール）に使う設定。
        /// 既定を変えたいが既存ユーザーには影響させたくない項目は、AppSettings の初期値ではなくここで入れる。
        /// </summary>
        public static AppSettings CreateFreshSettings() => new AppSettings
        {
            SaveDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "SCtool"),
            FileNameOrder = CaptureFileNameOrder.TimeFirst,
        };

        public void Load()
        {
            if (File.Exists(_settingsFile))
            {
                try
                {
                    string json = File.ReadAllText(_settingsFile);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                    if (loaded != null) Current = loaded;
                    else OnLoadFailed();
                }
                catch { OnLoadFailed(); }
            }

            Migrate(Current);
        }

        private void OnLoadFailed()
        {
            LoadFailed = true;
            _needsBackup = true;
            TryBackup();
        }

        /// <summary>
        /// 読み込めなかった設定ファイルを、同じフォルダに控えとして残す。初期設定での保存で、元の内容が失われないようにするため。
        /// 名前は元のファイルの更新日時から決めるので、同じ壊れたファイルを何度読んでも控えは1つで済む。
        /// </summary>
        private bool TryBackup()
        {
            if (!_needsBackup) return true;
            try
            {
                string stamp = File.GetLastWriteTime(_settingsFile).ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                string backup = Path.Combine(Path.GetDirectoryName(_settingsFile)!,
                    $"{Path.GetFileNameWithoutExtension(_settingsFile)}.broken-{stamp}.json");
                if (!File.Exists(backup)) File.Copy(_settingsFile, backup);
                BackupPath = backup;
                _needsBackup = false;
                return true;
            }
            catch
            {
                // 他のアプリがファイルを掴んでいるなど。次に保存するときにもう一度試す
                return false;
            }
        }

        /// <summary>
        /// 旧形式（タイトルをキーにしたカット設定）を Targets へ移行する。
        /// 旧データには実行ファイルパスが無いため、タイトルのみを持つターゲットとして登録し、
        /// 実際にそのウィンドウを捕捉できた時点で exeパスを補完する（TargetRegistry.GetOrAdd）。
        /// 移行は冪等で、既に Targets に存在するものは重複登録しない。
        /// </summary>
        public static void Migrate(AppSettings settings)
        {
            if (settings == null) return;

            settings.Targets ??= new List<TargetInfo>();

            // 版を持つ前にウィザードを済ませた人は、当時の区画（ショートカットと保存先）を済ませた扱いにする
            if (settings.SetupCompleted && settings.SetupVersion < SetupWizardPlan.LegacyCompletedVersion)
                settings.SetupVersion = SetupWizardPlan.LegacyCompletedVersion;

            if (settings.CutSettings != null)
            {
                foreach (var (title, topCut) in settings.CutSettings)
                {
                    if (string.IsNullOrEmpty(title)) continue;

                    var existing = TargetRegistry.Find(settings.Targets, executablePath: null, title: title);
                    if (existing != null) continue;

                    settings.Targets.Add(new TargetInfo
                    {
                        ExecutablePath = "",
                        LastKnownTitle = title,
                        DisplayName = title,
                        TopCut = topCut,
                    });
                }

                // 移行元は消さずに残す。旧バージョンで開き直した場合に設定が失われないようにするため。
            }

            if (string.IsNullOrEmpty(settings.LastSelectedTargetKey) && !string.IsNullOrEmpty(settings.LastSelectedWindow))
            {
                var last = TargetRegistry.Find(settings.Targets, executablePath: null, title: settings.LastSelectedWindow);

                // 旧データにカット設定が無かったウィンドウも、選択状態は復元できるようにする
                last ??= TargetRegistry.GetOrAdd(settings.Targets, "", settings.LastSelectedWindow);

                settings.LastSelectedTargetKey = last.Key;
            }
        }

        public bool Save()
        {
            if (!TryBackup()) return false;
            try
            {
                // 書き込みの途中で落ちても元の設定が壊れないよう、別のファイルに書き終えてから置き換える
                string temp = _settingsFile + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(Current));
                File.Move(temp, _settingsFile, overwrite: true);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}