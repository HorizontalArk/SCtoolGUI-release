using System;
using System.IO;

namespace SCtoolGui
{
    /// <summary>
    /// フォルダボタンで開く場所を決める純粋ロジック。
    /// 登録名のフォルダに分ける設定のときだけ「アプリのフォルダ」と「親フォルダ（保存先フォルダ）」の2つがあり、
    /// 分けない設定では保存先フォルダ1つだけになる（選ぶものが無いので▽も出さない）。
    /// </summary>
    public static class SaveFolderResolver
    {
        /// <summary>選択中のアプリのフォルダ。分けない設定、または対象が未選択なら null。</summary>
        public static string? AppFolder(string baseDir, bool perAppFolder, string? folderName)
            => perAppFolder && !string.IsNullOrEmpty(folderName) ? Path.Combine(baseDir, folderName) : null;

        /// <summary>ボタン本体で開く場所。アプリのフォルダがまだ無ければ親フォルダを開く。</summary>
        public static string DefaultToOpen(string baseDir, string? appFolder, Func<string, bool> exists)
            => appFolder != null && exists(appFolder) ? appFolder : baseDir;
    }
}
