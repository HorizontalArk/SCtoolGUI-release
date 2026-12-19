using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace SCtoolGui.UiTests.Background;

/// <summary>画面を使うテスト（Interactive）が頼っている部品を、裏で先に確かめる。</summary>
public class AutomationTests
{
    [Fact]
    public void 画面を使うテストで押すボタンが外から見つかる() => HiddenDesktop.Run(() =>
    {
        var main = Ui.OpenMain();
        foreach (string id in new[] { "BtnCapture", "BtnPopoutPreview", "BtnSettings", "BtnDeleteFile" }) AssertInvokable(main, id);
        var dialog = new DeleteConfirmWindow(TestData.CreateImage("a.png", TargetWindow.Color));
        dialog.Show();
        AssertInvokable(dialog, "BtnDelete");
    });

    private static void AssertInvokable(Window window, string id)
    {
        var button = Ui.All<Button>(window).Single(b => b.Name == id);
        var peer = UIElementAutomationPeer.CreatePeerForElement(button);
        Assert.Equal(id, peer.GetAutomationId());
        Assert.NotNull(peer.GetPattern(PatternInterface.Invoke));
    }
}
