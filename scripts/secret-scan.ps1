# 秘密情報の検出。pre-release-check.ps1 と pre-push-check.ps1 から読み込んで使う。
# 検出できるのは開発者モードの合言葉と、代表的な形式の鍵・トークンだけ。

# .gitignore の「秘密情報」「AI 向けの開発規約」と揃える
$forbiddenFilePattern = '(^|/)(developer\.key|CLAUDE(\.local)?\.md|\.claude/.+|cut_settings\.json|\.env(\..+)?|.+\.(pfx|p12|pem|snk))$'
$secretPattern = '-----BEGIN [A-Z ]*PRIVATE KEY-----|\bgh[pousr]_[A-Za-z0-9]{36,}|\bgithub_pat_[A-Za-z0-9_]{50,}|\bAKIA[0-9A-Z]{16}\b|\bsk-[A-Za-z0-9_-]{32,}|\bxox[abprs]-[A-Za-z0-9-]{10,}'

# 合言葉は平文を知らなくても、語ごとのハッシュを埋め込み値と比べれば見つけられる。
$gateSource = [IO.File]::ReadAllText((Join-Path (Split-Path -Parent $PSScriptRoot) 'Logic/App/DeveloperModeGate.cs'))
$gateMatch = [regex]::Match($gateSource, 'ExpectedHashHex\s*=\s*"([0-9a-fA-F]{64})"')
if (-not $gateMatch.Success) { throw 'DeveloperModeGate.cs から合言葉のハッシュを読み取れませんでした。secret-scan.ps1 を直してください' }
$passphraseHash = $gateMatch.Groups[1].Value
$sha256 = [System.Security.Cryptography.SHA256]::Create()
$hashCache = @{}

function Test-ForbiddenFile([string]$Path) { $Path -match $forbiddenFilePattern }

# 見つかった種類の名前だけを返す。ログに残らないよう、値そのものは返さない。
function Find-Secret([string]$Line) {
    if ($Line -match $secretPattern) { '鍵やトークンらしい文字列' }
    # 行全体・空白区切り・引用符区切り・記号を除いた語のどれかが合言葉なら検出する
    $candidates = @($Line.Trim()) + ($Line -split '\s+') + ($Line -split '["''`]') + ($Line -split '[^A-Za-z0-9_\-]+')
    foreach ($c in $candidates) {
        if ($c.Length -lt 6) { continue }
        if (-not $hashCache.ContainsKey($c)) {
            $hex = [BitConverter]::ToString($sha256.ComputeHash([Text.Encoding]::UTF8.GetBytes($c))) -replace '-', ''
            $hashCache[$c] = ($hex -eq $passphraseHash)
        }
        if ($hashCache[$c]) { '開発者モードの合言葉'; return }
    }
}
