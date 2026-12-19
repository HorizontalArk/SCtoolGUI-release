<#
.SYNOPSIS
  リリース前チェック。1つでも失敗すると終了コード 1 を返す。
.DESCRIPTION
  release.yml が公開の前に必ず実行する。タグを打つ前に手元でも実行できる:
    powershell -ExecutionPolicy Bypass -File scripts\pre-release-check.ps1 -Tag v1.2.3
  -Tag を省くとリリースノートの確認だけを飛ばす。
  混入チェックの対象は Git 管理下の現在のファイルで、過去の履歴は見ない（push 前に pre-push-check.ps1 が見る）。
#>
param([string]$Tag = '')

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root
. (Join-Path $PSScriptRoot 'secret-scan.ps1')
. (Join-Path $PSScriptRoot 'writing-scan.ps1')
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

    # README は変えなくてよいリリースも多いので、失敗にはせず、見直しを促すだけにする。
    # CI ではタグの履歴を取得していないので、前回のタグが見つからなければ何もしない。
    $previous = @(& git tag --list 'v*' --sort=-creatordate | Where-Object { $_ -ne $Tag -and $_ -notlike '*-*' })[0]
    if ($previous) {
        & git diff --quiet $previous -- README.md
        if ($LASTEXITCODE -eq 0) {
            Write-Host "[確認] README は $previous から変わっていません。機能やインストール手順の説明が今のままでよいか見直してください"
        }
    }
}

# ===== README・リリースノート・画面の文言の言い回し =====
$documents = @('README.md', 'Resources/UiText.resx', 'Resources/LogMessages.resx')
if ($Tag) { $documents += "release-notes/$Tag.md" }
Show-WritingIssue $root $documents

# ===== 秘密情報・個人設定の混入 =====
$files = @((& git -c core.quotepath=false ls-files) | Where-Object { $_ })
if ($LASTEXITCODE -ne 0 -or $files.Count -eq 0) { throw 'Git 管理下のファイル一覧を取得できませんでした' }

Write-Check '公開してはいけないファイル' @($files | Where-Object { Test-ForbiddenFile $_ })

$problems = @()
foreach ($f in $files) {
    if ($f -match '\.(ico|mp3|png|jpg)$') { continue }
    $path = Join-Path $root $f
    if (-not (Test-Path -LiteralPath $path)) { continue }
    $n = 0
    foreach ($line in [IO.File]::ReadAllLines($path)) {
        $n++
        foreach ($kind in @(Find-Secret $line)) { $problems += "${f}:$n $kind" }
    }
}
Write-Check '秘密情報の混入' @($problems | Select-Object -Unique)

# ===== 理由の書かれていない空の catch =====
$problems = @()
foreach ($f in $files | Where-Object { $_ -like '*.cs' }) {
    $path = Join-Path $root $f
    if (-not (Test-Path -LiteralPath $path)) { continue }
    $source = [IO.File]::ReadAllText($path)
    foreach ($hit in [regex]::Matches($source, '\bcatch\b\s*(\([^)]*\)\s*)?\{\s*\}')) {
        $problems += "${f}:$($source.Substring(0, $hit.Index).Split("`n").Count)"
    }
}
Write-Check '理由の書かれていない空の catch' $problems

# ===== 利用者に見える文言の直書き =====
# 文言は Resources に置く。日本語を含む文字列を直書きとみなし、コメントは除く。
# 例外: リソースを読めないおそれがある起動エラー（App.xaml.cs）と、アプリ名を決める AppIdentity.cs。
$japanese = '[\u3040-\u30ff\u4e00-\u9fff]'
$textExceptions = 'Views/App/App.xaml.cs', 'Logic/App/AppIdentity.cs'
$problems = @()
foreach ($f in $files | Where-Object { $_ -match '\.(cs|xaml)$' -and $_ -notlike 'Tests/*' -and $_ -notlike 'UiTests/*' -and $textExceptions -notcontains $_ }) {
    $path = Join-Path $root $f
    if (-not (Test-Path -LiteralPath $path)) { continue }
    $source = [IO.File]::ReadAllText($path)
    # コメントと文字列を前から順に切り出し、文字列の中の // などを取り違えないようにする
    $pattern = if ($f -like '*.xaml') { '<!--[\s\S]*?-->|[^<>\n]*' + $japanese + '[^<>\n]*' }
        else { '//[^\n]*|/\*[\s\S]*?\*/|\$?@"(?:[^"]|"")*"|\$?"(?:[^"\\\n]|\\.)*"|''(?:[^''\\\n]|\\.)+''' }
    foreach ($hit in [regex]::Matches($source, $pattern)) {
        if ($hit.Value -notmatch $japanese -or $hit.Value -match '^(<!--|//|/\*)') { continue }
        $problems += "${f}:$($source.Substring(0, $hit.Index).Split("`n").Count) $($hit.Value.Trim())"
    }
}
Write-Check '文言の直書き（Resources/UiText.resx に置く）' $problems

# ===== テーマに従わない標準ダイアログ =====
# 起動エラーの表示（App.xaml.cs）だけは、画面を準備できないことがあるので例外とする。
$problems = @()
foreach ($f in $files | Where-Object { $_ -like '*.cs' -and $_ -ne 'Views/App/App.xaml.cs' }) {
    $path = Join-Path $root $f
    if (-not (Test-Path -LiteralPath $path)) { continue }
    if ([IO.File]::ReadAllText($path) -match '\bMessageBox\.Show\(') { $problems += "${f}: MessageDialog を使ってください" }
}
Write-Check '標準ダイアログの直接使用' $problems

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

# ===== 本体のビルド =====
# テストは Logic しか取り込まないため、画面も含めた本体の警告はここで見る（警告もエラー扱い）。
& dotnet build SCtoolGui.csproj -c Release --no-incremental --verbosity quiet | Out-Host
$problems = @()
if ($LASTEXITCODE -ne 0) { $problems += '上の出力を確認してください' }
Write-Check '本体のビルドと静的解析' $problems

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
