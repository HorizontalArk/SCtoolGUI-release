using Xunit;

namespace SCtoolGui.Tests
{
    public class PopoutCloseLogicTests
    {
        [Theory]
        [InlineData(0x0112, 0xF060, 0, true)]         // タスクバー
        [InlineData(0x0112, 0xF063, 0, true)]         // 下位4ビットは無視する
        [InlineData(0x0112, 0xF060, 0x40FCA5, false)] // タイトルバーの ×（マウスの位置が入る）
        [InlineData(0x0112, 0xF020, 0, false)]        // 最小化
        [InlineData(0x0010, 0xF060, 0, false)]        // WM_SYSCOMMAND ではない
        public void タスクバーからの閉じる指示だけを見分ける(int msg, long wParam, long lParam, bool expected)
            => Assert.Equal(expected, PopoutCloseLogic.IsTaskbarClose(msg, wParam, lParam));
    }
}
