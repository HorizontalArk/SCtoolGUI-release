<#
.SYNOPSIS
  画面のテスト。引数なしなら裏だけで動き、普段の画面・マウス・キーボードには影響しない。
.DESCRIPTION
  裏だけのテスト（UiTests/Background）は、Windows の別のデスクトップの中で動く。いつ実行してもよい。
  -Interactive は、実際の画面でマウス・キーボード・フォーカスを使うテスト（UiTests/Interactive）を動かす。
  動いている間は PC を操作できないので、必ず使う人の承認を得てから実行する。
  所要時間は、終わったときに表示する。どちらも設定と画像は一時フォルダに置き、普段の設定や起動中の SCtool には触れない。
    powershell -ExecutionPolicy Bypass -File scripts\ui-test.ps1
#>
param([switch]$Interactive, [string]$Filter = '')

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root

$kind = if ($Interactive) { 'Interactive' } else { 'Background' }
$env:SCTOOL_UITEST_INTERACTIVE = if ($Interactive) { '1' } else { $null }
$watch = [Diagnostics.Stopwatch]::StartNew()
if ($Interactive) {
    Write-Host '画面を使うテストを始めます。終わるまでマウスとキーボードに触れないでください（Ctrl+C で中止）'
    5..1 | ForEach-Object { Write-Host "  $_"; Start-Sleep 1 }
}

$where = "FullyQualifiedName~SCtoolGui.UiTests.$kind"
if ($Filter) { $where += "&FullyQualifiedName~$Filter" }
try {
    & dotnet test UiTests/SCtoolGui.UiTests.csproj -c UiTest --filter $where --logger 'console;verbosity=normal' | Out-Host
    $code = $LASTEXITCODE
}
finally { $env:SCTOOL_UITEST_INTERACTIVE = $null }
Write-Host ('所要時間: {0:0} 秒（ビルドを含む）' -f $watch.Elapsed.TotalSeconds)
Write-Host '画像: UiTests\bin\UiTest\net10.0-windows\screenshots'
exit $code
