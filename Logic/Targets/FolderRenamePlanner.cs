using System;
using System.IO;

namespace SCtoolGui
{
    public enum FolderRenameAction { NoMove, Move, ConflictSkip }

    public record FolderRenamePlan(FolderRenameAction Action, string? OldPath, string? NewPath);

    /// <summary>
    /// 名前変更時に、旧名の画像フォルダを新名へ移動すべきか判定する純粋ロジック。
    /// アプリごとフォルダ分けが有効で、旧フォルダが在り、新フォルダが未作成のときだけ移動する。
    /// </summary>
    public static class FolderRenamePlanner
    {
        public static FolderRenamePlan Plan(
            string baseDir, string oldName, string newName, bool perAppFolder, Func<string, bool> exists)
        {
            if (!perAppFolder)
                return new FolderRenamePlan(FolderRenameAction.NoMove, null, null);

            string oldSafe = FileNameUtil.ToSafeName(oldName);
            string newSafe = FileNameUtil.ToSafeName(newName);
            if (string.Equals(oldSafe, newSafe, StringComparison.OrdinalIgnoreCase))
                return new FolderRenamePlan(FolderRenameAction.NoMove, null, null);

            string oldPath = Path.Combine(baseDir, oldSafe);
            string newPath = Path.Combine(baseDir, newSafe);

            if (!exists(oldPath))
                return new FolderRenamePlan(FolderRenameAction.NoMove, null, null);
            if (exists(newPath))
                return new FolderRenamePlan(FolderRenameAction.ConflictSkip, oldPath, newPath);

            return new FolderRenamePlan(FolderRenameAction.Move, oldPath, newPath);
        }

        /// <summary>
        /// 名前変更の後に、ファイルが今ある場所を返す。
        /// フォルダごと移動していれば移動先のパス、移動していなければ（移動しない選択、フォルダ分けOFF、
        /// 移動先が既にある、移動の失敗、別フォルダの画像）元のパスをそのまま返す。
        /// 予定ではなく実際のファイルの有無で決めるので、移動したかどうかを呼び出し側で区別しなくてよい。
        /// </summary>
        public static string LocateAfterRename(string filePath, FolderRenamePlan plan, Func<string, bool> fileExists)
        {
            if (string.IsNullOrEmpty(filePath) || plan.Action != FolderRenameAction.Move
                || plan.OldPath == null || plan.NewPath == null) return filePath;

            // 元の場所に残っているなら移動していない
            if (fileExists(filePath)) return filePath;

            // 区切り文字の違いや末尾の区切りの有無に左右されないよう、正規化してから比べる
            string prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(plan.OldPath)) + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(filePath);
            if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return filePath;

            string moved = Path.Combine(plan.NewPath, full.Substring(prefix.Length));
            return fileExists(moved) ? moved : filePath;
        }
    }
}
