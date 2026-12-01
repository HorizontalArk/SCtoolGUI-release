using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SCtoolGui
{
    /// <summary>
    /// 実行ファイルのアイコンを取得してキャッシュする。
    /// ウィンドウ一覧は数秒ごとに再取得されるため、exe パス単位で1回だけ抽出する。
    /// <para>
    /// 優先順は「実行ファイルに埋め込まれたアイコン → ウィンドウのアイコン → 拡張子の関連付けアイコン」。
    /// 実行ファイルが実行中ロックされている、アイコンを持たない、などで抽出できない場合があり、
    /// そのとき ExtractAssociatedIcon は失敗せず拡張子に応じた汎用アイコン（.bin なら白紙）を返すため、
    /// 関連付けアイコンは最後の手段にする。
    /// </para>
    /// </summary>
    public static class ProcessIconCache
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern uint ExtractIconEx(string lpszFile, int nIconIndex, out IntPtr phiconLarge, IntPtr phiconSmall, uint nIcons);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeoutMs, out IntPtr result);

        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
        private static extern IntPtr GetClassLongPtr(IntPtr hWnd, int nIndex);

        private const uint WM_GETICON = 0x007F;
        private const int ICON_BIG = 1;
        private const int ICON_SMALL2 = 2;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private const uint GetIconTimeoutMs = 50;
        private const int GCLP_HICON = -14;
        private const int GCLP_HICONSM = -34;

        /// <summary>確定したアイコン（埋め込み、またはウィンドウから取得できたもの）。</summary>
        private static readonly Dictionary<string, ImageSource> _cache =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// 埋め込みアイコンを取得できなかった exe の、仮の関連付けアイコン。
        /// 起動直後などでウィンドウのアイコンがまだ無い場合があるため、確定扱いにはしない。
        /// </summary>
        private static readonly Dictionary<string, ImageSource?> _fallback =
            new(StringComparer.OrdinalIgnoreCase);

        /// <param name="hWnd">アイコンを借りるウィンドウ。未起動の対象なら IntPtr.Zero。</param>
        public static ImageSource? Get(string? exePath, IntPtr hWnd)
        {
            if (string.IsNullOrEmpty(exePath)) return FromWindow(hWnd);
            if (_cache.TryGetValue(exePath, out var cached)) return cached;

            bool knownWithoutEmbedded = _fallback.TryGetValue(exePath, out var fallback);

            var img = (knownWithoutEmbedded ? null : FromEmbedded(exePath)) ?? FromWindow(hWnd);
            if (img != null)
            {
                _cache[exePath] = img;
                return img;
            }

            if (!knownWithoutEmbedded)
            {
                fallback = FromAssociation(exePath);
                _fallback[exePath] = fallback;
            }
            return fallback;
        }

        /// <summary>実行ファイルに埋め込まれたアイコン。無い・読めない場合は null。</summary>
        private static ImageSource? FromEmbedded(string exePath)
        {
            IntPtr hIcon = IntPtr.Zero;
            try
            {
                uint count = ExtractIconEx(exePath, 0, out hIcon, IntPtr.Zero, 1);
                return count == uint.MaxValue ? null : ToImage(hIcon);
            }
            catch { return null; }
            finally
            {
                if (hIcon != IntPtr.Zero) DestroyIcon(hIcon);
            }
        }

        /// <summary>
        /// ウィンドウに設定されたアイコン。無ければ null。
        /// 得られるハンドルは相手の持ち物なので破棄しない。
        /// </summary>
        private static ImageSource? FromWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return null;

            return ToImage(QueryWindowIcon(hWnd, ICON_BIG))
                ?? ToImage(GetClassLongPtr(hWnd, GCLP_HICON))
                ?? ToImage(QueryWindowIcon(hWnd, ICON_SMALL2))
                ?? ToImage(GetClassLongPtr(hWnd, GCLP_HICONSM));
        }

        /// <summary>応答しない相手に引きずられて UI が止まらないよう、短いタイムアウトで問い合わせる。</summary>
        private static IntPtr QueryWindowIcon(IntPtr hWnd, int kind)
        {
            IntPtr ok = SendMessageTimeout(
                hWnd, WM_GETICON, (IntPtr)kind, IntPtr.Zero, SMTO_ABORTIFHUNG, GetIconTimeoutMs, out IntPtr hIcon);
            return ok == IntPtr.Zero ? IntPtr.Zero : hIcon;
        }

        private static ImageSource? FromAssociation(string exePath)
        {
            try
            {
                using var ico = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
                return ico == null ? null : ToImage(ico.Handle);
            }
            catch { return null; /* 権限不足・パス不正などは無視（アイコン無し） */ }
        }

        private static ImageSource? ToImage(IntPtr hIcon)
        {
            if (hIcon == IntPtr.Zero) return null;
            try
            {
                var img = Imaging.CreateBitmapSourceFromHIcon(
                    hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                img.Freeze(); // 別スレッドや長期保持でも安全にする
                return img;
            }
            catch { return null; /* 相手が先に破棄した等 */ }
        }
    }
}
