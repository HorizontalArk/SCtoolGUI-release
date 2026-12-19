using SCtoolGui;

namespace SCtoolGui.Tests
{
    public class PreviewToastLogicTests
    {
        private static readonly ScreenArea Area = new(0, 0, 1920, 1040);

        [Theory]
        [InlineData(PreviewToastMode.Off, false, true, true, false)]
        [InlineData(PreviewToastMode.MinimizedOnly, false, false, true, true)]   // 最小化中 → 出す
        [InlineData(PreviewToastMode.MinimizedOnly, false, false, false, false)] // 開いている → 出さない
        [InlineData(PreviewToastMode.Always, false, false, false, true)]
        [InlineData(PreviewToastMode.Always, true, false, true, false)]          // ポップアウト中で、出さない設定
        [InlineData(PreviewToastMode.MinimizedOnly, true, true, true, true)]     // ポップアウト中も出す設定
        [InlineData("unknown", false, true, true, false)]
        public void 出すかどうか(string mode, bool poppedOut, bool showWhenPoppedOut, bool minimized, bool expected)
        {
            Assert.Equal(expected, PreviewToastLogic.ShouldShow(mode, poppedOut, showWhenPoppedOut, minimized));
        }

        [Theory]
        [InlineData(PreviewToastMode.Off, false)]
        [InlineData(PreviewToastMode.MinimizedOnly, true)]
        [InlineData(PreviewToastMode.Always, true)]
        [InlineData("unknown", false)]
        public void 表示の切り替えは通知を使う設定のときだけ出す(string mode, bool expected)
        {
            Assert.Equal(expected, PreviewToastLogic.ShouldShowToggle(mode));
        }

        [Fact]
        public void 幅はモニターの幅に対する割合で範囲内に収める()
        {
            Assert.Equal(384, PreviewToastLogic.Width(20, Area));
            Assert.Equal(PreviewToastLogic.Width(PreviewToastLogic.MaxSizePercent, Area), PreviewToastLogic.Width(99, Area));
        }

        [Fact]
        public void 小さいときは詳細を出さない()
        {
            Assert.True(PreviewToastLogic.ShowsDetails(true, 300));
            Assert.False(PreviewToastLogic.ShowsDetails(true, 150));
            Assert.False(PreviewToastLogic.ShowsDetails(false, 300));
            Assert.Equal(PreviewToastLogic.Height(320, false) + PreviewToastLogic.DetailsHeight, PreviewToastLogic.Height(320, true));
        }

        [Fact]
        public void 縁の太さは付けないとき0で範囲内に収める()
        {
            Assert.Equal(0, PreviewToastLogic.BorderThickness(false, 3));
            Assert.Equal(3, PreviewToastLogic.BorderThickness(true, 3));
            Assert.Equal(PreviewToastLogic.MinBorderWidth, PreviewToastLogic.BorderThickness(true, 0));
            Assert.Equal(PreviewToastLogic.MaxBorderWidth, PreviewToastLogic.BorderThickness(true, 99));
        }

        [Fact]
        public void 縁の内側の角は縁の分だけ小さくする()
        {
            Assert.Equal(PreviewToastLogic.CornerRadius, PreviewToastLogic.InnerCornerRadius(0));
            Assert.Equal(PreviewToastLogic.CornerRadius - 4, PreviewToastLogic.InnerCornerRadius(4));
            Assert.Equal(0, PreviewToastLogic.InnerCornerRadius(PreviewToastLogic.CornerRadius + 5));
        }

        [Fact]
        public void 詳細を出せる一番小さい大きさ()
        {
            // 1920 幅では 10% = 192px で足りず、11% = 211px で出せる
            Assert.Equal(11, PreviewToastLogic.MinSizeForDetails(Area));
            Assert.Equal(PreviewToastLogic.MinSizePercent, PreviewToastLogic.MinSizeForDetails(new ScreenArea(0, 0, 3840, 2160)));
            Assert.Null(PreviewToastLogic.MinSizeForDetails(new ScreenArea(0, 0, 400, 300)));
        }

        [Fact]
        public void 詳細がオンでも小さくて出さないときだけ説明する()
        {
            Assert.Contains("11%", PreviewToastLogic.DetailsHiddenNote(true, 10, Area));
            Assert.Null(PreviewToastLogic.DetailsHiddenNote(true, 11, Area));
            Assert.Null(PreviewToastLogic.DetailsHiddenNote(false, 10, Area));
            Assert.NotNull(PreviewToastLogic.DetailsHiddenNote(true, 40, new ScreenArea(0, 0, 400, 300)));
        }

