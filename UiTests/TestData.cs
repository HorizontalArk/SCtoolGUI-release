using System.Reflection;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SCtoolGui.UiTests;

/// <summary>テスト用の設定と画像。すべて一時フォルダに置き、テストのたびに作り直す。</summary>
public static class TestData
{
    private const uint F24 = 0x87;
    private const uint CtrlShiftAlt = 7;

    public static string SaveDirectory => Path.Combine(AppIdentity.DataRoot, "images");
    private static string SettingsFile => Path.Combine(AppIdentity.DataRoot, AppIdentity.DataFolderName, "cut_settings.json");

    public static void Reset()
    {
        Assert.True(AppIdentity.IsUiTest, "UiTest 構成でビルドされていない");
        if (Directory.Exists(AppIdentity.DataRoot)) Directory.Delete(AppIdentity.DataRoot, recursive: true);
        Directory.CreateDirectory(SaveDirectory);
        Save(_ => { });
    }

    /// <summary>設定ファイルを書く。本体を開く前に呼ぶ。</summary>
    public static void Save(Action<AppSettings> change)
    {
        var settings = new AppSettings
        {
            SaveDirectory = SaveDirectory,
            // 普段使われない組み合わせにして、ほかのアプリのホットキーを奪わない
            HotkeyModifiers = CtrlShiftAlt,
            HotkeyKey = F24,
            PlayShutterSound = false,
            AutoCopyClipboard = false, // クリップボードは普段のデスクトップと共有なので触らない
        };
        change(settings);
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
        File.WriteAllText(SettingsFile, JsonSerializer.Serialize(settings));
    }

    public static AppSettings Load() => JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsFile))!;

    public static string CreateImage(string name, Color color, int width = 320, int height = 180)
    {
        byte[] pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4)
            (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (color.B, color.G, color.R, 255);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4)));
        string path = Path.Combine(SaveDirectory, name);
        using var stream = File.Create(path);
        encoder.Save(stream);
        return path;
    }

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    /// <summary>本体の非公開の状態を読み書きする。名前が変わったら、黙って通らずに失敗させる。</summary>
    public static T? Get<T>(object target, string field)
        => (T?)(target.GetType().GetField(field, Any) ?? throw new MissingFieldException(field)).GetValue(target);

    public static void Set(object target, string field, object? value)
        => (target.GetType().GetField(field, Any) ?? throw new MissingFieldException(field)).SetValue(target, value);

    public static object? Call(object target, string method, params object?[] args)
    {
        try { return (target.GetType().GetMethod(method, Any) ?? throw new MissingMethodException(method)).Invoke(target, args); }
        catch (TargetInvocationException ex) when (ex.InnerException != null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(ex.InnerException);
            throw;
        }
    }
}
