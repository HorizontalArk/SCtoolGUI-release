using System;
using System.Collections.Generic;
using System.IO;
using SCtoolGui;

namespace SCtoolGui.Tests
{
    public class FolderRenamePlannerTests
    {
        private static Func<string,bool> ExistsIn(params string[] paths)
        {
            var set = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
            return p => set.Contains(p);
        }

        [Fact]
        public void フォルダ分けOFFなら移動しない()
        {
            var plan = FolderRenamePlanner.Plan(@"C:\base", "旧", "新", perAppFolder: false, ExistsIn());
            Assert.Equal(FolderRenameAction.NoMove, plan.Action);
        }

        [Fact]
        public void 旧フォルダが無ければ移動しない()
        {
            var plan = FolderRenamePlanner.Plan(@"C:\base", "旧", "新", perAppFolder: true, ExistsIn());
            Assert.Equal(FolderRenameAction.NoMove, plan.Action);
        }

        [Fact]
        public void 旧のみ存在すれば移動()
        {
            string old = Path.Combine(@"C:\base", FileNameUtil.ToSafeName("旧"));
            var plan = FolderRenamePlanner.Plan(@"C:\base", "旧", "新", perAppFolder: true, ExistsIn(old));
            Assert.Equal(FolderRenameAction.Move, plan.Action);
            Assert.Equal(old, plan.OldPath);
            Assert.Equal(Path.Combine(@"C:\base", FileNameUtil.ToSafeName("新")), plan.NewPath);
        }

        [Fact]
        public void 新も存在すれば衝突スキップ()
        {
            string old = Path.Combine(@"C:\base", FileNameUtil.ToSafeName("旧"));
            string neu = Path.Combine(@"C:\base", FileNameUtil.ToSafeName("新"));
            var plan = FolderRenamePlanner.Plan(@"C:\base", "旧", "新", perAppFolder: true, ExistsIn(old, neu));
            Assert.Equal(FolderRenameAction.ConflictSkip, plan.Action);
        }

        [Fact]
        public void 安全名が同一なら移動しない()
        {
            string old = Path.Combine(@"C:\base", FileNameUtil.ToSafeName("a/b"));
            // "a/b" と "a:b" は安全名が同じ "a_b"
            var plan = FolderRenamePlanner.Plan(@"C:\base", "a/b", "a:b", perAppFolder: true, ExistsIn(old));
            Assert.Equal(FolderRenameAction.NoMove, plan.Action);
        }

        private static readonly FolderRenamePlan MovePlan =
            new(FolderRenameAction.Move, @"C:\base\旧", @"C:\base\新");

        [Theory]
        [InlineData(@"C:\base\旧\a.jpg", @"C:\base\新\a.jpg")]
        [InlineData(@"C:\BASE\旧\a.jpg", @"C:\base\新\a.jpg")]
        [InlineData(@"C:/base/旧/a.jpg", @"C:\base\新\a.jpg")]
        [InlineData(@"C:\base\旧\sub\a.jpg", @"C:\base\新\sub\a.jpg")]
        public void 移動済みなら移動先を指す(string file, string expected)
        {
            Assert.Equal(expected, FolderRenamePlanner.LocateAfterRename(file, MovePlan, ExistsIn(expected)));
        }

        [Fact]
        public void 移動を断った場合や失敗した場合は元のパスのまま()
        {
            string file = @"C:\base\旧\a.jpg";
            Assert.Equal(file, FolderRenamePlanner.LocateAfterRename(file, MovePlan, ExistsIn(file)));
        }

        [Theory]
        [InlineData(FolderRenameAction.NoMove)]
        [InlineData(FolderRenameAction.ConflictSkip)]
        public void 移動しない計画なら元のパスのまま(FolderRenameAction action)
        {
            // 衝突した移動先に同名のファイルがあっても、別の画像なので指さない
            string file = @"C:\base\旧\a.jpg";
            var plan = new FolderRenamePlan(action, @"C:\base\旧", @"C:\base\新");
            Assert.Equal(file, FolderRenamePlanner.LocateAfterRename(file, plan, ExistsIn(@"C:\base\新\a.jpg")));
        }

        [Theory]
        [InlineData("")]
        [InlineData(@"C:\base\旧2\a.jpg")] // 前方一致だけでは同じフォルダとみなさない
        [InlineData(@"C:\base\別\a.jpg")]
        [InlineData(@"C:\base\旧\消えた.jpg")]
        public void 移動したフォルダの外や見つからない画像は元のパスのまま(string file)
        {
            Assert.Equal(file, FolderRenamePlanner.LocateAfterRename(file, MovePlan, ExistsIn(@"C:\base\新\a.jpg")));
        }
    }
}
