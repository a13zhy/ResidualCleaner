param([switch]$Quiet)

$ErrorActionPreference = 'Stop'
$docs = 'D:\WorkIsland\ResidualCleaner\docs'
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Clean([string]$s) {
  $s = $s -replace '(?s)<script.*?</script>', ' '
  $s = $s -replace '(?s)<style.*?</style>', ' '
  $s = $s -replace '(?s)<pre.*?</pre>', ' '
  $s = $s -replace '<[^>]+>', ' '
  $s = $s -replace '&nbsp;', ' ' -replace '&lt;', '<' -replace '&gt;', '>' -replace '&quot;', '"' -replace '&#39;', "'" -replace '&amp;', '&'
  $s = $s -replace '\s+', ' '
  return $s.Trim()
}

$meta = [ordered]@{
  'docs.html'                 = @{ c = '目录'; f = '文档专区' }
  'doc-basics.html'           = @{ c = '入门'; f = '装哪一个、第一次打开看什么' }
  'doc-scan.html'             = @{ c = '原理'; f = '扫描与清理原理' }
  'doc-quarantine.html'       = @{ c = '安全网'; f = '隔离区与还原' }
  'doc-guard.html'            = @{ c = '守护'; f = '24 小时防写回监护' }
  'doc-cli.html'              = @{ c = '进阶'; f = '命令行与批量部署' }
  'doc-rules.html'            = @{ c = '数据'; f = '规则库 apps.json' }
  'doc-apps.html'             = @{ c = '扩展'; f = '功能应用与 rc-app.txt' }
  'doc-troubleshoot.html'     = @{ c = '排查'; f = '清不掉、扫不到、被拦了' }
  'doc-paths.html'            = @{ c = '速查'; f = '残留路径速查表' }
  'guide-360.html'            = @{ c = '手册'; f = '360 系手工清理' }
  'guide-2345.html'           = @{ c = '手册'; f = '2345 系手工清理' }
  'guide-tencent-kingsoft.html' = @{ c = '手册'; f = '腾讯金山系手工清理' }
}

$items = New-Object System.Collections.ArrayList

foreach ($file in $meta.Keys) {
  $path = Join-Path $docs $file
  if (-not (Test-Path $path)) { continue }
  $html = [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8)
  $m = $meta[$file]

  # 摘要源：正文容器
  $body = $html
  $mm = [regex]::Match($html, '(?s)<main.*?</main>')
  if ($mm.Success) { $body = $mm.Value }

  # 页面级条目
  $introText = Clean (($body -split '<h2')[0])
  if ($introText.Length -lt 40) { $introText = Clean $body }
  [void]$items.Add([ordered]@{
      t = $m.f; u = $file; c = $m.c; s = $introText.Substring(0, [Math]::Min(150, $introText.Length)); k = ''
    })

  # 章节条目：h2 / h3 带 id
  $heads = [regex]::Matches($body, '(?s)<h([23])([^>]*)>(.*?)</h\1>')
  for ($i = 0; $i -lt $heads.Count; $i++) {
    $h = $heads[$i]
    $idm = [regex]::Match($h.Groups[2].Value, 'id="([^"]+)"')
    if (-not $idm.Success) { continue }
    $id = $idm.Groups[1].Value
    $title = Clean $h.Groups[3].Value
    if (-not $title) { continue }

    # 摘要：该标题到下一个标题之间
    $start = $h.Index + $h.Length
    $next = if ($i + 1 -lt $heads.Count) { $heads[$i + 1].Index } else { $body.Length }
    $chunk = $body.Substring($start, [Math]::Max(0, $next - $start))
    $text = Clean $chunk
    if ($text.Length -gt 200) { $text = $text.Substring(0, 200) }

    [void]$items.Add([ordered]@{
        t = $title; u = "$file#$id"; c = $m.c; s = $text; k = ''
      })
  }
}

# 关键词补充：把每页 data-search 的属性词并进页面级条目
foreach ($file in $meta.Keys) {
  $path = Join-Path $docs $file
  if (-not (Test-Path $path)) { continue }
  # 目录页卡片上的关键词直接来自 docs.html，已由章节抽取覆盖
}

$json = $items | ConvertTo-Json -Depth 5 -Compress
$js = "window.RC_DOC_INDEX=" + $json + ";`n"
[System.IO.File]::WriteAllText((Join-Path $docs 'search-index.js'), $js, $utf8)

if (-not $Quiet) {
  $size = (Get-Item (Join-Path $docs 'search-index.js')).Length
  "entries: $($items.Count)  bytes: $size"
  $items | Select-Object -First 5 | ForEach-Object { "[$($_.c)] $($_.t) -> $($_.u)" }
}
