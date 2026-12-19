using System.Windows;
using System.Windows.Controls;

namespace SCtoolGui.UiTests.Background;

public class DialogTests
{
    [Fact]
    public void 名前変更_ウィンドウ名を貼り付けても確定しない() => HiddenDesktop.Run(() =>
    {
        bool? result = null;
        HiddenDesktop.WithDialog<RenameWindow>(
            () => result = new RenameWindow("今の名前", "既定", "A/B: テスト").ShowDialog(),
            dialog =>
            {
                Ui.Click(dialog.BtnPasteWindowName);
                Assert.Equal("A_B_ テスト", dialog.TxtName.Text);
                Assert.True(dialog.IsLoaded, "閉じていない");
                Ui.Screenshot(dialog, "rename");
            });
        Assert.NotEqual(true, result);
    });

    [Fact]
    public void 通知の配置モードの見た目を画像に残す() => HiddenDesktop.Run(() =>
    {
        var main = Ui.OpenMain();
        var monitor = MonitorService.GetAll(main).First();
        var window = PreviewToastPlacementWindow.Create(monitor, PreviewToastSettingsDraft.From(TestData.Load()),
            TestData.CreateImage("sample.png", TargetWindow.Color), sampleIsTemp: false, overlay: null, dpiScale: 1);
        window.Show();
        HiddenDesktop.Settle();
        Ui.Screenshot(window, "toast-placement");
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 確認_押したボタンどおりの結果になる(bool accept) => HiddenDesktop.Run(() =>
    {
        bool? result = null;
        HiddenDesktop.WithDialog<MessageDialog>(
            () => result = MessageDialog.Confirm(null, "title", "message", "yes", "no"),
            dialog =>
            {
                Ui.Screenshot(dialog, "confirm");
                if (accept) Ui.Click(dialog.BtnYes);
                else dialog.Close();
            });
        Assert.Equal(accept, result);
    });
}
