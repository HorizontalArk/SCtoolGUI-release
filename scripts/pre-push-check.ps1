<#
.SYNOPSIS
  これから push するコミットに秘密情報が無いか調べる。見つかれば終了コード 1 を返す。
.DESCRIPTION
  .githooks/pre-push から呼ばれる。途中のコミットで書いて後から消したものも履歴に残るため、
  最新の状態ではなく、まだ GitHub に無いコミットを1つずつ見る。
#>
param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Revisions)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
. (Join-Path $PSScriptRoot 'secret-scan.ps1')

$commits = @(& git rev-list @Revisions --not --remotes)
if ($LASTEXITCODE -ne 0) { throw 'push するコミットの一覧を取得できませんでした' }

$problems = @()
foreach ($commit in $commits) {
    $short = $commit.Substring(0, 8)

    $message = @(& git show -s --format=%B $commit)
    if ($LASTEXITCODE -ne 0) { throw "$short を読めませんでした" }
    foreach ($line in $message) {
        foreach ($kind in @(Find-Secret $line)) { $problems += "$short コミットメッセージ: $kind" }
    }

    $names = @(& git -c core.quotepath=false diff-tree --root -r -m --no-commit-id --name-only --diff-filter=d $commit)
    if ($LASTEXITCODE -ne 0) { throw "$short を読めませんでした" }
    foreach ($name in $names) {
        if (Test-ForbiddenFile $name) { $problems += "$short ${name}: 公開してはいけないファイル" }
    }

    # 追加された行だけを見る（-U0 で前後の行を出さない）
    $diff = @(& git -c core.quotepath=false diff-tree --root -r -m -p -U0 --no-commit-id --no-color --no-ext-diff --no-textconv $commit)
    if ($LASTEXITCODE -ne 0) { throw "$short を読めませんでした" }
    $file = ''
    foreach ($line in $diff) {
        if ($line.StartsWith('+++ ')) { $file = $line.Substring(4) -replace '^b/', '' }
        if (-not $line.StartsWith('+')) { continue }
        foreach ($kind in @(Find-Secret $line.Substring(1))) { $problems += "$short ${file}: $kind" }
    }
}

if ($problems.Count -gt 0) {
    Write-Host 'push を中止しました。公開してはいけない内容が見つかりました:'
    $problems | Select-Object -Unique | ForEach-Object { Write-Host "  $_" }
    Write-Host '後のコミットで消しても履歴には残ります。該当のコミット自体を作り直してください。'
    exit 1
}
Write-Host "push 前の混入チェック: 問題なし（$($commits.Count) コミット）"
exit 0
