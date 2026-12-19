# README・リリースノート・画面とログの文言（Resources の .resx）の言い回しを点検する。pre-release-check.ps1 から読み込んで使う。
# 見つけるのは見直す候補で、前後の文脈によっては残してよい。候補が無くても、読みやすいことの保証にはならない。
# 考え方の一部は yomiyasu（https://github.com/nanaism/yomiyasu、MIT License）を参考にした。

$writingRules = @(
    # 口語。書き言葉に言い換える
    @{ Kind = '口語'; Pattern = '選べ'; Hint = '選択できます' }
    @{ Kind = '口語'; Pattern = '変えられ|変えた|変える|変えて'; Hint = '変更' }
    @{ Kind = '口語'; Pattern = '(?<![しき])直(しました|します|した)'; Hint = '修正しました' }
    @{ Kind = '口語'; Pattern = '付けました'; Hint = '追加しました' }
    @{ Kind = '口語'; Pattern = '出(ます|ました|ません|せます|せる|します|しません|しました|ている|ています)'; Hint = '表示' }
    @{ Kind = '口語'; Pattern = '撮った|撮れ|撮って'; Hint = '撮影' }
    @{ Kind = '口語'; Pattern = '今の|いまの|いま(?=プレビュー)'; Hint = '現在の' }
    @{ Kind = '口語'; Pattern = '好きな'; Hint = '任意の' }
    @{ Kind = '口語'; Pattern = '(分か|わか)(る|り)(ように|ます)'; Hint = '確認できる' }
    @{ Kind = '口語'; Pattern = 'ちゃんと|くっきり|やっぱり|だけど|ですけど|とかの|とかを'; Hint = '具体的に書く' }
    @{ Kind = '口語'; Pattern = '置け(ます|る)|置きます'; Hint = '配置できます・配置します' }
    @{ Kind = '口語'; Pattern = '決められ'; Hint = '設定できます' }
    @{ Kind = '口語'; Pattern = '(マウス|ポインタ)を乗せ'; Hint = 'ポインターを合わせる' }
    @{ Kind = '口語'; Pattern = '(通知|ボタン|オーバーレイ|詳細)を出す'; Hint = '表示する' }
    @{ Kind = '口語'; Pattern = 'つながっていない'; Hint = '接続されていない' }
    @{ Kind = '口語'; Pattern = 'スクショ'; Hint = 'スクリーンショット' }
    # 口語を避けようとして硬くなりすぎたもの
    @{ Kind = '硬い表現'; Pattern = 'が可能(です|で|に|と)|することが可能'; Hint = '〜できます' }
    @{ Kind = '硬い表現'; Pattern = 'を行(います|いました|う|い、)|を実施(します|しました)'; Hint = '〜します' }
    # 何がどうなるのかが伝わりにくいもの
    @{ Kind = '比喩・直訳'; Pattern = '効(く|き(?!果)|かない|いて)|壊れ|静かに|黙って'; Hint = '何がどうなるかを書く' }
    @{ Kind = '比喩・直訳'; Pattern = '(この|その|今回の|新しい|古い|前の|旧)版'; Hint = 'バージョン' }
)

function Find-WritingIssue([string]$Line) {
    # 画面の項目名（「」の中）、コード、URL は、書き方を変えられないので見ない
    $text = $Line -replace '`[^`]*`', '' -replace '「[^」]*」', '「」' -replace 'https?://[^\s)]+', ''
    foreach ($rule in $writingRules) {
        foreach ($m in [regex]::Matches($text, $rule.Pattern)) { "$($rule.Kind)「$($m.Value)」→ $($rule.Hint)" }
    }

    $bold = @([regex]::Matches(($Line -replace '`[^`]*`', ''), '\*\*(.+?)\*\*'))
    if ($bold.Count -ge 2) { "太字が1項目に$($bold.Count)か所 → 要点だけにする" }
    # ** のすぐ内側が記号で、すぐ外側が文字だと、GitHub では太字にならず ** がそのまま表示される
    if ($Line -match '[\p{L}\p{N}]\*\*[「『（(【][^*]*\*\*|\*\*[^*]*[」』）)】。、]\*\*[\p{L}\p{N}]') {
        '太字が表示されない書き方 → 記号を ** の外に出す'
    }
}

# 見つかった箇所を知らせる。文脈しだいで残してよいので、失敗にはしない。
function Show-WritingIssue([string]$Root, [string[]]$Files) {
    $total = 0
    foreach ($f in $Files) {
        $path = Join-Path $Root $f
        if (-not (Test-Path -LiteralPath $path)) { continue }
        $n = 0
        $inCode = $false
        $isResource = $f -like '*.resx'
        $name = ''
        foreach ($line in [IO.File]::ReadAllLines($path)) {
            $n++
            if ($line -match '^\s*```') { $inCode = -not $inCode; continue }
            if ($inCode) { continue }
            if ($isResource) {
                # 翻訳者向けの説明（comment）と XML のコメントは、利用者には見えない
                if ($line -match '<data name="([^"]+)"') { $name = $Matches[1] + ' ' }
                $line = $line -replace '<!--.*?-->|<comment>.*?</comment>|^\s*<!--.*|<[^>]+>', ''
            }
            foreach ($issue in @(Find-WritingIssue $line | Select-Object -Unique)) {
                if ($total -eq 0) { Write-Host '[確認] 言い回しの見直し候補があります' }
                $total++
                Write-Host "     ${f}:$n $name$issue"
            }
        }
    }
    if ($total -eq 0) { Write-Host '[OK] 言い回しの見直し候補なし' }
}