        [Theory]
        [InlineData(PreviewToastPosition.TopLeft, ScreenEdge.Left)]
        [InlineData(PreviewToastPosition.BottomRight, ScreenEdge.Right)]
        [InlineData(PreviewToastPosition.TopCenter, ScreenEdge.Top)]
        [InlineData(PreviewToastPosition.BottomCenter, ScreenEdge.Bottom)]
        public void プリセットのくっつく端(string position, ScreenEdge edge)
        {
            Assert.Equal(edge, PreviewToastLogic.EdgeOf(position, ScreenEdge.Top));
        }

        [Fact]
        public void カスタムは置いた位置が無ければ既定()
        {
            Assert.Equal(PreviewToastPosition.Default, PreviewToastLogic.EffectivePosition(PreviewToastPosition.Custom, false));
            Assert.Equal(PreviewToastPosition.Custom, PreviewToastLogic.EffectivePosition(PreviewToastPosition.Custom, true));
            Assert.Equal(PreviewToastPosition.Default, PreviewToastLogic.EffectivePosition("Nowhere", true));
        }

        [Fact]
        public void 端に沿って置き画面からはみ出さない()
        {
            var r = PreviewToastLogic.PlaceOnEdge(ScreenEdge.Right, 1.0, Area, 300, 200);
            Assert.Equal(Area.Right - 300 - PreviewToastLogic.Margin, r.Left);
            Assert.Equal(Area.Bottom - 200 - PreviewToastLogic.Margin, r.Top);

            var t = PreviewToastLogic.PlaceOnEdge(ScreenEdge.Top, 0.5, Area, 300, 200);
            Assert.Equal(PreviewToastLogic.Margin, t.Top);
            Assert.Equal((1920 - 300) / 2.0, t.Left);
        }

        [Fact]
        public void ドラッグは一番近い端にくっつく()
        {
            Assert.Equal(ScreenEdge.Right, PreviewToastLogic.SnapToEdge(1900, 500, Area).edge);
            Assert.Equal(ScreenEdge.Bottom, PreviewToastLogic.SnapToEdge(960, 1030, Area).edge);
            var (edge, along) = PreviewToastLogic.SnapToEdge(10, 260, Area);
            Assert.Equal(ScreenEdge.Left, edge);
            Assert.Equal(0.25, along, 3);
        }

        [Fact]
        public void 左右の端ではオーバーレイから縦に離れる()
        {
            // 右下の通知と右下のオーバーレイ → 上へずらす
            var toast = new ScreenArea(1600, 800, 300, 220);
            var overlay = new ScreenArea(1860, 990, 42, 42);
            var moved = PreviewToastLogic.AvoidOverlay(toast, ScreenEdge.Right, overlay, Area);
            Assert.Equal(overlay.Top - PreviewToastLogic.Gap - toast.Height, moved.Top);
            Assert.Equal(toast.Left, moved.Left);
        }

        [Fact]
        public void 上下の端ではオーバーレイから横に離れる()
        {
            // 上中央の通知と上中央のオーバーレイ → オーバーレイの中心より右にある通知は右へ
            var toast = new ScreenArea(900, 12, 300, 200);
            var overlay = new ScreenArea(939, 14, 42, 42);
            var moved = PreviewToastLogic.AvoidOverlay(toast, ScreenEdge.Top, overlay, Area);
            Assert.Equal(overlay.Right + PreviewToastLogic.Gap, moved.Left);
            Assert.Equal(toast.Top, moved.Top);
        }

        [Fact]
        public void ずらす先が入らなければ反対側へ回す()
        {
            // 右上の通知、オーバーレイがその下にある → 上へずらしたいが入らないので下へ
            var toast = new ScreenArea(1600, 12, 300, 220);
            var overlay = new ScreenArea(1860, 100, 42, 42);
            var moved = PreviewToastLogic.AvoidOverlay(toast, ScreenEdge.Right, overlay, Area);
            Assert.Equal(overlay.Bottom + PreviewToastLogic.Gap, moved.Top);
        }

        [Fact]
        public void 重なっていなければ動かさない()
        {
            var toast = new ScreenArea(12, 12, 300, 200);
            Assert.Equal(toast, PreviewToastLogic.AvoidOverlay(toast, ScreenEdge.Left, new ScreenArea(1800, 900, 42, 42), Area));
        }

