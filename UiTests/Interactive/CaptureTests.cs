using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SCtoolGui.UiTests.Interactive;

public class CaptureTests
{
    [InteractiveFact]
    public void 撮影ボタンで対象のウィンドウが撮れる()
    {
        using var app = new RealApp();
        RealApp.Invoke(app.Main, "BtnCapture");
        AssertCapturedTarget();
    }

    [InteractiveFact]
    public void 最小化していてもホットキーで撮れる()
    {
        using var app = new RealApp();
        ((WindowPattern)app.Main.GetCurrentPattern(WindowPattern.Pattern)).SetWindowVisualState(WindowVisualState.Minimized);
        Thread.Sleep(500);
        RealApp.PressCaptureHotkey();
        AssertCapturedTarget();
    }

    [InteractiveFact]
    public void 詳細設定を開いたままポップアウトをドラッグで動かせる()
    {
        using var app = new RealApp();
        RealApp.Invoke(app.Main, "BtnPopoutPreview");
        var popout = app.WaitWindow(WindowMatcher.PopoutWindowTitle);
        RealApp.Invoke(app.Main, "BtnSettings");
        app.WaitWindow(WindowMatcher.SettingsWindowTitle);

        var before = popout.Current.BoundingRectangle;
        var grip = new Input.Point { X = (int)(before.Left + before.Width / 2), Y = (int)before.Top + 14 };
        Input.Drag(grip, new Input.Point { X = grip.X + 80, Y = grip.Y + 60 });

        var after = popout.Current.BoundingRectangle;
        Assert.InRange(after.Left - before.Left, 60, 100);
        Assert.InRange(after.Top - before.Top, 40, 80);
    }

    [InteractiveFact]
    public void 削除の確認中にホットキーで撮影しても確認画面の画像だけが消える()
    {
        using var app = new RealApp();
        RealApp.PressCaptureHotkey();
        RealApp.WaitUntil(() => RealApp.Images.Length == 1, "1枚目の画像");
        string first = RealApp.Images.Single();

        Thread.Sleep(1100); // ファイル名は秒単位なので、2枚目が同じ名前にならないようにする
        RealApp.Invoke(app.Main, "BtnDeleteFile");
        var dialog = app.WaitWindow(UiText.DeleteConfirm_Title);
        RealApp.PressCaptureHotkey();
        RealApp.WaitUntil(() => RealApp.Images.Length == 2, "2枚目の画像");
        RealApp.Invoke(dialog, "BtnDelete");

        RealApp.WaitUntil(() => !File.Exists(first), "1枚目の削除");
        Assert.Single(RealApp.Images);
    }

    /// <summary>撮れた画像の中央が、対象のウィンドウの色か（別のウィンドウが写り込んでいないか）。</summary>
    private static void AssertCapturedTarget()
    {
        const int tolerance = 12; // JPEG の圧縮で色がわずかに変わる
        RealApp.WaitUntil(() => RealApp.Images.Length == 1, "撮影した画像");
        Thread.Sleep(300);
        var image = new FormatConvertedBitmap(BitmapFrame.Create(new Uri(RealApp.Images.Single()),
            BitmapCreateOptions.None, BitmapCacheOption.OnLoad), PixelFormats.Bgra32, null, 0);
        byte[] pixel = new byte[4];
        image.CopyPixels(new System.Windows.Int32Rect(image.PixelWidth / 2, image.PixelHeight / 2, 1, 1), pixel, 4, 0);
        Assert.InRange(pixel[2], RealApp.TargetColor.R - tolerance, RealApp.TargetColor.R + tolerance);
        Assert.InRange(pixel[1], RealApp.TargetColor.G - tolerance, RealApp.TargetColor.G + tolerance);
        Assert.InRange(pixel[0], RealApp.TargetColor.B - tolerance, RealApp.TargetColor.B + tolerance);
    }
}
