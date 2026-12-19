using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Threading;

namespace SCtoolGui.UiTests.Interactive;

/// <summary>
/// 実際の画面に、テスト用ビルドの SCtool と使い捨ての撮影対象を出して操作する。
/// 終わったら両方を閉じ、マウスの位置と、前面にあったウィンドウを元に戻す。
/// </summary>
internal sealed class RealApp : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private const ushort Ctrl = 0x11, Shift = 0x10, Alt = 0x12, F24 = 0x87;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);

    private readonly IntPtr _previousForeground = GetForegroundWindow();
    private readonly Input.Point _previousCursor;
    private readonly Dispatcher _targetDispatcher;
    private readonly Process _process;

    public AutomationElement Main { get; }

    public RealApp()
    {
        Input.GetCursorPos(out _previousCursor);
        TestData.Reset();
        _targetDispatcher = ShowTarget();
        try
        {
            TestData.Save(s =>
            {
                var target = TargetRegistry.GetOrAdd(s.Targets, Environment.ProcessPath!, TargetWindow.Title);
                s.LastSelectedTargetKey = target.Key;
                s.LastSelectedWindow = TargetWindow.Title;
                s.PreviewToastMode = PreviewToastMode.Off;
            });
            _process = Process.Start(Path.Combine(AppContext.BaseDirectory, "SCtoolGui.exe"));
            Main = WaitWindow(AppIdentity.MainWindowTitle);
            Thread.Sleep(1500); // 起動時のプレビュー取得と、前面へ戻す処理が終わるのを待つ
        }
        catch { Dispose(); throw; }
    }

    public static void PressCaptureHotkey() => Input.Press(Ctrl, Shift, Alt, F24);

    public static string[] Images => Directory.GetFiles(TestData.SaveDirectory);

    public AutomationElement WaitWindow(string title)
        => Wait(() => FindWindow(title) is { } handle && handle != IntPtr.Zero ? AutomationElement.FromHandle(handle) : null, "ウィンドウ " + title);

    /// <summary>テスト用の SCtool が出しているウィンドウだけから探す（画面全体を探すと、ほかのアプリの数だけ遅くなる）。</summary>
    private IntPtr? FindWindow(string title)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((handle, _) =>
        {
            GetWindowThreadProcessId(handle, out uint pid);
            if (pid != _process.Id || !IsWindowVisible(handle)) return true;
            var text = new StringBuilder(256);
            GetWindowText(handle, text, text.Capacity);
            if (text.ToString() != title) return true;
            found = handle;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    public static void Invoke(AutomationElement window, string automationId)
    {
        var element = Wait(() => window.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, automationId)), "部品 " + automationId);
        ((InvokePattern)element.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }

    public static T Wait<T>(Func<T?> get, string what) where T : class
    {
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < Timeout)
        {
            if (get() is T found) return found;
            Thread.Sleep(50);
        }
        throw new TimeoutException(what + " を待ったが現れなかった");
    }

    public static void WaitUntil(Func<bool> condition, string what) => Wait(() => condition() ? "" : null, what);

    public void Dispose()
    {
        if (_process is { HasExited: false }) { _process.Kill(); _process.WaitForExit(); }
        _targetDispatcher.InvokeShutdown();
        Input.MoveTo(_previousCursor);
        SetForegroundWindow(_previousForeground);
    }

    private static Dispatcher ShowTarget()
    {
        Dispatcher? dispatcher = null;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            var window = TargetWindow.Create();
            window.ContentRendered += (_, _) => ready.Set();
            window.Show();
            dispatcher = Dispatcher.CurrentDispatcher;
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!ready.Wait(Timeout)) throw new TimeoutException("撮影対象のウィンドウを出せなかった");
        return dispatcher!;
    }
}
