using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SCtoolGui.UiTests.Background;

/// <summary>画面の部品を探す・押す・撮る。</summary>
public static class Ui
{
    public static IEnumerable<T> All<T>(DependencyObject root) where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is T hit) yield return hit;
            foreach (var nested in All<T>(child)) yield return nested;
        }
    }

    public static MainWindow OpenMain()
    {
        var main = new MainWindow();
        main.Show();
        HiddenDesktop.Settle();
        return main;
    }

    public static SettingsWindow OpenSettings(AppSettings? settings = null)
    {
        var window = new SettingsWindow(settings ?? TestData.Load(), developerUnlocked: false);
        window.Show();
        HiddenDesktop.Settle();
        return window;
    }

    public static void Click(ButtonBase button)
    {
        Assert.True(button.IsEnabled, "無効なボタンを押そうとした: " + button.Name);
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        HiddenDesktop.Settle();
    }

    public static Button ButtonOf(Window window, string text)
        => All<Button>(window).Single(b => (b.Content as string) == text);

    /// <summary>見た目を画像に残す（UiTests/bin の screenshots）。文字切れや色は、この画像を見て確かめる。</summary>
    public static void Screenshot(Window window, string name)
    {
        HiddenDesktop.Settle();
        var root = (FrameworkElement)window.Content;
        int width = (int)Math.Ceiling(root.ActualWidth + root.Margin.Left + root.Margin.Right);
        int height = (int)Math.Ceiling(root.ActualHeight + root.Margin.Top + root.Margin.Bottom);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(window.Background, null, new Rect(0, 0, width, height));
            context.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None }, null,
                new Rect(root.Margin.Left, root.Margin.Top, root.ActualWidth, root.ActualHeight));
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        string folder = Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(folder);
        using var stream = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(stream);
    }
}