        [Fact]
        public void 積み重ねは画面の中央か端から離れる向き()
        {
            var bottomRight = PreviewToastLogic.PlacePreset(PreviewToastPosition.BottomRight, Area, 300, 200);
            Assert.True(PreviewToastLogic.StacksUpward(ScreenEdge.Right, bottomRight, Area));
            var topLeft = PreviewToastLogic.PlacePreset(PreviewToastPosition.TopLeft, Area, 300, 200);
            Assert.False(PreviewToastLogic.StacksUpward(ScreenEdge.Left, topLeft, Area));
            Assert.True(PreviewToastLogic.StacksUpward(ScreenEdge.Bottom, topLeft, Area));

            var list = PreviewToastLogic.Stack(bottomRight, new double[] { 200, 200, 200 }, upward: true);
            Assert.Equal(bottomRight.Top - 2 * (200 + PreviewToastLogic.Gap), list[2].Top);
        }

        [Fact]
        public void 高さの違う通知もそれぞれの高さで重ならずに積む()
        {
            var first = new ScreenArea(100, 500, 300, 200);
            var gap = PreviewToastLogic.Gap;

            var up = PreviewToastLogic.Stack(first, new double[] { 200, 100, 300 }, upward: true);
            Assert.Equal(500 - gap - 100, up[1].Top);
            Assert.Equal(100, up[1].Height);
            Assert.Equal(up[1].Top - gap - 300, up[2].Top);
            Assert.Equal(300, up[2].Height);

            var down = PreviewToastLogic.Stack(first, new double[] { 200, 100, 300 }, upward: false);
            Assert.Equal(500 + 200 + gap, down[1].Top);
            Assert.Equal(down[1].Top + 100 + gap, down[2].Top);
        }

        [Fact]
        public void 積み重ねは画面に入る枚数まで()
        {
            Assert.Equal(PreviewToastBurst.MaxStack, PreviewToastLogic.StackCapacity(new double[] { 200, 200, 200, 200 }, Area));
            Assert.Equal(1, PreviewToastLogic.StackCapacity(new double[] { 700, 700 }, Area));
            // 実際の高さを足して決める（2枚目が高いと入らない）
            Assert.Equal(1, PreviewToastLogic.StackCapacity(new double[] { 300, 900 }, Area));
            Assert.Equal(2, PreviewToastLogic.StackCapacity(new double[] { 300, 600, 300 }, Area));
        }

        [Fact]
        public void 画像の枠は縁の内側で画像と同じ縦横比にする()
        {
            // 縁 6px・幅 192px でも、縁の内側がちょうど 16:9 になる
            double h = PreviewToastLogic.Height(192, false, 16.0 / 9.0, border: 6);
            Assert.Equal(Math.Round((192 - 12) * 9.0 / 16.0) + 12, h);
            // 4:3 の画像なら枠も 4:3
            Assert.Equal(300 * 3.0 / 4.0, PreviewToastLogic.Height(300, false, 4.0 / 3.0));
            // 詳細の分だけ高くなる
            Assert.Equal(PreviewToastLogic.Height(300, false, 4.0 / 3.0, 2) + PreviewToastLogic.DetailsHeight,
                PreviewToastLogic.Height(300, true, 4.0 / 3.0, 2));
        }

        [Fact]
        public void 極端な縦横比は範囲内に収め分からなければ16対9()
        {
            Assert.Equal(PreviewToastLogic.MinThumbnailAspect, PreviewToastLogic.ClampAspect(9.0 / 16.0));
            Assert.Equal(PreviewToastLogic.MaxThumbnailAspect, PreviewToastLogic.ClampAspect(10));
            Assert.Equal(PreviewToastLogic.ThumbnailAspect, PreviewToastLogic.ClampAspect(double.NaN));
            Assert.Equal(PreviewToastLogic.ThumbnailAspect, PreviewToastLogic.ClampAspect(0));
            Assert.Equal(1.5, PreviewToastLogic.ClampAspect(1.5));
        }

        [Fact]
        public void スライドインはくっついている端の外から()
        {
            Assert.True(PreviewToastLogic.SlideOffset(ScreenEdge.Right, 300, 200).dx > 0);
            Assert.True(PreviewToastLogic.SlideOffset(ScreenEdge.Left, 300, 200).dx < 0);
            Assert.True(PreviewToastLogic.SlideOffset(ScreenEdge.Top, 300, 200).dy < 0);
            Assert.True(PreviewToastLogic.SlideOffset(ScreenEdge.Bottom, 300, 200).dy > 0);
        }

        [Fact]
        public void 端の保存値を読む()
        {
            Assert.Equal(ScreenEdge.Left, PreviewToastLogic.ParseEdge("Left"));
            Assert.Equal(ScreenEdge.Right, PreviewToastLogic.ParseEdge("bogus"));
            Assert.Equal(ScreenEdge.Right, PreviewToastLogic.ParseEdge(null));
        }
    }
}
