using System;
using System.Diagnostics;
using System.IO;

namespace SCtoolGui
{
    /// <summary>
    /// 画像・フォルダ・リンクを、既定のアプリで開く。
    /// SCtool が管理者で動いているときにそのまま開くと、画像ビューアーやブラウザーまで管理者権限になる。
    /// それを避けるため、通常の権限で動いているデスクトップ（エクスプローラー）に開いてもらう。
    /// </summary>
    public static class ExternalLauncher
    {
        private static readonly Guid ShellWindowsClsid = new("9BA05972-F6A8-11CF-A442-00A0C90A8F39");

        // IShellWindows.FindWindowSW の引数（SWC_DESKTOP / SWFO_NEEDDISPATCH）
        private const int DesktopWindowClass = 8;
        private const int NeedDispatch = 1;

        /// <summary>アプリが作ったファイルか、固定の URL を既定のアプリで開く。開けなければ例外を投げる。</summary>
        public static void Open(string target)
        {
            if (ProcessElevation.IsCurrentProcessElevated()) OpenViaDesktop(target);
            else Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }

        /// <summary>フォルダをエクスプローラーで開く。開けなければ例外を投げる。</summary>
        public static void OpenFolder(string path)
        {
            if (ProcessElevation.IsCurrentProcessElevated())
            {
                // 末尾の区切りが無いと、同じ名前の実行ファイル（Foo と Foo.exe）のほうを開くことがある
                OpenViaDesktop(Path.TrimEndingDirectorySeparator(path) + Path.DirectorySeparatorChar);
                return;
            }
            // 名前だけで起動すると、アプリのフォルダに置かれた同名の偽物を先に見つけてしまう
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            // 引用しないと、カンマを含むパスが引数の区切りとみなされて別の場所が開く
            Process.Start(explorer, $"\"{path}\"");
        }

        /// <summary>
        /// デスクトップに開いてもらう。失敗しても、管理者のまま開くことはしない（例外を投げる）。
        /// </summary>
        private static void OpenViaDesktop(string target)
        {
            Type type = Type.GetTypeFromCLSID(ShellWindowsClsid, throwOnError: true)!;
            dynamic windows = Activator.CreateInstance(type)!;
            int hwnd = 0;
            dynamic? desktop = windows.FindWindowSW(0, 0, DesktopWindowClass, ref hwnd, NeedDispatch);
            if (desktop == null) throw new InvalidOperationException(UiText.Launcher_DesktopNotFound_Error);
            desktop.Document.Application.ShellExecute(target);
        }
    }
}
