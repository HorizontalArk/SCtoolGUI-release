using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace SCtoolGui.UiTests.Background;

/// <summary>無効な部品は、薄く見え、禁止カーソルと押せない理由が出る。付け忘れを全画面まとめて見つける。</summary>
public class DisabledStateTests
{
    private const double DimmedOpacity = 0.5;

    [Fact]
    public void 本体_対象も画像も無いとき() => HiddenDesktop.Run(() =>
    {
        var main = Ui.OpenMain();
        Assert.False(main.BtnCapture.IsEnabled);
        Assert.False(main.BtnOpenFile.IsEnabled);
        Assert.False(main.MenuCopySpoiler.IsEnabled);
        AssertExplained(main);
    });

    [Fact]
    public void ポップアウト_対象も画像も無いとき() => HiddenDesktop.Run(() =>
    {
        var main = Ui.OpenMain();
        Ui.Click(main.BtnPopoutPreview);
        var popout = TestData.Get<PreviewPopoutWindow>(main, "_popout")!;
        Assert.False(popout.BtnCapture.IsEnabled);
        Assert.False(popout.MenuCopySpoiler.IsEnabled);
        AssertExplained(popout);
    });

    [Fact]
    public void 詳細設定_子の項目が使えないとき() => HiddenDesktop.Run(() =>
    {
        var window = Ui.OpenSettings();
        window.ChkUnifyFocus.IsChecked = true;
        window.ChkPlayShutterSound.IsChecked = false;
        window.ChkToastBorder.IsChecked = false;
        HiddenDesktop.Settle();
        Assert.False(window.ChkRestoreFocusOnPreview.IsEnabled);
        Assert.False(window.SldVolume.IsEnabled);
        Assert.False(window.SldToastBorderWidth.IsEnabled);
        AssertExplained(window);
    });

    [Fact]
    public void 名前変更_ウィンドウ名が分からないとき() => HiddenDesktop.Run(() =>
    {
        var window = new RenameWindow("a", "b", windowTitle: "");
        window.Show();
        HiddenDesktop.Settle();
        Assert.False(window.BtnPasteWindowName.IsEnabled);
        AssertExplained(window);
    });

    [Fact]
    public void フォルダのメニュー_対象が無いとき() => HiddenDesktop.Run(() =>
    {
        TestData.Save(s => s.SaveInWindowNameFolder = true);
        var main = Ui.OpenMain();
        TestData.Call(main, "FolderMenu_Opened", main, new RoutedEventArgs());
        Assert.False(main.MenuOpenAppFolder.IsEnabled);
        // TextBlock などで渡すと、無効のときの文字色が届かない
        Assert.IsType<string>(main.MenuOpenAppFolder.Header);
    });

    private static void AssertExplained(Window window)
    {
        var problems = new List<string>();
        var masks = Ui.All<DisabledMask>(window).Where(m => m.Visibility == Visibility.Visible).ToList();
        foreach (var control in Ui.All<Control>(window))
        {
            if (control is MenuItem item)
            {
                if (!item.IsEnabled && (string.IsNullOrEmpty(item.ToolTip as string) || !ToolTipService.GetShowOnDisabled(item)))
                    problems.Add($"{item.Name}: メニューに押せない理由が無い");
                continue;
            }
            if (control.IsEnabled || control is not (ButtonBase or Slider or ComboBox or TextBox)) continue;
            if (!IsShown(control, window)) continue;

            var mask = masks.FirstOrDefault(m => m.Target != null && (m.Target == control || m.Target.IsAncestorOf(control)));
            if (mask == null) problems.Add($"{control.Name}: DisabledMask が無い");
            else if (string.IsNullOrEmpty(mask.ToolTip as string)) problems.Add($"{control.Name}: 押せない理由が無い");
            if (EffectiveOpacity(control, window) > DimmedOpacity) problems.Add($"{control.Name}: 薄く見えない");
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    /// <summary>わざと隠しているもの（折りたたみなど）は除く。選んでいないタブの中は対象に含める。</summary>
    private static bool IsShown(DependencyObject? element, Window window)
    {
        for (; element != null && element != window; element = LogicalTreeHelper.GetParent(element))
            if (element is UIElement { Visibility: not Visibility.Visible }) return false;
        return true;
    }

    private static double EffectiveOpacity(DependencyObject? element, Window window)
    {
        double opacity = 1;
        for (; element != null && element != window; element = LogicalTreeHelper.GetParent(element))
            if (element is UIElement ui) opacity *= ui.Opacity;
        return opacity;
    }
}
