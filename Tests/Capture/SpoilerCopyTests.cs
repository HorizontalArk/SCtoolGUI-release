using System.IO;

namespace SCtoolGui.Tests
{
    public sealed class SpoilerCopyTests : IDisposable
    {
        private static readonly DateTime Now = new(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        private readonly string _root = Directory.CreateTempSubdirectory("sctool_test_").FullName;
        private string Folder => Path.Combine(_root, "spoiler");

        public void Dispose() => Directory.Delete(_root, recursive: true);

        private string CreateSource(string name, string content)
        {
            string path = Path.Combine(_root, name);
            File.WriteAllText(path, content);
            return path;
        }

        [Fact]
        public void 名前の頭にSPOILERを付けた複製を作り元の画像は変えない()
        {
            string source = CreateSource("a.png", "A");
            string copy = SpoilerCopy.Create(source, Folder, Now);

            Assert.Equal("SPOILER_a.png", Path.GetFileName(copy));
            Assert.Equal("A", File.ReadAllText(copy));
            Assert.Equal("A", File.ReadAllText(source));
            Assert.Equal(Now, File.GetCreationTimeUtc(copy));
        }

        [Fact]
        public void 貼り付け先が複製を開いていても同じ画像をもう一度コピーできる()
        {
            string source = CreateSource("a.png", "A");
            string copy = SpoilerCopy.Create(source, Folder, Now);
            using var opened = new FileStream(copy, FileMode.Open, FileAccess.Read, FileShare.Read);

            Assert.Equal(copy, SpoilerCopy.Create(source, Folder, Now.AddHours(1)));
            Assert.Equal(Now.AddHours(1), File.GetCreationTimeUtc(copy));
        }

        [Fact]
        public void 同じ名前でも中身が違えば作り直す()
        {
            string source = CreateSource("a.png", "A");
            SpoilerCopy.Create(source, Folder, Now);
            File.WriteAllText(source, "別の画像");

            Assert.Equal("別の画像", File.ReadAllText(SpoilerCopy.Create(source, Folder, Now)));
        }

        [Fact]
        public void 削除した画像の複製だけを消す()
        {
            string a = CreateSource("a.png", "A"), b = CreateSource("b.png", "B");
            string copyA = SpoilerCopy.Create(a, Folder, Now), copyB = SpoilerCopy.Create(b, Folder, Now);

            SpoilerCopy.Delete(a, Folder);
            SpoilerCopy.Delete(a, Folder); // 複製が無くても失敗しない

            Assert.False(File.Exists(copyA));
            Assert.True(File.Exists(copyB));
            Assert.True(File.Exists(a));
        }

        [Fact]
        public void 古い複製だけを消し関係のないファイルは残す()
        {
            string old = SpoilerCopy.Create(CreateSource("old.png", "O"), Folder, Now - SpoilerCopy.KeepDuration);
            string recent = SpoilerCopy.Create(CreateSource("new.png", "N"), Folder, Now - SpoilerCopy.KeepDuration + TimeSpan.FromMinutes(1));
            string other = Path.Combine(Folder, "other.png");
            File.WriteAllText(other, "");
            File.SetCreationTimeUtc(other, Now.AddDays(-30));

            SpoilerCopy.DeleteOld(Folder, Now, ex => Assert.Fail(ex.Message));

            Assert.False(File.Exists(old));
            Assert.True(File.Exists(recent));
            Assert.True(File.Exists(other));
        }

        [Fact]
        public void 消せない複製があっても残りを消して失敗を知らせる()
        {
            string locked = SpoilerCopy.Create(CreateSource("1.png", "1"), Folder, Now.AddDays(-2));
            string old = SpoilerCopy.Create(CreateSource("2.png", "2"), Folder, Now.AddDays(-2));
            int errors = 0;
            using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
                SpoilerCopy.DeleteOld(Folder, Now, _ => errors++);

            Assert.Equal(1, errors);
            Assert.False(File.Exists(old));
        }

        [Fact]
        public void フォルダが無ければ何もしない()
            => SpoilerCopy.DeleteOld(Folder, Now, ex => Assert.Fail(ex.Message));
    }
}
