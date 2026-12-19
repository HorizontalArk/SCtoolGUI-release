namespace SCtoolGui.UiTests.Interactive;

/// <summary>
/// 実際の画面・マウス・キーボードを使うテスト。動いている間は PC を操作できないので、
/// 使う人の承認を得て scripts/ui-test.ps1 -Interactive で始めたときだけ動く。ほかの方法では必ず飛ばす。
/// </summary>
public sealed class InteractiveFactAttribute : FactAttribute
{
    public InteractiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("SCTOOL_UITEST_INTERACTIVE") != "1")
            Skip = "画面を使うテスト。承認を得てから scripts/ui-test.ps1 -Interactive で実行する";
    }
}
