using System;
using System.Windows;

namespace SCtoolGui
{
    public partial class App : Application
    {
        /// <summary>全ウィンドウに共通の振る舞いを登録する。画面テストでも同じ状態にするため、起動処理から分けている。</summary>
        internal static void RegisterWindowBehaviors()
        {
            // フォーカスが動くたびに背景の色味が変わらないよう、全ウィンドウで Mica を切って単色にする
            SolidBackdrop.Register();

            // キャプチャから除外したウィンドウのメニューやツールチップも、撮影に写らないようにする
            PopupCaptureExclusion.Register();

            ComboBoxContextMenuGuard.Register();
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            RegisterWindowBehaviors();

            try
            {
                // 初回セットアップウィザードは、MainWindow の表示完了後（Loaded）に
                // その前面へモーダル表示する（MainWindow.ShowSetupWizardIfNeeded）。
                // 設定は MainWindow 自身の SettingsManager を使うため、保存内容が同セッションに反映される。
                var mainWindow = new MainWindow();
                mainWindow.Show();
            }
            catch (Exception ex)
            {
                // 画面の準備そのものに失敗しているかもしれないので、ここだけは Windows 標準のダイアログを使う
                MessageBox.Show($"起動エラー: {ex.Message}\n{ex.StackTrace}");
            }
        }
    }
}
