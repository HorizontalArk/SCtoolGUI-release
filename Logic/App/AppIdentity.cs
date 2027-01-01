using System;
using System.IO;

namespace SCtoolGui
{
    /// <summary>
    /// リリース版と開発版（Debug ビルド）を同時に起動できるよう、両者で衝突する識別子をまとめる。
    /// 開発版は単一起動の Mutex 名・設定フォルダ・一時ファイル名・ウィンドウタイトルを別にする。
    /// 開発版かどうかは本体プロジェクトの Debug 構成でだけ定義される SCTOOL_DEV で決まる
    /// （テストプロジェクトでは未定義なので、テストはリリース版の値で動く）。
    /// </summary>
    public static class AppIdentity
    {
#if SCTOOL_DEV
        public static readonly bool IsDevBuild = true;
#else
        public static readonly bool IsDevBuild = false;
#endif

        /// <summary>
        /// 画面テスト（UiTests）用のビルドか。普段の設定・起動中の SCtool に触れないよう、設定の置き場所と名前を別にする。
        /// UiTest 構成でだけ定義される SCTOOL_UITEST で決まる。配布用・開発用のビルドには影響しない。
        /// </summary>
#if SCTOOL_UITEST
        public static readonly bool IsUiTest = true;
#else
        public static readonly bool IsUiTest = false;
#endif

        private const string UiTestName = "SCtoolGui-uitest";

        /// <summary>設定フォルダを置く場所。普段は %AppData%、画面テストでは一時フォルダ。</summary>
        public static string DataRoot => IsUiTest
            ? Path.Combine(Path.GetTempPath(), UiTestName)
            : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        public const string ReleaseDataFolderName = "SCtoolGui";
        public const string DevDataFolderName = "SCtoolGui-dev";

        public const string ReleaseMainWindowTitle = "SCtool";
        public const string DevMainWindowTitle = "SCtool (開発版)";

        /// <summary>%AppData% 配下の設定フォルダ名。</summary>
        public static string DataFolderName => DataFolderNameFor(IsDevBuild);

        /// <summary>メインウィンドウのタイトル。既存インスタンスを探すのにも使う。</summary>
        public static string MainWindowTitle => IsUiTest ? UiTestName : MainWindowTitleFor(IsDevBuild);

        /// <summary>単一起動ガードの Mutex 名。リリース版の値は既存バージョンとの互換のため変えない。</summary>
        public static string SingleInstanceMutexName
            => IsUiTest ? "SCtoolGui_SingleInstance_v1_UiTest" : IsDevBuild ? "SCtoolGui_SingleInstance_v1_Dev" : "SCtoolGui_SingleInstance_v1";

        /// <summary>%TEMP% に置く一時プレビュー画像のファイル名の頭。</summary>
        public static string TempFilePrefix => IsUiTest ? "SCtool-uitest" : IsDevBuild ? "SCtool-dev" : "SCtool";

        /// <summary>ネタバレ用の名前を付けた複製（<see cref="SpoilerCopy"/>）を置くフォルダ。</summary>
        public static string SpoilerCopyFolder => Path.Combine(Path.GetTempPath(), TempFilePrefix + "_spoiler");

        public static string DataFolderNameFor(bool isDev)
            => isDev ? DevDataFolderName : ReleaseDataFolderName;

        public static string MainWindowTitleFor(bool isDev)
            => isDev ? DevMainWindowTitle : ReleaseMainWindowTitle;
    }
}
