using SCtoolGui;

namespace SCtoolGui.Tests
{
    public class SaveFolderResolverTests
    {
        private const string Base = @"C:\base";

        [Fact]
        public void 分ける設定ならアプリのフォルダは保存先の下の登録名()
        {
            Assert.Equal(@"C:\base\Game", SaveFolderResolver.AppFolder(Base, perAppFolder: true, "Game"));
        }

        [Fact]
        public void 分けない設定ならアプリのフォルダは無い()
        {
            Assert.Null(SaveFolderResolver.AppFolder(Base, perAppFolder: false, "Game"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void 対象が未選択ならアプリのフォルダは無い(string? name)
        {
            Assert.Null(SaveFolderResolver.AppFolder(Base, perAppFolder: true, name));
        }

        [Fact]
        public void ボタン本体はアプリのフォルダがあればそこを開く()
        {
            Assert.Equal(@"C:\base\Game", SaveFolderResolver.DefaultToOpen(Base, @"C:\base\Game", _ => true));
        }

        [Fact]
        public void ボタン本体はアプリのフォルダがまだ無ければ親を開く()
        {
            Assert.Equal(Base, SaveFolderResolver.DefaultToOpen(Base, @"C:\base\Game", _ => false));
        }

        [Fact]
        public void ボタン本体は分けない設定なら保存先を開く()
        {
            Assert.Equal(Base, SaveFolderResolver.DefaultToOpen(Base, null, _ => true));
        }
    }
}
