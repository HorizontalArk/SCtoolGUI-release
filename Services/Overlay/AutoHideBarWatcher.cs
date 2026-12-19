using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace SCtoolGui
{
    /// <summary>
    /// 「自動的に隠す」タスクバーの出し入れを見張る。
    ///
    /// 自動的に隠す設定では、タスクバーが出ていてもモニターの作業領域は変わらない。代わりにタスクバーの
    /// ウィンドウ自体が画面外との間を動くので、その移動を WinEvent で受け取る（定期的な確認はしない）。
    /// 常時表示のタスクバーは作業領域から除かれているので、ここでは扱わない。
    /// </summary>
    internal sealed class AutoHideBarWatcher : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct APPBARDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        private delegate void WinEventProc(
            IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

        [DllImport("shell32.dll")]
        private static extern IntPtr SHAppBarMessage(uint message, ref APPBARDATA data);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(
            uint eventMin, uint eventMax, IntPtr module, WinEventProc proc, uint processId, uint threadId, uint flags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hook);

        private const uint ABM_GETAUTOHIDEBAREX = 0x0000000B;
        private const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
        private const uint WINEVENT_OUTOFCONTEXT = 0;
        private const int OBJID_WINDOW = 0;

        private static readonly ScreenEdge[] Edges =
            { ScreenEdge.Left, ScreenEdge.Top, ScreenEdge.Right, ScreenEdge.Bottom };

        /// <summary>見張っているタスクバーが動いたとき（UI スレッドで呼ばれる）。出し入れの動きの1段ごとに来る。</summary>
        public event Action? Moved;

        // 呼び出し中に回収されないよう、ネイティブへ渡すデリゲートを保持する
        private readonly WinEventProc _proc;
        private readonly List<IntPtr> _hooks = new();
        private List<(ScreenEdge Edge, IntPtr Handle)> _bars = new();
        private MonitorEntry? _monitor;

        public AutoHideBarWatcher()
        {
            _proc = OnWinEvent;
        }

        /// <summary>このモニターのタスクバーを見張る。null なら見張りをやめる。</summary>
        public void Watch(MonitorEntry? monitor)
        {
            _monitor = monitor;
            var bars = monitor != null ? FindBars(monitor) : new List<(ScreenEdge, IntPtr)>();
            if (bars.SequenceEqual(_bars)) return;

            Unhook();
            _bars = bars;

            // 同じスレッドのタスクバー（複数の端）を二重に受け取らないようまとめる
            var threads = new HashSet<(uint Process, uint Thread)>();
            foreach (var (_, handle) in bars)
            {
                uint thread = GetWindowThreadProcessId(handle, out uint process);
                if (thread == 0 || !threads.Add((process, thread))) continue;

                IntPtr hook = SetWinEventHook(
                    EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, _proc,
                    process, thread, WINEVENT_OUTOFCONTEXT);
                if (hook != IntPtr.Zero) _hooks.Add(hook);
            }
        }

        /// <summary>見張っているタスクバーの、いまの場所（論理ピクセル）。隠れている間はほとんどが画面の外にある。</summary>
        public IEnumerable<(ScreenEdge Edge, ScreenArea Area)> CurrentBars()
        {
            if (_monitor == null) yield break;
            foreach (var (edge, handle) in _bars)
            {
                if (GetWindowRect(handle, out RECT r))
                    yield return (edge, _monitor.ToLogical(r.Left, r.Top, r.Right, r.Bottom));
            }
        }

        /// <summary>モニターの各端に登録された、自動的に隠すバーを探す。</summary>
        private static List<(ScreenEdge, IntPtr)> FindBars(MonitorEntry monitor)
        {
            var bars = new List<(ScreenEdge, IntPtr)>();
            foreach (var edge in Edges)
            {
                var data = new APPBARDATA
                {
                    cbSize = Marshal.SizeOf<APPBARDATA>(),
                    uEdge = (uint)edge,
                    rc = new RECT
                    {
                        Left = monitor.PixelLeft,
                        Top = monitor.PixelTop,
                        Right = monitor.PixelLeft + monitor.PixelWidth,
                        Bottom = monitor.PixelTop + monitor.PixelHeight,
                    },
                };
                IntPtr handle = SHAppBarMessage(ABM_GETAUTOHIDEBAREX, ref data);
                if (handle != IntPtr.Zero) bars.Add((edge, handle));
            }
            return bars;
        }

        private void OnWinEvent(
            IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (idObject != OBJID_WINDOW) return;
            foreach (var (_, handle) in _bars)
            {
                if (handle != hwnd) continue;
                Moved?.Invoke();
                return;
            }
        }

        private void Unhook()
        {
            foreach (IntPtr hook in _hooks) UnhookWinEvent(hook);
            _hooks.Clear();
        }

        public void Dispose()
        {
            Unhook();
            _bars = new();
            _monitor = null;
        }
    }
}
