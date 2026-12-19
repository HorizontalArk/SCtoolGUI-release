using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace SCtoolGui.UiTests.Background;

/// <summary>
/// 裏だけで画面を動かす場所。Windows の「別のデスクトップ」を作り、その中で本体の画面を開く。
/// 普段のデスクトップには何も表示されず、フォーカス・マウス・キーボードにも影響しない。
/// 開いているほかのウィンドウも見えないので、撮影対象の一覧は常にテストが作ったものだけになる。
/// クリップボードだけは共有なので、裏のテストでは使わない。
/// </summary>
public static class HiddenDesktop
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr devmode, int flags, uint access, IntPtr attributes);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetThreadDesktop(IntPtr desktop);

    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();

    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(IntPtr reserved, uint apartment);

    private const uint ApartmentThreaded = 2;
    private const uint GenericAll = 0x10000000;
    private static readonly Lazy<Dispatcher> Ui = new(Start);

    /// <summary>画面のスレッドで動かし、例外はテストへそのまま返す。</summary>
    public static void Run(Action test)
    {
        ExceptionDispatchInfo? error = null;
        Ui.Value.Invoke(() =>
        {
            try { TestData.Reset(); test(); }
            catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); }
            finally { CloseAllWindows(); }
        });
        error?.Throw();
    }

    /// <summary>画面の更新（レイアウト・結び付け・予約された処理）が終わるまで待つ。</summary>
    public static void Settle()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.SystemIdle, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);
    }

    /// <summary>
    /// ダイアログを開く処理を動かし、開いたダイアログに対して body を行う。body で閉じなければ、あとで閉じる。
    /// </summary>
    public static void WithDialog<T>(Action open, Action<T> body) where T : Window
    {
        ExceptionDispatchInfo? error = null;
        bool ran = false;
        int tries = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        timer.Tick += (_, _) =>
        {
            var dialog = Application.Current.Windows.OfType<T>().FirstOrDefault(w => w.IsLoaded);
            if (dialog == null && ++tries < 100) return;
            timer.Stop();
            if (dialog == null) return;
            ran = true;
            try { Settle(); body(dialog); }
            catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); }
            finally { if (dialog.IsLoaded) dialog.Close(); }
        };
        timer.Start();
        open();
        timer.Stop();
        error?.Throw();
        Assert.True(ran, typeof(T).Name + " が開かなかった");
    }

    private static void CloseAllWindows()
    {
        foreach (Window w in Application.Current.Windows.OfType<Window>().ToArray()) w.Close();
        Settle();
    }

    private static Dispatcher Start()
    {
        Assert.True(AppIdentity.IsUiTest, "UiTest 構成でビルドされていない");
        Dispatcher? dispatcher = null;
        Exception? failure = null;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            try
            {
                IntPtr desktop = CreateDesktop("SCtoolGui-uitest-" + Environment.ProcessId, IntPtr.Zero, IntPtr.Zero, 0, GenericAll, IntPtr.Zero);
                // STA のスレッドは、始まった時点で COM の隠しウィンドウを持っていて、そのままではデスクトップを移せない。
                // いったん COM を終えて移り、移った先で始め直す
                CoUninitialize();
                if (desktop == IntPtr.Zero || !SetThreadDesktop(desktop))
                    throw new InvalidOperationException("別のデスクトップを作れない: " + Marshal.GetLastWin32Error());
                CoInitializeEx(IntPtr.Zero, ApartmentThreaded);
                Velopack.VelopackApp.Build().Run(); // 本体の Program.Main と同じく、画面より先に済ませる
                var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.InitializeComponent();
                App.RegisterWindowBehaviors();
                dispatcher = Dispatcher.CurrentDispatcher;
            }
            catch (Exception ex) { failure = ex; }
            ready.Set();
            if (failure == null) Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        if (failure != null) throw new TargetInvocationException(failure);
        return dispatcher!;
    }
}
