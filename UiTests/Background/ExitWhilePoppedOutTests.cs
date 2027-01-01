using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SCtoolGui.UiTests.Background;

/// <summary>プレビューをポップアウトしたまま、タスクバーなどから閉じたときの動作。</summary>
public class ExitWhilePoppedOutTests
{
    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    private const int WM_SYSCOMMAND = 0x0112;
    private const int SC_CLOSE = 0xF060;
    private const int TitleBarPosition = 0x40FCA5;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void タスクバーからまとめて閉じると終了する(bool minimized) => HiddenDesktop.Run(() =>
    {
        var (main, popout) = OpenPoppedOut();
        if (minimized) main.WindowState = WindowState.Minimized;
        HiddenDesktop.Settle();

        // タスクバーは、先に指示したウィンドウがすぐ消えると、残りのウィンドウに指示を送らない
        IntPtr popoutHandle = HandleOf(popout), mainHandle = HandleOf(main);
        PostMessage(popoutHandle, WM_SYSCOMMAND, SC_CLOSE, IntPtr.Zero);
        HiddenDesktop.Settle();
        if (IsWindow(popoutHandle)) PostMessage(mainHandle, WM_SYSCOMMAND, SC_CLOSE, IntPtr.Zero);

        WaitUntil(() => !IsOpen(main) && !IsOpen(popout));
        Assert.False(IsOpen(popout), "ポップアウトが残っている");
        Assert.False(IsOpen(main), "本体が残っている");
        // 待っていた処理があとから動いても、問題が起きないこと
        Thread.Sleep(PopoutCloseLogic.TaskbarCloseDelay * 2);
        HiddenDesktop.Settle();
    });

    [Theory]
    [InlineData(0)]                // サムネイルの ×
    [InlineData(TitleBarPosition)] // タイトルバーの ×
    public void ポップアウトだけを閉じると本体に戻る(int position) => HiddenDesktop.Run(() =>
    {
        var (main, popout) = OpenPoppedOut();
        main.WindowState = WindowState.Minimized;
        HiddenDesktop.Settle();

        PostMessage(HandleOf(popout), WM_SYSCOMMAND, SC_CLOSE, position);

        WaitUntil(() => !IsOpen(popout));
        Assert.False(IsOpen(popout), "ポップアウトが残っている");
        Assert.True(IsOpen(main), "本体まで閉じた");
        Assert.Equal(WindowState.Normal, main.WindowState);
        Assert.Null(TestData.Get<PreviewPopoutWindow>(main, "_popout"));
    });

    private static (MainWindow main, PreviewPopoutWindow popout) OpenPoppedOut()
    {
        var main = Ui.OpenMain();
        Ui.Click(main.BtnPopoutPreview);
        return (main, TestData.Get<PreviewPopoutWindow>(main, "_popout")!);
    }

    private static IntPtr HandleOf(Window window) => new WindowInteropHelper(window).Handle;

    private static bool IsOpen(Window window) => Application.Current.Windows.OfType<Window>().Contains(window);

    private static void WaitUntil(Func<bool> done)
    {
        var limit = DateTime.UtcNow.AddSeconds(3);
        do { HiddenDesktop.Settle(); Thread.Sleep(10); } while (!done() && DateTime.UtcNow < limit);
        HiddenDesktop.Settle();
    }
}
