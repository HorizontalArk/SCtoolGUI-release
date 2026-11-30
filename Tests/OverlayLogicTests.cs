using System.Text.Json;
using SCtoolGui;

namespace SCtoolGui.Tests
{
    public class OverlayLogicTests
    {
        private static readonly ScreenArea FullHd = new(0, 0, 1920, 1080);

        [Fact]
        public void 既定はオフでメインモニターの右下()
        {
            var s = new AppSettings();
            Assert.Equal(OverlayMode.Off, s.OverlayMode);
            Assert.Equal(OverlayPosition.BottomRight, s.OverlayPosition);
            Assert.Equal("", s.OverlayMonitor);
            Assert.Null(s.OverlayCustomX);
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
                OverlayMonitor = @"\\.\DISPLAY2",
                OverlayPosition = OverlayPosition.Custom,
                OverlayCustomX = 0.25, OverlayCustomY = 0.75, OverlayCustomAspect = 16.0 / 9,
            };
            var back = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(s))!;
            Assert.Equal(400, back.PopoutWidth);
            Assert.True(back.PopoutToolbarCollapsed);
            Assert.Equal(OverlayMode.Always, back.OverlayMode);
            Assert.Equal(@"\\.\DISPLAY2", back.OverlayMonitor);
            Assert.Equal(OverlayPosition.Custom, back.OverlayPosition);
            Assert.Equal(0.25, back.OverlayCustomX);
            Assert.Equal(0.75, back.OverlayCustomY);
            Assert.Equal(16.0 / 9, back.OverlayCustomAspect);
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

        [Theory]
        [InlineData("Always", false, false, false)]
        [InlineData("MinimizedOnly", false, true, false)]
        [InlineData("MinimizedOnly", true, false, true)]
        public void 一時的に隠している間は設定に関わらず出さない(string mode, bool poppedOut, bool mainMin, bool popoutMin)
        {
            Assert.True(OverlayLogic.ShouldShow(mode, poppedOut, mainMin, popoutMin, hiddenByUser: false));
            Assert.False(OverlayLogic.ShouldShow(mode, poppedOut, mainMin, popoutMin, hiddenByUser: true));
        }

        [Theory]
        [InlineData("Always", true)]
        [InlineData("MinimizedOnly", true)]
        [InlineData("Off", false)]
        [InlineData("不明な値", false)]
        [InlineData(null, false)]
        public void 表示切り替えボタンはオーバーレイを使う設定のときだけ出す(string? mode, bool expected)
        {
            Assert.Equal(expected, OverlayLogic.ShouldShowToggle(mode));
        }

        [Fact]
        public void 戻す先はポップアウト中ならポップアウトウィンドウ()
        {
            Assert.Equal(OverlayRestoreTarget.Popout, OverlayLogic.RestoreTarget(poppedOut: true));
            Assert.Equal(OverlayRestoreTarget.Main, OverlayLogic.RestoreTarget(poppedOut: false));
        }

        [Theory]
        [InlineData(1920, 1080, 2560, 1440, true)]   // 16:9 同士（解像度だけ違う）
        [InlineData(1366, 768, 1920, 1080, true)]    // 端数があっても 16:9
        [InlineData(1920, 1080, 2560, 1080, false)]  // 16:9 → 21:9
        [InlineData(1920, 1080, 1920, 1200, false)]  // 16:9 → 16:10
        public void 縦横比が同じかを判定する(double w1, double h1, double w2, double h2, bool expected)
        {
            Assert.Equal(expected, OverlayLogic.AspectMatches(w1 / h1, w2 / h2));
        }

        [Fact]
        public void 置いた位置は比が同じモニターならそのまま使う()
        {
            Assert.Equal(OverlayPosition.Custom,
                OverlayLogic.EffectivePosition(OverlayPosition.Custom, true, 16.0 / 9, 2560.0 / 1440));
        }

        [Fact]
        public void 置いた位置は比が違うモニターでは右下にする()
        {
            Assert.Equal(OverlayPosition.BottomRight,
                OverlayLogic.EffectivePosition(OverlayPosition.Custom, true, 16.0 / 9, 21.0 / 9));
        }

