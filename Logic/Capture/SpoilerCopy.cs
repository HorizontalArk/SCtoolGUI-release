using System;
using System.IO;

namespace SCtoolGui
{
    /// <summary>
    /// ネタバレ用の名前（SPOILER_元のファイル名）を付けた複製を、一時フォルダに作る・消す。
    /// クリップボードに載るのはファイルのパスだけで、名前だけを差し替えられないため、複製を使う。
    /// </summary>
    public static class SpoilerCopy
    {
        /// <summary>Discord が添付ファイルをネタバレ扱いにする、ファイル名の頭。</summary>
        public const string Prefix = "SPOILER_";

        /// <summary>
        /// 複製を残しておく時間。コピー直後や次の撮影で消すと、あとから貼り付けたり、
        /// 貼り付けたまま送信を待っているアプリが読めなくなるため、長めに残す。
        /// </summary>
        public static readonly TimeSpan KeepDuration = TimeSpan.FromDays(1);

        public static string PathFor(string sourcePath, string folder)
            => Path.Combine(folder, Prefix + Path.GetFileName(sourcePath));

        /// <summary>複製を用意してパスを返す。同じ画像の複製が既にあれば、作り直さずに使う。</summary>
        public static string Create(string sourcePath, string folder, DateTime nowUtc)
        {
            Directory.CreateDirectory(folder);
            string path = PathFor(sourcePath, folder);
            // 貼り付け先のアプリが前の複製を開いていると上書きできないため、中身が同じなら触らない
            if (!IsSameImage(sourcePath, path)) File.Copy(sourcePath, path, overwrite: true);
            // 更新日時は元の画像から引き継がれるので、複製した時刻は作成日時に残す
            File.SetCreationTimeUtc(path, nowUtc);
            return path;
        }

        /// <summary>元の画像に対応する複製を消す。無ければ何もしない。</summary>
        public static void Delete(string sourcePath, string folder)
        {
            string path = PathFor(sourcePath, folder);
            if (File.Exists(path)) File.Delete(path);
        }

        /// <summary>古い複製を消す。1つ消せなくても残りは続け、失敗は <paramref name="onError"/> に渡す。</summary>
        public static void DeleteOld(string folder, DateTime nowUtc, Action<Exception> onError)
        {
            try
            {
                if (!Directory.Exists(folder)) return;
                // アプリが作ったものだけを対象にするため、名前で絞り、下の階層は見ない
                foreach (string path in Directory.GetFiles(folder, Prefix + "*"))
                {
                    try
                    {
                        if (nowUtc - File.GetCreationTimeUtc(path) >= KeepDuration) File.Delete(path);
                    }
                    catch (Exception ex) { onError(ex); }
                }
            }
            catch (Exception ex) { onError(ex); }
        }

        private static bool IsSameImage(string sourcePath, string copyPath)
        {
            var source = new FileInfo(sourcePath);
            var copy = new FileInfo(copyPath);
            return copy.Exists && copy.Length == source.Length && copy.LastWriteTimeUtc == source.LastWriteTimeUtc;
        }
    }
}
