using System.Text.Json;
using SCtoolGui;

namespace SCtoolGui.Tests
{
    public class OverlayAppearanceTests
    {
        [Fact]
        public void 既定は不透明で既定の色()
        {
            Assert.Equal(new OverlayAppearance(0, "", ""), OverlayAppearance.From(new AppSettings()));
        }

        [Fact]
        public void 見た目の設定はシリアライズ往復で保持される()
        {
            var s = new AppSettings { OverlayTransparency = 40, OverlayIconColor = "#2F7DE1", OverlayBackColor = "#F5F5F5" };
            var back = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(s))!;
            Assert.Equal(new OverlayAppearance(40, "#2F7DE1", "#F5F5F5"), OverlayAppearance.From(back));
        }

        [Fact]
        public void 旧設定JSONに項目が無ければ従来の見た目になる()
        {
            var back = JsonSerializer.Deserialize<AppSettings>("{\"OverlayMode\":\"Always\"}")!;
            Assert.Equal(new OverlayAppearance(0, "", ""), OverlayAppearance.From(back));
        }

        [Theory]
        [InlineData(0, 1.0)]
        [InlineData(40, 0.6)]
        [InlineData(90, 0.1)]
        [InlineData(100, 0.1)]  // 上限を超えても押せる程度に残す
        [InlineData(-5, 1.0)]
        public void 透明度を不透明度にする(int transparency, double expected)
        {
            Assert.Equal(expected, OverlayAppearanceLogic.ToOpacity(transparency), 6);
        }

        [Theory]
        [InlineData("#2F7DE1", "#2F7DE1")]
        [InlineData("#2f7de1", "#2F7DE1")]
        [InlineData("", "")]
        [InlineData(null, "")]
        [InlineData("2F7DE1", "")]
        [InlineData("#FFF", "")]
        [InlineData("#80FFFFFF", "")]
        [InlineData("#GGGGGG", "")]
        [InlineData("# 12345", "")]
        public void 色の値を揃え読めない値は既定にする(string? input, string expected)
        {
            Assert.Equal(expected, OverlayAppearanceLogic.Normalize(input));
        }

        [Fact]
        public void 色を成分に分ける()
        {
            Assert.True(OverlayAppearanceLogic.TryParse("#2F7DE1", out byte r, out byte g, out byte b));
            Assert.Equal((0x2F, 0x7D, 0xE1), (r, g, b));
        }

        [Theory]
        [InlineData("#FFFFFF", true)]
        [InlineData("#F2F2F2", true)]
        [InlineData("#E0B400", true)]   // 黄：白い記号は見えにくい
        [InlineData("#2F7DE1", false)]
        [InlineData("#3C9A3C", false)]
        [InlineData("#E67E22", false)]
        [InlineData("#1C1E24", false)]
        public void 明るい色だけ記号を暗くする(string hex, bool expected)
        {
            OverlayAppearanceLogic.TryParse(hex, out byte r, out byte g, out byte b);
            Assert.Equal(expected, OverlayAppearanceLogic.IsLight(r, g, b));
        }

        [Fact]
        public void 選択肢の先頭は既定で値は揃った形式()
        {
            foreach (var presets in new[] { OverlayAppearanceLogic.IconPresets, OverlayAppearanceLogic.BackPresets })
            {
                Assert.Equal("", presets[0].Hex);
                Assert.All(presets, p => Assert.Equal(p.Hex, OverlayAppearanceLogic.Normalize(p.Hex)));
                Assert.Equal(presets.Count, presets.Select(p => p.Hex).Distinct().Count());
                Assert.Equal(presets.Count, presets.Select(p => p.Name).Distinct().Count());
            }
        }

        [Theory]
        [InlineData("", 0)]
        [InlineData("こわれた値", 0)]
        [InlineData("#2f7de1", 1)]
        [InlineData("#123456", -1)]  // 自由に選んだ色
        public void 選択肢の中の位置を探す(string hex, int expected)
        {
            Assert.Equal(expected, OverlayAppearanceLogic.IndexOfPreset(OverlayAppearanceLogic.IconPresets, hex));
        }
    }
}
