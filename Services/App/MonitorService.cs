using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;

namespace SCtoolGui
{
    /// <summary>モニター1台分の情報。Bounds / WorkArea は WPF の論理ピクセル、Pixel～ は OS の座標。</summary>
    public sealed record MonitorEntry(
        string DeviceName, bool IsPrimary, int PixelLeft, int PixelTop, int PixelWidth, int PixelHeight,
        ScreenArea Bounds, ScreenArea WorkArea)
    {
        /// <summary>OS の座標の矩形を、このモニターの Bounds と同じ拡大率で論理ピクセルに直す。</summary>
        public ScreenArea ToLogical(int left, int top, int right, int bottom)
        {
            double sx = Bounds.Width > 0 ? PixelWidth / Bounds.Width : 1;
            double sy = Bounds.Height > 0 ? PixelHeight / Bounds.Height : 1;
            return new ScreenArea(left / sx, top / sy, (right - left) / sx, (bottom - top) / sy);
        }

        /// <summary>設定画面に出す名前。例：「ディスプレイ 2（2560×1080）」「ディスプレイ 1・メイン（1920×1080）」。</summary>
        public string DisplayName
        {
            get
            {
                int n = OverlayLogic.MonitorNumber(DeviceName);
                string name = n > 0 ? string.Format(UiText.Monitor_Name, n) : DeviceName;
                if (IsPrimary) name += UiText.Monitor_PrimarySuffix;
                return $"{name}（{PixelWidth}×{PixelHeight}）";
            }
        }

        /// <summary>読み上げソフトなどにも設定画面と同じ名前を返す。</summary>
        public override string ToString() => DisplayName;
    }

    /// <summary>つながっているモニターを列挙する。</summary>
    public static class MonitorService
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);

        private const uint MONITORINFOF_PRIMARY = 1;

        /// <summary>
        /// モニターの一覧（メインが先頭、あとは番号順）。座標は dpiSource の拡大率で論理ピクセルに直す。
        /// </summary>
        public static List<MonitorEntry> GetAll(Visual? dpiSource = null)
        {
            double scaleX = 1, scaleY = 1;
            var visual = dpiSource ?? Application.Current?.MainWindow;
            if (visual != null)
            {
                try
                {
                    var dpi = VisualTreeHelper.GetDpi(visual);
                    scaleX = dpi.DpiScaleX; scaleY = dpi.DpiScaleY;
                }
                catch { /* まだ表示されていない画面では取れないことがある。等倍として扱う */ }
            }

            var list = new List<MonitorEntry>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr hdc, ref RECT r, IntPtr d) =>
            {
                var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
                if (GetMonitorInfo(h, ref info))
                {
                    list.Add(new MonitorEntry(
                        info.szDevice ?? "",
                        (info.dwFlags & MONITORINFOF_PRIMARY) != 0,
                        info.rcMonitor.Left,
                        info.rcMonitor.Top,
                        info.rcMonitor.Right - info.rcMonitor.Left,
                        info.rcMonitor.Bottom - info.rcMonitor.Top,
                        ToArea(info.rcMonitor, scaleX, scaleY),
                        ToArea(info.rcWork, scaleX, scaleY)));
                }
                return true;
            }, IntPtr.Zero);

            return list
                .OrderByDescending(m => m.IsPrimary)
                .ThenBy(m => OverlayLogic.MonitorNumber(m.DeviceName))
                .ToList();
        }

        /// <summary>デバイス名のモニターを返す。空やつながっていない場合はメインモニター。</summary>
        public static MonitorEntry? Find(string? deviceName, Visual? dpiSource = null)
        {
            var all = GetAll(dpiSource);
            return all.FirstOrDefault(m => !string.IsNullOrEmpty(deviceName) && m.DeviceName == deviceName)
                ?? all.FirstOrDefault(m => m.IsPrimary)
                ?? all.FirstOrDefault();
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

        private const uint MONITOR_DEFAULTTONEAREST = 2;

        /// <summary>ウィンドウが一番多く重なっているモニター。取れなければメインモニター。</summary>
        public static MonitorEntry? FromWindow(IntPtr hwnd, Visual? dpiSource = null)
        {
            string device = "";
            if (hwnd != IntPtr.Zero)
            {
                IntPtr h = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
                if (h != IntPtr.Zero && GetMonitorInfo(h, ref info)) device = info.szDevice ?? "";
            }
            return Find(device, dpiSource);
        }

        private static ScreenArea ToArea(RECT r, double sx, double sy)
            => new(r.Left / sx, r.Top / sy, (r.Right - r.Left) / sx, (r.Bottom - r.Top) / sy);
    }
}