        [Fact]
        public void 置いた位置が未設定なら右下にする()
        {
            Assert.Equal(OverlayPosition.BottomRight,
                OverlayLogic.EffectivePosition(OverlayPosition.Custom, false, 0, 16.0 / 9));
        }

        [Theory]
        [InlineData("TopLeft", "TopLeft")]
        [InlineData("TopCenter", "TopCenter")]
        [InlineData("BottomLeft", "BottomLeft")]
        [InlineData("不明な値", "BottomRight")]
        [InlineData(null, "BottomRight")]
        public void プリセットは比に関係なくそのまま使う(string? position, string expected)
        {
            Assert.Equal(expected, OverlayLogic.EffectivePosition(position, false, 0, 21.0 / 9));
        }

        [Theory]
        [InlineData("TopLeft", 0, 0)]
        [InlineData("TopCenter", 925, 0)]
        [InlineData("TopRight", 1850, 0)]
        [InlineData("BottomLeft", 0, 970)]
        [InlineData("BottomRight", 1850, 970)]
        public void プリセットは作業領域の角や辺に置く(string position, double left, double top)
        {
            // 作業領域 1920x1040（タスクバー 40 を除く）、オーバーレイ 70
            var (l, t) = OverlayLogic.PlacePreset(position, new ScreenArea(0, 0, 1920, 1040), 70);
            Assert.Equal(left, l);
            Assert.Equal(top, t);
        }

        [Fact]
        public void プリセットは2台目のモニターの座標でも置ける()
        {
            var (l, t) = OverlayLogic.PlacePreset("TopLeft", new ScreenArea(-2560, 100, 2560, 1080), 70);
            Assert.Equal(-2560, l);
            Assert.Equal(100, t);
        }

        [Fact]
        public void 置いた中心点をモニター内の割合にする()
        {
            var (rx, ry) = OverlayLogic.ToRatio(480, 810, FullHd);
            Assert.Equal(0.25, rx);
            Assert.Equal(0.75, ry);
        }

        [Fact]
        public void 割合はモニターの外に出ない()
        {
            var (rx, ry) = OverlayLogic.ToRatio(-100, 5000, FullHd);
            Assert.Equal(0, rx);
            Assert.Equal(1, ry);
        }

        [Fact]
        public void 同じ比なら解像度が変わっても同じ見た目の位置に置く()
        {
            // 1920x1080 の (480, 810) を中心に置いた → 2560x1440 では (640, 1080) が中心
            var (l, t) = OverlayLogic.PlaceCustom(0.25, 0.75, new ScreenArea(0, 0, 2560, 1440), 70);
            Assert.Equal(640 - 35, l);
            Assert.Equal(1080 - 35, t);
        }

        [Fact]
        public void 割合で置いてもモニターからはみ出さない()
        {
            var (l, t) = OverlayLogic.PlaceCustom(1, 1, FullHd, 70);
            Assert.Equal(1850, l);
            Assert.Equal(1010, t);
        }

        [Fact]
        public void 割合は2台目のモニターの原点から測る()
        {
            var (l, t) = OverlayLogic.PlaceCustom(0.5, 0.5, new ScreenArea(1920, 0, 1920, 1080), 70);
            Assert.Equal(1920 + 960 - 35, l);
            Assert.Equal(540 - 35, t);
        }

        // 自動的に隠すタスクバー（下端・厚み48）。隠れている間は 2px だけ画面に残る
        private static ScreenArea BottomBar(double top) => new(0, top, 1920, 48);

        [Theory]
        [InlineData(1078, 1010)]  // 隠れている
        [InlineData(1076, 1010)]  // ほぼ隠れている
        [InlineData(1060, 990)]   // 出てくる途中
        [InlineData(1032, 962)]   // 出きった
        public void 下のタスクバーが出た分だけ上へずれる(double barTop, double expectedTop)
        {
            var (l, t) = OverlayLogic.AvoidBar(1850, 1010, 70, FullHd, ScreenEdge.Bottom, BottomBar(barTop));
            Assert.Equal(1850, l);
            Assert.Equal(expectedTop, t);
        }

