namespace SCtoolGui
{
    /// <summary>クリップボードにコピーする対象の種別。</summary>
    public enum CopyTarget
    {
        /// <summary>撮影前の確認用に表示している一時プレビュー画像（既に取得済みのもの）。</summary>
        TempPreview,
        /// <summary>直近に撮影・保存した本番画像。</summary>
        LastSaved,
        /// <summary>その場で一時プレビューを撮り直し、その最新画像を対象にする。</summary>
        FreshPreview,
    }

    /// <summary>
    /// コピー対象の種別と各画像の存在状況から、実際にコピーすべきパスを決める。
    /// ファイル存在判定は呼び出し側で行い、結果だけ渡すことで純粋関数に保つ。
    /// </summary>
    public static class CopyTargetResolver
    {
        /// <summary>
        /// 指定した対象に対応するパスを返す。対象が存在しない場合は null。
        /// </summary>
        public static string? Resolve(
            CopyTarget target,
            string tempPreviewPath, bool tempPreviewExists,
            string lastSavedPath, bool lastSavedExists)
        {
            return target switch
            {
                CopyTarget.TempPreview => tempPreviewExists ? tempPreviewPath : null,
                CopyTarget.LastSaved => lastSavedExists ? lastSavedPath : null,
                _ => null,
            };
        }

        /// <summary>
        /// 画像と一緒にファイルとしても載せるか。一時プレビューは同じファイルを上書きして使い回すため、
        /// 後から貼ると別の画像になりうる。そのため保存済みの画像だけを対象にする。
        /// </summary>
        public static bool ShouldIncludeFile(CopyTarget target, bool copyAsFileToo)
            => copyAsFileToo && target == CopyTarget.LastSaved;

        /// <summary>ネタバレ用の名前でコピーするか。一時プレビューは元のファイル名が無いため対象にしない。</summary>
        public static bool ShouldUseSpoilerName(CopyTarget target, bool requested, bool always)
            => (requested || always) && target == CopyTarget.LastSaved;

        /// <summary>設定文字列を種別に変換する。未知の値は LastSaved 扱い。</summary>
        public static CopyTarget Parse(string source)
            => source switch
            {
                "TempPreview" => CopyTarget.TempPreview,
                "FreshPreview" => CopyTarget.FreshPreview,
                _ => CopyTarget.LastSaved,
            };
    }
}
