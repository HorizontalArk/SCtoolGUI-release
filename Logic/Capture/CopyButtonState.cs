namespace SCtoolGui
{
    /// <summary>
    /// コピーボタン本体の有効/無効を、既定のコピー対象と保存画像の有無から決める純粋ロジック。
    ///
    /// コピーボタン本体は「既定のコピー対象(<see cref="AppSettings.CopySource"/>)」に従って動く。
    /// 既定が LastSaved（最後に保存した画像）のときだけ保存画像が必要で、無ければ実行できない。
    /// プレビュー系は保存画像が無くても動く。ただし FreshPreview はその場で撮り直すので、対象の指定が必要。
    /// </summary>
    public static class CopyButtonState
    {
        /// <summary>
        /// コピーボタン本体を有効にすべきか。
        /// LastSaved は保存画像が、FreshPreview は対象の指定が無ければ false。
        /// </summary>
        public static bool IsMainCopyEnabled(CopyTarget defaultTarget, bool hasLastCapture, bool hasTarget)
            => defaultTarget switch
            {
                CopyTarget.LastSaved => hasLastCapture,
                CopyTarget.FreshPreview => hasTarget,
                _ => true,
            };
    }
}
