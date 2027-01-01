using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SCtoolGui;

namespace SCtoolGui.Tests
{
    public class SetupCompletedTests
    {
        [Fact]
        public void SetupCompletedの既定はfalse()
        {
            var s = new AppSettings();
            Assert.False(s.SetupCompleted);
            Assert.Equal(0, s.SetupVersion);
        }

        [Fact]
        public void SetupVersionはシリアライズ往復で保持される()
        {
            var s = new AppSettings { SetupCompleted = true, SetupVersion = 2 };
            string json = JsonSerializer.Serialize(s);
            var back = JsonSerializer.Deserialize<AppSettings>(json)!;
            Assert.True(back.SetupCompleted);
            Assert.Equal(2, back.SetupVersion);
        }

        [Fact]
        public void 旧設定JSONにフラグが無ければ未実施扱い()
        {
            string json = "{\"SaveDirectory\":\"C:/x\"}";
            var back = JsonSerializer.Deserialize<AppSettings>(json)!;
            SettingsManager.Migrate(back);
            Assert.False(back.SetupCompleted);
            Assert.Equal(0, back.SetupVersion);
        }

        [Fact]
        public void 版を持つ前に済ませた人は版1扱いになり増えた区画だけ出る()
        {
            string json = "{\"SaveDirectory\":\"C:/x\",\"SetupCompleted\":true}";
            var back = JsonSerializer.Deserialize<AppSettings>(json)!;
            SettingsManager.Migrate(back);

            Assert.Equal(SetupWizardPlan.LegacyCompletedVersion, back.SetupVersion);
            var shown = SetupWizardPlan.SectionsToShow(back.SetupVersion);
            Assert.DoesNotContain(SetupSection.Shortcuts, shown);
            Assert.DoesNotContain(SetupSection.SaveLocation, shown);
            Assert.Contains(SetupSection.FileName, shown);
        }

        [Fact]
        public void 移行は済ませた版を下げない()
        {
            var s = new AppSettings { SetupCompleted = true, SetupVersion = 2 };
            SettingsManager.Migrate(s);
            Assert.Equal(2, s.SetupVersion);
        }

        [Theory]
        [InlineData(0, true, true)]                                  // 未実施＆インストール済み → 出す
        [InlineData(1, true, true)]                                  // 古い版を済ませた → 増えた分を出す
        [InlineData(SetupWizardPlan.CurrentVersion, true, false)]    // 今の版を済ませた → 出さない
        [InlineData(0, false, false)]                                // ポータブル/開発 → 出さない
        public void ウィザード表示判定(int completedVersion, bool installed, bool expected)
        {
            Assert.Equal(expected, SetupWizardPlan.ShouldShow(completedVersion, installed));
        }

        [Fact]
        public void 未実施なら全区画を出す()
        {
            Assert.Equal(
                SetupWizardPlan.Sections.Select(s => s.Section),
                SetupWizardPlan.SectionsToShow(0));
        }

        [Fact]
        public void 版の上げ忘れがない()
        {
            // 区画を足したのに版を上げ忘れる／版だけ上げて区画を足し忘れる、のどちらも検出する
            int newest = SetupWizardPlan.Sections.Max(s => s.AddedIn);
            Assert.Equal(SetupWizardPlan.CurrentVersion, newest);
            Assert.All(SetupWizardPlan.Sections, s => Assert.InRange(s.AddedIn, 1, SetupWizardPlan.CurrentVersion));
            Assert.Equal(
                SetupWizardPlan.Sections.Count,
                SetupWizardPlan.Sections.Select(s => s.Section).Distinct().Count());
        }

        // ===== 設定とウィザードの突き合わせ =====
        // 設定（AppSettings）を足すたびに、ウィザードに入れるかを判断させるためのテスト。
        // 新しい設定を足すと「どちらにも分類されていない」で失敗するので、
        // 入れるなら区画を足して SetupWizardPlan.CurrentVersion を上げ、InWizard に加える。
        // 入れないなら NotInWizard に理由つきで加える。

