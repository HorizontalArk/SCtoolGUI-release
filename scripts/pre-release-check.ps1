<#
.SYNOPSIS
  リリース前チェック。1つでも失敗すると終了コード 1 を返す。
.DESCRIPTION
  release.yml が公開の前に必ず実行する。タグを打つ前に手元でも実行できる:
    powershell -ExecutionPolicy Bypass -File scripts\pre-release-check.ps1 -Tag v1.2.3
  -Tag を省くとリリースノートの確認だけを飛ばす。
  混入チェックの対象は Git 管理下の現在のファイルで、過去の履歴は見ない。
#>
param([string]$Tag = '')

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root
$failures = New-Object System.Collections.Generic.List[string]

function Write-Check([string]$Name, [string[]]$Problems) {
    if ($Problems.Count -eq 0) { Write-Host "[OK] $Name"; return }
    Write-Host "[NG] $Name"
    foreach ($p in $Problems) { Write-Host "     $p" }
    $failures.Add($Name)
}

# ===== リリースノート =====
if ($Tag) {
    $note = "release-notes/$Tag.md"
    $problems = @()
    if (-not (Test-Path -LiteralPath $note)) { $problems += "$note がありません" }
    elseif ([string]::IsNullOrWhiteSpace([IO.File]::ReadAllText((Join-Path $root $note)))) { $problems += "$note が空です" }
    Write-Check 'リリースノート' $problems
}

# ===== 秘密情報・個人設定の混入 =====
$files = @((& git -c core.quotepath=false ls-files) | Where-Object { $_ })
if ($LASTEXITCODE -ne 0 -or $files.Count -eq 0) { throw 'Git 管理下のファイル一覧を取得できませんでした' }

$forbidden = '(^|/)(developer\.key|cut_settings\.json|\.env(\..+)?|.+\.(pfx|p12|pem|snk))$'
Write-Check '公開してはいけないファイル' @($files | Where-Object { $_ -match $forbidden })

# 合言葉は平文を知らなくても、語ごとのハッシュを埋め込み値と比べれば見つけられる。
$gate = [IO.File]::ReadAllText((Join-Path $root 'Logic/DeveloperModeGate.cs'))
$m = [regex]::Match($gate, 'ExpectedHashHex\s*=\s*"([0-9a-fA-F]{64})"')
if (-not $m.Success) { throw 'DeveloperModeGate.cs から合言葉のハッシュを読み取れませんでした。このスクリプトを直してください' }
$expected = $m.Groups[1].Value

$secretPattern = '-----BEGIN [A-Z ]*PRIVATE KEY-----|\bgh[pousr]_[A-Za-z0-9]{36,}|\bgithub_pat_[A-Za-z0-9_]{50,}|\bAKIA[0-9A-Z]{16}\b|\bsk-[A-Za-z0-9_-]{32,}|\bxox[abprs]-[A-Za-z0-9-]{10,}'
$sha = [System.Security.Cryptography.SHA256]::Create()
$seen = @{}
$problems = @()
foreach ($f in $files) {
    if ($f -match '\.(ico|mp3|png|jpg)$') { continue }
    $path = Join-Path $root $f
    if (-not (Test-Path -LiteralPath $path)) { continue }
    $n = 0
    foreach ($line in [IO.File]::ReadAllLines($path)) {
        $n++
        # ログに値そのものを出さないよう、場所だけを示す
        if ($line -match $secretPattern) { $problems += "${f}:$n 鍵やトークンらしい文字列" }
        # 行全体・空白区切り・引用符区切り・記号を除いた語のどれかが合言葉なら検出する
        $candidates = @($line.Trim()) + ($line -split '\s+') + ($line -split '["''`]') + ($line -split '[^A-Za-z0-9_\-]+')
        foreach ($c in $candidates) {
            if ($c.Length -lt 6) { continue }
            if (-not $seen.ContainsKey($c)) {
                $hex = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($c))) -replace '-', ''
                $seen[$c] = ($hex -eq $expected)
            }
            if ($seen[$c]) { $problems += "${f}:$n 開発者モードの合言葉" }
        }
    }
}
Write-Check '秘密情報の混入' @($problems | Select-Object -Unique)

# ===== 依存パッケージの既知の脆弱性 =====
# dotnet list は脆弱性があっても終了コード 0 を返すため、JSON の中身で判定する。
$problems = @()
foreach ($proj in 'SCtoolGui.csproj', 'Tests/SCtoolGui.Tests.csproj') {
    & dotnet restore $proj --verbosity quiet | Out-Host
    if ($LASTEXITCODE -ne 0) { $problems += "$proj の復元に失敗しました"; continue }
    $text = (& dotnet list $proj package --vulnerable --include-transitive --format json) -join "`n"
    if ($LASTEXITCODE -ne 0) { $problems += "$proj を確認できませんでした: $text"; continue }
    $json = $text | ConvertFrom-Json
    foreach ($p in @($json.problems | Where-Object { $_ })) { $problems += "${proj}: $($p.text)" }
    foreach ($fw in @($json.projects | ForEach-Object { $_.frameworks } | Where-Object { $_ })) {
        foreach ($pkg in @(@($fw.topLevelPackages) + @($fw.transitivePackages) | Where-Object { $_ })) {
            foreach ($v in @($pkg.vulnerabilities | Where-Object { $_ })) {
                $problems += "$($pkg.id) $($pkg.resolvedVersion) [$($v.severity)] $($v.advisoryurl)"
            }
        }
    }
}
Write-Check '依存パッケージの脆弱性' @($problems | Select-Object -Unique)

# ===== テスト =====
& dotnet test Tests/SCtoolGui.Tests.csproj --verbosity quiet | Out-Host
$problems = @()
if ($LASTEXITCODE -ne 0) { $problems += '上の出力を確認してください' }
Write-Check 'テスト' $problems

Write-Host ''
if ($failures.Count -gt 0) {
    Write-Host "リリース前チェックに失敗しました: $($failures -join '、')"
    exit 1
}
Write-Host 'リリース前チェックはすべて通りました'
exit 0
