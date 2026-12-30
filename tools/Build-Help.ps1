#requires -Version 7.2
[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputPath)
$ErrorActionPreference = 'Stop'
$docs = Join-Path $PSScriptRoot '../docs'
$navigation = ''
$content = ''
foreach ($page in 'guide','help') {
    $html = (ConvertFrom-Markdown -Path (Join-Path $docs "$page.md")).Html
    $html = $html.Replace('href="../README.md"', 'href="#top"').Replace('href="guide.md"', 'href="#guide"').Replace('href="help.md#', 'href="#').Replace('href="help.md"', 'href="#help"')
    $html = $html -replace '<h1 id="[^"]+">', "<h1 id=`"$page`">"
    $html = $html -replace '<h2 id="[^"]+">([^<]+)</h2>', '<h2 id="$1">$1</h2>'
    $html = $html -replace '<h3 id="[^"]+">', '<h3>'
    foreach ($link in [regex]::Matches($html, '<h([12]) id="([^"]+)">([^<]+)</h[12]>')) {
        $navigation += '<a class="level-' + $link.Groups[1].Value + '" href="#' + $link.Groups[2].Value + '">' + $link.Groups[3].Value + '</a>'
    }
    $content += "<section>$html</section>"
}
foreach ($name in 'queue','catalog','library','managed','resume','recent','agent','usage','tasks','inventory') {
    $data = [Convert]::ToBase64String([IO.File]::ReadAllBytes((Join-Path $docs "$name.png")))
    $content = $content.Replace("src=`"$name.png`"", "src=`"data:image/png;base64,$data`"")
}
$document = @"
<!doctype html>
<html lang="zh-CN"><head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'; base-uri 'none'">
<title>ModDeck 2.0.1 · 帮助与使用说明书</title>
<style>
*{box-sizing:border-box}html{scroll-padding-top:2rem}body{margin:0;background:#f5f5fb;color:#27263b;font:16px/1.85 "Segoe UI","Microsoft YaHei",sans-serif}
main{display:grid;grid-template-columns:246px minmax(0,1fr);gap:36px;max-width:1180px;margin:auto;padding:32px 22px}
nav{position:sticky;top:24px;align-self:start;max-height:calc(100vh - 48px);overflow:auto;border-radius:18px;background:#191728;padding:22px}
nav b{display:block;color:#d4c4ff;font-size:24px}nav small{color:#bbb6d0}nav a{display:block;font-size:14px;color:#dcd8ed;padding:2px 6px;text-decoration:none}nav a:hover,nav a:focus{background:#44376d;color:#fff;border-radius:6px}
.level-1{color:#fff;font-weight:700;margin:14px 0 5px;border-top:1px solid #423858;padding-top:13px}
section{padding:26px 6%;border-radius:20px;background:white;margin-bottom:26px;border:1px solid #e6e3f0;overflow-wrap:anywhere}
h1,h2,h3{line-height:1.45;color:#211c39}h1{font-size:30px;margin-top:8px}h2{font-size:22px;margin-top:42px;border-left:4px solid #8159e4;padding-left:12px}h3{font-size:18px;margin-top:32px}
a{color:#6333bc;text-underline-offset:4px}code,pre{white-space:pre-wrap;background:#f0edf9;padding:2px 5px;border-radius:5px}pre{padding:15px}
img{max-width:100%;height:auto;border-radius:12px}table{border-collapse:collapse;width:100%;font-size:15px}th,td{text-align:left;vertical-align:top;border:1px solid #e4e1ee;padding:10px 14px}th{background:#f1eefb}td:first-child{min-width:7em}li{margin:10px 0}ul,ol{padding-left:1.5em}
@media(max-width:830px){main{display:block;padding:12px}nav{position:static;max-height:none;margin-bottom:14px}nav a{display:inline-block;margin-right:10px}.level-1{display:block}th,td{padding:7px}section{padding:16px}}
@media print{body{background:white;font-size:11pt}nav{display:none}main{display:block;padding:0}section{border:0;padding:0}h2,h3{break-after:avoid}tr,img{break-inside:avoid}}
</style></head>
<body id="top"><main><nav aria-label="章节导航"><b>ModDeck</b><small>2.0.1　/　Windows x64</small>$navigation</nav><article>$content<a href="#top">返回顶部 ↑</a></article></main></body></html>
"@
foreach ($anchor in [regex]::Matches($document, 'href="#([^"]+)"')) {
    $target = [uri]::UnescapeDataString($anchor.Groups[1].Value)
    if (!$document.Contains("id=`"$target`"")) { throw "Missing anchor: $target" }
}
$document | Set-Content -LiteralPath $OutputPath -Encoding utf8