        /// <summary>ウィザードで選べる設定。</summary>
        private static readonly HashSet<string> InWizard = new()
        {
            "SaveDirectory", "SaveInWindowNameFolder",            // SaveLocation
            "SaveFormat", "FileNameOrder",                        // FileName
            "HotkeyModifiers", "HotkeyKey",                       // Hotkey
            "Theme", "PreviewOrientation",                        // Appearance
            "OverlayMode",                                        // Overlay
            "PreviewToastMode",                                   // PreviewToast（版3）
        };

        /// <summary>ウィザードに入れないと判断した設定。</summary>
        private static readonly HashSet<string> NotInWizard = new()
        {
            // 内部状態・自動保存（ユーザーが選ぶものではない）
            "CutSettings", "Targets", "LastSelectedTargetKey", "LastSelectedWindow",
            "WindowLeft", "WindowTop", "WindowMaximized", "SettingsWindowWidth", "SettingsWindowHeight",
            "HorizontalWindowWidth", "HorizontalWindowHeight", "VerticalWindowWidth", "VerticalWindowHeight",
            "VerticalOperationsWidth", "PopoutLeft", "PopoutTop", "PopoutWidth", "PopoutHeight",
            "PopoutToolbarCollapsed", "OverlayCustomX", "OverlayCustomY", "OverlayCustomAspect",
            "SetupCompleted", "SetupVersion",
            // 詳細設定で十分（初回に決める必要が薄い）
            "AppTopmost", "ResetSettingsOnWindowChange", "AutoCopyClipboard", "CopyAsFileToo", "AlwaysCopyAsSpoiler", "ClearTargetOnStartup",
            "UnifyCaptureAndPreviewFocus", "RestoreFocusToToolOnCapture", "RestoreFocusToToolOnPreview",
            "UseWindowTitleForFileName", "CopySource", "AlwaysRunAsAdmin", "IconPath",
            "VerticalPreviewSide", "PreviewAutoSwitch",
            "OverlayMonitor", "OverlayPosition", "OverlayTransparency", "OverlayIconColor", "OverlayBackColor",
            // プレビュー通知の細かい設定（設定画面と配置モードで決める）
            "PreviewToastShowWhenPoppedOut", "PreviewToastMonitor", "PreviewToastPosition",
            "PreviewToastCustomEdge", "PreviewToastCustomAlong", "PreviewToastSize", "PreviewToastTransparency",
            "PreviewToastShowDetails", "PreviewToastShowBorder", "PreviewToastBorderWidth", "PreviewToastAvoidOverlay", "PreviewToastAnimation", "PreviewToastDuration",
            "PreviewToastBurst", "PreviewToastClick",
            // ユーザーの判断で外した（2026-12-13）
            "PlayShutterSound", "ShutterVolume",
            // 開発者向け
            "DeveloperModeEnabled", "IncludePrereleases",
        };

        [Fact]
        public void すべての設定がウィザードに入れるか分類されている()
        {
            var all = typeof(AppSettings).GetProperties().Select(p => p.Name).ToList();
            var unclassified = all.Where(n => !InWizard.Contains(n) && !NotInWizard.Contains(n)).ToList();
            Assert.True(unclassified.Count == 0,
                "新しい設定が増えています。初回セットアップウィザードに入れるか判断し、" +
                "このテストの InWizard か NotInWizard に分類してください（入れるなら SetupWizardPlan.CurrentVersion も上げる）: " +
                string.Join(", ", unclassified));

            var stale = InWizard.Concat(NotInWizard).Where(n => !all.Contains(n)).ToList();
            Assert.True(stale.Count == 0, "存在しない設定が分類に残っています: " + string.Join(", ", stale));
            Assert.Empty(InWizard.Intersect(NotInWizard));
        }

        // ===== 保存名の並び順の既定 =====

        [Fact]
        public void 新規インストールの並び順は日付が先()
        {
            Assert.Equal(CaptureFileNameOrder.TimeFirst, SettingsManager.CreateFreshSettings().FileNameOrder);
        }

        [Fact]
        public void 並び順を持たない古い設定は保存名が先のまま()
        {
            string json = "{\"SaveDirectory\":\"C:/x\"}";
            var back = JsonSerializer.Deserialize<AppSettings>(json)!;
            SettingsManager.Migrate(back);
            Assert.Equal(CaptureFileNameOrder.NameFirst, back.FileNameOrder);
        }
    }
}
