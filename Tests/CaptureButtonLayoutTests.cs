using SCtoolGui;

namespace SCtoolGui.Tests
{
    public class CaptureButtonLayoutTests
    {
        [Theory]
        // 文字 200 ＋ ホットキー 130
        [InlineData(400, CaptureButtonLabel.Full)]
        [InlineData(330, CaptureButtonLabel.Full)]      // ちょうど収まる
        [InlineData(329, CaptureButtonLabel.NoHotkey)]
        [InlineData(200, CaptureButtonLabel.NoHotkey)]  // 文字だけならちょうど収まる
        [InlineData(199, CaptureButtonLabel.Short)]
        [InlineData(0, CaptureButtonLabel.Short)]
        public void 幅に収まる表示を選ぶ(double available, CaptureButtonLabel expected)
        {
            Assert.Equal(expected, CaptureButtonLayout.Decide(available, 200, 130));
        }
    }
}
