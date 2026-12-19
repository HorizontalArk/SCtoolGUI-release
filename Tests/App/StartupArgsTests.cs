using SCtoolGui;

namespace SCtoolGui.Tests
{
    public class StartupArgsTests
    {
        [Theory]
        [InlineData(true, "SCtoolGui.exe", true)]
        [InlineData(false, "SCtoolGui.exe", false)]
        [InlineData(true, "SCtoolGui.exe --keep-target", false)]
        [InlineData(false, "SCtoolGui.exe --keep-target", false)]
        public void 設定がオンで引き継ぎの指示が無いときだけ対象を外す(bool setting, string commandLine, bool expected)
            => Assert.Equal(expected, StartupArgs.ShouldClearTarget(setting, commandLine.Split(' ')));
    }
}
