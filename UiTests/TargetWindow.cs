using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SCtoolGui.UiTests;

/// <summary>
/// 撮影の対象にする使い捨てのウィンドウ。実在のアプリ（メモ帳など）は、前に開いた内容が見えたり、
/// 1つも開いていなかったりするので使わない。全体を1色で塗り、正しく撮れたかを色で確かめられるようにする。
/// </summary>
internal static class TargetWindow
{
    public const string Title = "SCtool テスト用ウィンドウ";
    public static readonly Color Color = Color.FromRgb(200, 30, 160);

    public static Window Create() => new()
    {
        Title = Title,
        WindowStartupLocation = WindowStartupLocation.Manual,
        Left = 200, Top = 200, Width = 480, Height = 360,
        // 中身が空だと、表示が済んだ合図（ContentRendered）が来ない
        Content = new Border { Background = new SolidColorBrush(Color) },
    };
}