        [Theory]
        [InlineData(0)]     // 上端
        [InlineData(500)]   // 中ほど（カスタム位置）
        [InlineData(962)]   // タスクバーのすぐ上
        public void タスクバーと重ならない位置なら動かない(double top)
        {
            var (l, t) = OverlayLogic.AvoidBar(1850, top, 70, FullHd, ScreenEdge.Bottom, BottomBar(1032));
            Assert.Equal((1850d, top), (l, t));
        }

        [Fact]
        public void 上と左右のタスクバーなら内側へずれる()
        {
            Assert.Equal((0d, 48d), OverlayLogic.AvoidBar(0, 0, 70, FullHd, ScreenEdge.Top, new ScreenArea(0, 0, 1920, 48)));
            Assert.Equal((60d, 0d), OverlayLogic.AvoidBar(0, 0, 70, FullHd, ScreenEdge.Left, new ScreenArea(0, 0, 60, 1080)));
            Assert.Equal((1790d, 0d), OverlayLogic.AvoidBar(1850, 0, 70, FullHd, ScreenEdge.Right, new ScreenArea(1860, 0, 60, 1080)));
        }

        [Fact]
        public void 上と左右のタスクバーも隠れていれば動かない()
        {
            Assert.Equal((0d, 0d), OverlayLogic.AvoidBar(0, 0, 70, FullHd, ScreenEdge.Top, new ScreenArea(0, -46, 1920, 48)));
            Assert.Equal((0d, 0d), OverlayLogic.AvoidBar(0, 0, 70, FullHd, ScreenEdge.Left, new ScreenArea(-58, 0, 60, 1080)));
            Assert.Equal((1850d, 0d), OverlayLogic.AvoidBar(1850, 0, 70, FullHd, ScreenEdge.Right, new ScreenArea(1918, 0, 60, 1080)));
        }

        [Fact]
        public void 左隣のモニターでもそのモニターの端で判定する()
        {
            var left = new ScreenArea(-1920, 0, 1920, 1080);
            var (l, t) = OverlayLogic.AvoidBar(-70, 1010, 70, left, ScreenEdge.Bottom, new ScreenArea(-1920, 1032, 1920, 48));
            Assert.Equal((-70d, 962d), (l, t));
        }

        [Theory]
        [InlineData("TopRight", OverlayAnchor.Right)]
        [InlineData("BottomRight", OverlayAnchor.Right)]
        [InlineData("TopCenter", OverlayAnchor.Center)]
        [InlineData("TopLeft", OverlayAnchor.Left)]
        [InlineData("BottomLeft", OverlayAnchor.Left)]
        public void プリセットの広がる向き(string position, OverlayAnchor expected)
        {
            Assert.Equal(expected, OverlayLogic.AnchorOf(position));
        }

        [Theory]
        [InlineData(0.8, OverlayAnchor.Right)]
        [InlineData(0.2, OverlayAnchor.Left)]
        [InlineData(0.5, OverlayAnchor.Left)]
        public void 置いた位置はモニターの右半分なら左へ広がる(double rx, OverlayAnchor expected)
        {
            Assert.Equal(expected, OverlayLogic.CustomAnchor(rx));
        }

        [Fact]
        public void 広がってもアイコンの位置は動かない()
        {
            // 折りたたみ時の左端 1000、幅 70 → 200 に広がる
            Assert.Equal(1000, OverlayLogic.ExpandedLeft(1000, OverlayAnchor.Left, 200));
            Assert.Equal(1000 + 70 - 200, OverlayLogic.ExpandedLeft(1000, OverlayAnchor.Right, 200));
            Assert.Equal(1000 + 35 - 100, OverlayLogic.ExpandedLeft(1000, OverlayAnchor.Center, 200));
        }

        [Theory]
        [InlineData(@"\\.\DISPLAY1", 1)]
        [InlineData(@"\\.\DISPLAY12", 12)]
        [InlineData("", 0)]
        [InlineData(null, 0)]
        [InlineData("名前だけ", 0)]
        public void モニター番号を取り出す(string? device, int expected)
        {
            Assert.Equal(expected, OverlayLogic.MonitorNumber(device));
        }
    }
}
