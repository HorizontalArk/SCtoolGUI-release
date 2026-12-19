using System.IO;
using SCtoolGui;

namespace SCtoolGui.Tests
{
    /// <summary>設定ファイルが壊れていても、元の内容を失わないことの検証。</summary>
    public sealed class SettingsLoadFailureTests : IDisposable
    {
        private const string Broken = "{\"HotkeyKey\":83,";

        private readonly string _dir = Directory.CreateTempSubdirectory("sctool_test_").FullName;
        private string SettingsFile => Path.Combine(_dir, "cut_settings.json");
        private string[] Backups => Directory.GetFiles(_dir, "*.broken-*.json");

        public void Dispose() => Directory.Delete(_dir, recursive: true);

        [Theory]
        [InlineData(Broken)]
        [InlineData("")]
        [InlineData("null")]
        public void 壊れた設定は控えを残してから初期設定で上書きする(string content)
        {
            File.WriteAllText(SettingsFile, content);
            var manager = new SettingsManager(SettingsFile);

            manager.Load();

            Assert.True(manager.LoadFailed);
            Assert.Equal(content, File.ReadAllText(manager.BackupPath!));
            Assert.True(manager.Save());
            Assert.Equal(content, File.ReadAllText(manager.BackupPath!));
            Assert.False(Reload().LoadFailed);
        }

        [Fact]
        public void 同じ壊れたファイルを何度読んでも控えは1つ()
        {
            File.WriteAllText(SettingsFile, Broken);

            Reload();
            Reload();

            Assert.Single(Backups);
        }

        [Fact]
        public void 控えを残せないうちは元のファイルを上書きしない()
        {
            File.WriteAllText(SettingsFile, Broken);
            var manager = new SettingsManager(SettingsFile);

            using (new FileStream(SettingsFile, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                manager.Load();
                Assert.True(manager.LoadFailed);
                Assert.Null(manager.BackupPath);
                Assert.False(manager.Save());
            }

            Assert.Equal(Broken, File.ReadAllText(SettingsFile));
            Assert.True(manager.Save());
            Assert.Equal(Broken, File.ReadAllText(Assert.Single(Backups)));
        }

        [Fact]
        public void 正常な設定では控えも一時ファイルも作らない()
        {
            var manager = new SettingsManager(SettingsFile);
            manager.Load();
            manager.Current.HotkeyKey = 83;
            Assert.True(manager.Save());

            var reloaded = Reload();

            Assert.False(reloaded.LoadFailed);
            Assert.Equal(83u, reloaded.Current.HotkeyKey);
            Assert.Equal(SettingsFile, Assert.Single(Directory.GetFiles(_dir)));
        }

        private SettingsManager Reload()
        {
            var manager = new SettingsManager(SettingsFile);
            manager.Load();
            return manager;
        }
    }
}
