using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace SCtoolGui.UiTests.Background;

public class SettingsWindowTests
{
    [Fact]
    public void 基本タブの項目は元のタブと両方向に連動する() => HiddenDesktop.Run(() =>
    {
        var window = Ui.OpenSettings();
        var basic = (DependencyObject)Tabs(window).Items[0]!;

        var combos = Ui.All<ComboBox>(basic).Where(c => BindingOperations.IsDataBound(c, Selector.SelectedIndexProperty)).ToList();
        Assert.Equal(4, combos.Count);
        foreach (var linked in combos)
        {
            string name = BindingOperations.GetBinding(linked, Selector.SelectedIndexProperty)!.ElementName;
            var original = (ComboBox)window.FindName(name);
            Assert.Equal(original.Items.Cast<ComboBoxItem>().Select(i => i.Content), linked.Items.Cast<ComboBoxItem>().Select(i => i.Content));

            linked.SelectedIndex = (linked.SelectedIndex + 1) % linked.Items.Count;
            Assert.Equal(linked.SelectedIndex, original.SelectedIndex);
            original.SelectedIndex = (original.SelectedIndex + 1) % original.Items.Count;
            Assert.Equal(original.SelectedIndex, linked.SelectedIndex);
        }

        var autoCopy = Ui.All<CheckBox>(basic).Single(c => BindingOperations.IsDataBound(c, ToggleButton.IsCheckedProperty));
        autoCopy.IsChecked = true;
        Assert.True(window.ChkAutoCopyClipboard.IsChecked);
        window.ChkAutoCopyClipboard.IsChecked = false;
        Assert.False(autoCopy.IsChecked);
    });

    [Fact]
    public void 常にネタバレ用の名前でコピーする設定を読み込んで保存する() => HiddenDesktop.Run(() =>
    {
        var settings = TestData.Load();
        Assert.False(settings.AlwaysCopyAsSpoiler);
        var window = new SettingsWindow(settings, developerUnlocked: false);
        HiddenDesktop.WithDialog<SettingsWindow>(() => window.ShowDialog(), dialog =>
        {
            Assert.False(dialog.ChkAlwaysCopyAsSpoiler.IsChecked);
            dialog.ChkAlwaysCopyAsSpoiler.IsChecked = true;
            Ui.Click(Ui.ButtonOf(dialog, UiText.Common_Save));
        });
        Assert.True(settings.AlwaysCopyAsSpoiler);
        Assert.True(Ui.OpenSettings(settings).ChkAlwaysCopyAsSpoiler.IsChecked);
    });

    [Fact]
    public void 今までの大きさより小さくならない() => HiddenDesktop.Run(() =>
    {
        var window = Ui.OpenSettings();
        window.Width = 300;
        window.Height = 300;
        HiddenDesktop.Settle();
        Assert.Equal(560, window.ActualWidth);
        Assert.Equal(560, window.ActualHeight);
    });

    [Fact]
    public void 取り消して閉じても大きさを覚え設定の中身は変えない() => HiddenDesktop.Run(() =>
    {
        var main = Ui.OpenMain();
        string before = TestData.Load().SaveFormat;
        HiddenDesktop.WithDialog<SettingsWindow>(
            () => TestData.Call(main, "BtnSettings_Click", main, new RoutedEventArgs()),
            dialog =>
            {
                dialog.Width = 720;
                dialog.Height = 640;
                dialog.CmbSaveFormat.SelectedIndex = 1;
                HiddenDesktop.Settle();
                dialog.Close();
            });
        Assert.Equal(before, TestData.Load().SaveFormat);

        var reopened = Ui.OpenSettings();
        Assert.Equal(720, reopened.ActualWidth);
        Assert.Equal(640, reopened.ActualHeight);
    });

    [Fact]
    public void 画面より大きい値を覚えていても画面に収める() => HiddenDesktop.Run(() =>
    {
        TestData.Save(s => { s.SettingsWindowWidth = 99999; s.SettingsWindowHeight = 10; });
        var window = Ui.OpenSettings();
        Assert.True(window.ActualWidth <= SystemParameters.WorkArea.Width);
        Assert.Equal(560, window.ActualHeight);
    });

    [Fact]
    public void 文字を入力しないプルダウンに入力用の右クリックメニューが出ない() => HiddenDesktop.Run(() =>
    {
        var window = Ui.OpenSettings();
        Assert.True(OpensContextMenu(window.TxtSaveDir), "入力欄のメニューは残す");
        foreach (var combo in Ui.All<ComboBox>(window))
            Assert.False(OpensContextMenu(combo), combo.Name);
    });

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void 全タブの見た目を画像に残す(string theme) => HiddenDesktop.Run(() =>
    {
        ThemeManager.Apply(theme);
        var window = Ui.OpenSettings();
        window.Height = 1000;
        var tabs = Tabs(window);
        for (int i = 0; i < tabs.Items.Count; i++)
        {
            if (((TabItem)tabs.Items[i]!).Visibility != Visibility.Visible) continue;
            tabs.SelectedIndex = i;
            HiddenDesktop.Settle();
            Assert.True(((FrameworkElement)tabs.SelectedContent).ActualHeight > 0);
            Ui.Screenshot(window, $"settings-{theme}-{i}");
        }
    });

    private static TabControl Tabs(SettingsWindow window) => Ui.All<TabControl>(window).First();

    /// <summary>右クリックの合図を送り、アプリ側で止められなければ（＝このあとメニューが開くなら）true。</summary>
    private static bool OpensContextMenu(FrameworkElement element)
    {
        var args = (ContextMenuEventArgs)Activator.CreateInstance(typeof(ContextMenuEventArgs),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, [element, true], null)!;
        args.RoutedEvent = FrameworkElement.ContextMenuOpeningEvent;
        element.RaiseEvent(args);
        return element.ContextMenu != null && !args.Handled;
    }
}
