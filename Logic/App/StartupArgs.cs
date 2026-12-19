using System.Collections.Generic;
using System.Linq;

namespace SCtoolGui
{
    /// <summary>起動時の引数。アプリが自分を起動し直すときに、次の起動へ伝えることを渡す。</summary>
    public static class StartupArgs
    {
        /// <summary>
        /// ウィンドウの指定を引き継ぐ。管理者としての再起動と、アップデート後の再起動で付ける
        /// （利用者から見れば使い続けている途中なので、「起動するたびに外す」の対象にしない）。
        /// </summary>
        public const string KeepTarget = "--keep-target";

        /// <summary>起動時にウィンドウの指定を外すか。</summary>
        public static bool ShouldClearTarget(bool clearOnStartup, IEnumerable<string> args)
            => clearOnStartup && !args.Contains(KeepTarget);
    }
}
