using System.Collections.Generic;
using System.Linq;

namespace SCtoolGui
{
    /// <summary>初回セットアップウィザードの区画。どの版で加えたかを <see cref="SetupWizardPlan"/> が持つ。</summary>
    public enum SetupSection
    {
        /// <summary>デスクトップ・スタートメニューのショートカット作成。</summary>
        Shortcuts,
        /// <summary>画像の保存先と、アプリごとのフォルダ分け。</summary>
        SaveLocation,
        /// <summary>保存形式（JPEG/PNG）とファイル名の並び順。</summary>
        FileName,
        /// <summary>撮影ホットキー。</summary>
        Hotkey,
        /// <summary>テーマとプレビューの向き。</summary>
        Appearance,
        /// <summary>オーバーレイの表示のしかた。</summary>
        Overlay,
        /// <summary>撮影後のプレビュー通知を出すか（いつ出すか）。</summary>
        PreviewToast,
    }

    /// <summary>
    /// 初回セットアップウィザードの版と、どの区画を見せるかを決める純粋ロジック。
    /// ウィザードに区画を足したら <see cref="CurrentVersion"/> を1つ上げ、足した区画をその版で登録する。
    /// 済ませた版が古い既存ユーザーには、その後に足した区画だけを見せる。
    /// </summary>
    public static class SetupWizardPlan
    {
        /// <summary>今のウィザードの版。区画を足したら上げる（上げ忘れはテストで検出する）。</summary>
        public const int CurrentVersion = 3;

        /// <summary>
        /// 旧形式（SetupCompleted=true だけを持つ設定）を読み替える版。
        /// 版を持つ前のウィザードはショートカットと保存先だけだった。
        /// </summary>
        public const int LegacyCompletedVersion = 1;

        /// <summary>各区画を加えた版。表示順もこの並び。</summary>
        public static readonly IReadOnlyList<(SetupSection Section, int AddedIn)> Sections = new[]
        {
            (SetupSection.Shortcuts, 1),
            (SetupSection.SaveLocation, 1),
            (SetupSection.FileName, 2),
            (SetupSection.Hotkey, 2),
            (SetupSection.Appearance, 2),
            (SetupSection.Overlay, 2),
            (SetupSection.PreviewToast, 3),
        };

        /// <summary>
        /// ウィザードを出すべきか。済ませた版が今より古く、かつ Velopack インストール済みのときだけ出す
        /// （ポータブル版・開発実行ではショートカット作成が無意味なため出さない）。
        /// </summary>
        public static bool ShouldShow(int completedVersion, bool isInstalled)
            => isInstalled && completedVersion < CurrentVersion;

        /// <summary>済ませた版より後に加えた区画を、表示順で返す。未実施(0)なら全区画。</summary>
        public static IReadOnlyList<SetupSection> SectionsToShow(int completedVersion)
            => Sections.Where(s => s.AddedIn > completedVersion).Select(s => s.Section).ToList();

        /// <summary>一度ウィザードを済ませた人に、増えた区画だけを見せる回か。</summary>
        public static bool IsFollowUp(int completedVersion) => completedVersion > 0;
    }
}
