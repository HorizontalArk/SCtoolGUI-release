using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SCtoolGui
{
    /// <summary>
    /// Windows 標準の色選択ダイアログ（comdlg32）。WPF には色選択が無く、WinForms を丸ごと参照すると
    /// 配布サイズが増えるため直接呼ぶ。
    /// </summary>
    internal static class ColorPickerDialog
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct ChooseColorParams
        {
            public int StructSize;
            public IntPtr Owner;
            public IntPtr Instance;
            public uint Result;
            public IntPtr CustomColors;
            public uint Flags;
            public IntPtr CustomData;
            public IntPtr Hook;
            public IntPtr TemplateName;
        }

        [DllImport("comdlg32.dll", EntryPoint = "ChooseColorW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ChooseColor(ref ChooseColorParams p);

        private const uint CC_RGBINIT = 0x00000001;
        private const uint CC_FULLOPEN = 0x00000002;
        private const uint CC_ANYCOLOR = 0x00000100;

        /// <summary>ダイアログ左下の「作成した色」。アプリを開いている間だけ覚えておく。</summary>
        private static readonly uint[] CustomColors = CreateCustomColors();

        private static uint[] CreateCustomColors()
        {
            var colors = new uint[16];
            Array.Fill(colors, 0x00FFFFFFu);
            return colors;
        }

        /// <summary>色を選ばせる。決定したら "#RRGGBB"、取り消したら null を返す。</summary>
        /// <param name="owner">親ウィンドウ。</param>
        /// <param name="initialHex">はじめに選んでおく色。空なら黒。</param>
        public static string? Pick(Window owner, string? initialHex)
        {
            OverlayAppearanceLogic.TryParse(initialHex, out byte r, out byte g, out byte b);

            var pin = GCHandle.Alloc(CustomColors, GCHandleType.Pinned);
            try
            {
                var p = new ChooseColorParams
                {
                    StructSize = Marshal.SizeOf<ChooseColorParams>(),
                    Owner = new WindowInteropHelper(owner).Handle,
                    // COLORREF は 0x00BBGGRR
                    Result = (uint)(r | (g << 8) | (b << 16)),
                    CustomColors = pin.AddrOfPinnedObject(),
                    Flags = CC_RGBINIT | CC_FULLOPEN | CC_ANYCOLOR,
                };
                if (!ChooseColor(ref p)) return null;
                return OverlayAppearanceLogic.ToHex((byte)p.Result, (byte)(p.Result >> 8), (byte)(p.Result >> 16));
            }
            finally { pin.Free(); }
        }
    }
}
