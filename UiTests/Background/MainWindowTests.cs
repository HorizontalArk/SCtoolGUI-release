using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;

namespace SCtoolGui.UiTests.Background;

public class MainWindowTests
{
    [DllImport("user32.dll")]
    private static extern bool IsWindowEnabled(IntPtr hWnd);

    [Fact]
    public void ウィンドウが1つも無くても開く() => HiddenDesktop.Run(() =>
    {
        var main = Ui.OpenMain();
        Assert.Empty(main.CmbWindows.Items);
        Assert.Null(main.CmbWindows.SelectedItem);
    });

    [Fact]
    public void 使い捨ての対象ウィンドウは表示が済んだ合図を出す() => HiddenDesktop.Run(() =>
    {
        // 画面を使うテストは、この合図を待って始める
        bool rendered = false;
        var window = TargetWindow.Create();
        window.ContentRendered += (_, _) => rendered = true;
        window.Show();
        HiddenDesktop.Settle();
        Assert.True(rendered);
    });

    [Fact]
    public void 対象を外すと使えないボタンが無効になり一時プレビューも消える() => HiddenDesktop.Run(() =>
    {
        var main = OpenMainWithTarget();
        Assert.True(main.BtnCapture.IsEnabled);
        TestData.Call(main, "ShowPreview", TestData.CreateImage("temp.png", Colors.Blue), true, false);
        Assert.NotNull(main.ImgPreview.Source);

        main.MenuClearTarget.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        HiddenDesktop.Settle();

        Assert.Null(main.CmbWindows.SelectedItem);
        Assert.False(main.BtnCapture.IsEnabled);
        Assert.False(main.BtnRenameTarget.IsEnabled);
        Assert.Null(main.ImgPreview.Source);
        Assert.Equal("", TestData.Load().LastSelectedTargetKey);
    });

    [Fact]
    public void 一覧の下に対象を外すボタンが付く() => HiddenDesktop.Run(() =>
    {
        // テーマの内部の作りに頼っているので、.NET の更新で付かなくなったらここで気づく
        var main = OpenMainWithTarget();
        main.CmbWindows.IsDropDownOpen = true;
        HiddenDesktop.Settle();
        var button = TestData.Get<Button>(main, "_clearTargetButton")!;
        Assert.True(button.IsVisible);
        Ui.Click(button);
        Assert.Null(main.CmbWindows.SelectedItem);
    });

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void 起動するたびに外す設定(bool clearOnStartup, bool kept) => HiddenDesktop.Run(() =>
    {
        OpenMainWithTarget().Close();
        var saved = TestData.Load();
        TestData.Save(s =>
        {
            s.Targets = saved.Targets;
            s.LastSelectedTargetKey = saved.LastSelectedTargetKey;
            s.ClearTargetOnStartup = clearOnStartup;
        });
        var main = Ui.OpenMain();
        Assert.Equal(kept, main.CmbWindows.SelectedItem != null);
    });

    [Fact]
    public void ダイアログを出している間もポップアウトを操作できる() => HiddenDesktop.Run(() =>
    {
        var main = Ui.OpenMain();
        Ui.Click(main.BtnPopoutPreview);
        var popout = TestData.Get<PreviewPopoutWindow>(main, "_popout")!;
        HiddenDesktop.WithDialog<MessageDialog>(
            () => MessageDialog.Confirm(main, "t", "m", "yes", "no"),
            _ =>
            {
                Assert.False(IsEnabled(main), "本体は操作できないまま");
                Assert.True(IsEnabled(popout), "ポップアウトは操作できる");
            });
        Assert.True(IsEnabled(main));
    });

    [Fact]
    public void 削除の確認中に撮影しても確認画面の画像だけを消す() => HiddenDesktop.Run(() =>
    {
        var main = Ui.OpenMain();
        string shown = TestData.CreateImage("shown.png", Colors.Red);
        string newer = TestData.CreateImage("newer.png", Colors.Green);
        TestData.Set(main, "_lastCapturedPath", shown);
        string shownSpoiler = SpoilerCopy.Create(shown, AppIdentity.SpoilerCopyFolder, DateTime.UtcNow);
        string newerSpoiler = SpoilerCopy.Create(newer, AppIdentity.SpoilerCopyFolder, DateTime.UtcNow);

        HiddenDesktop.WithDialog<DeleteConfirmWindow>(
            () => TestData.Call(main, "DeleteLastCapture", main),
            dialog =>
            {
                TestData.Set(main, "_lastCapturedPath", newer); // 確認中にホットキーで撮影した状態
                Ui.Click(dialog.BtnDelete);
            });

        Assert.False(File.Exists(shown));
        Assert.True(File.Exists(newer));
        Assert.False(File.Exists(shownSpoiler), "削除した画像のネタバレ用の複製が残っている");
        Assert.True(File.Exists(newerSpoiler));
        Assert.Equal(newer, TestData.Get<string>(main, "_lastCapturedPath"));
    });

    [Fact]
    public void ネタバレ用の複製を作れないときは元の名前で渡さない() => HiddenDesktop.Run(() =>
    {
        var main = Ui.OpenMain();
        string image = TestData.CreateImage("share.png", Colors.Red);
        Assert.Equal(image, TestData.Call(main, "PathToShare", image, false));
        Assert.Equal("SPOILER_share.png", Path.GetFileName((string?)TestData.Call(main, "PathToShare", image, true)));

        File.Delete(image);
        Assert.Null(TestData.Call(main, "PathToShare", image, true));
    });

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void 見た目を画像に残す(string theme) => HiddenDesktop.Run(() =>
    {
        TestData.Save(s => s.Theme = theme);
        var main = Ui.OpenMain();
        Ui.Screenshot(main, $"main-{theme}-no-target");
    });

    /// <summary>使い捨てのウィンドウを作り、それを対象に選んだ本体を開く。</summary>
    private static MainWindow OpenMainWithTarget()
    {
        TargetWindow.Create().Show();
        var main = Ui.OpenMain();
        main.CmbWindows.SelectedItem = main.CmbWindows.Items.Cast<WindowItem>().Single(i => i.Title == TargetWindow.Title);
        HiddenDesktop.Settle();
        return main;
    }

    private static bool IsEnabled(Window window) => IsWindowEnabled(new WindowInteropHelper(window).Handle);
}
