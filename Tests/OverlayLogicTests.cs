using System.Text.Json;
using SCtoolGui;

namespace SCtoolGui.Tests
{
    public class OverlayLogicTests
    {
        [Fact]
        public void 既定はオフで右上()
        {
            var s = new AppSettings();
            Assert.Equal(OverlayMode.Off, s.OverlayMode);
            Assert.Equal(OverlayPosition.TopRight, s.OverlayPosition);
            Assert.False(s.PopoutToolbarCollapsed);
        }

        [Fact]
        public void ポップアウトとオーバーレイの設定はシリアライズ往復で保持される()
        {
            var s = new AppSettings
            {
                PopoutLeft = 10, PopoutTop = 20, PopoutWidth = 400, PopoutHeight = 300,
                PopoutToolbarCollapsed = true,
                OverlayMode = OverlayMode.Always,
                OverlayPosition = OverlayPosition.BottomLeft,
            };
            var back = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(s))!;
            Assert.Equal(400, back.PopoutWidth);
            Assert.True(back.PopoutToolbarCollapsed);
            Assert.Equal(OverlayMode.Always, back.OverlayMode);
            Assert.Equal(OverlayPosition.BottomLeft, back.OverlayPosition);
        }

        [Theory]
        // mode, poppedOut, mainMin, popoutMin, expected
        [InlineData("Off", false, true, false, false)]
        [InlineData("Off", true, true, true, false)]
        [InlineData("Always", false, false, false, true)]
        [InlineData("Always", true, false, false, true)]
        [InlineData("MinimizedOnly", false, false, false, false)]
        [InlineData("MinimizedOnly", false, true, false, true)]
        [InlineData("MinimizedOnly", true, true, false, false)] // ポップアウト中に本体だけ最小化しても出さない
        [InlineData("MinimizedOnly", true, false, true, true)]
        [InlineData("不明な値", false, true, false, false)]
        public void 表示判定(string mode, bool poppedOut, bool mainMin, bool popoutMin, bool expected)
        {
            Assert.Equal(expected, OverlayLogic.ShouldShow(mode, poppedOut, mainMin, popoutMin));
        }

        [Fact]
        public void 戻す先はポップアウト中ならポップアウトウィンドウ()
        {
            Assert.Equal(OverlayRestoreTarget.Popout, OverlayLogic.RestoreTarget(poppedOut: true));
            Assert.Equal(OverlayRestoreTarget.Main, OverlayLogic.RestoreTarget(poppedOut: false));
        }

        [Theory]
        [InlineData("TopLeft", 12, 12)]
        [InlineData("TopCenter", 450, 12)]
        [InlineData("TopRight", 888, 12)]
        [InlineData("BottomLeft", 12, 948)]
        [InlineData("BottomRight", 888, 948)]
        [InlineData("不明な値", 888, 12)]
        public void 作業領域内に配置する(string position, double left, double top)
        {
            // 作業領域 1000x1000、オーバーレイ 100x40、余白 12
            var (l, t) = OverlayLogic.Place(position, 0, 0, 1000, 1000, 100, 40, 12);
            Assert.Equal(left, l);
            Assert.Equal(top, t);
        }

        [Fact]
        public void 右寄せは幅が広がっても右端が動かない()
        {
            var (narrow, _) = OverlayLogic.Place("TopRight", 0, 0, 1000, 1000, 40, 40, 12);
            var (wide, _) = OverlayLogic.Place("TopRight", 0, 0, 1000, 1000, 200, 40, 12);
            Assert.Equal(narrow + 40, wide + 200);
        }

        [Fact]
        public void 作業領域の原点がずれていても反映する()
        {
            var (l, t) = OverlayLogic.Place("TopLeft", -1920, 40, 1920, 1000, 100, 40, 12);
            Assert.Equal(-1908, l);
            Assert.Equal(52, t);
        }

        [Theory]
        [InlineData("TopRight", true)]
        [InlineData("BottomRight", true)]
        [InlineData("TopLeft", false)]
        [InlineData("TopCenter", false)]
        public void 右寄せ判定(string position, bool expected)
        {
            Assert.Equal(expected, OverlayPosition.IsRightAnchored(position));
        }
    }
}
