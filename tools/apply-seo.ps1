param([switch]$DryRun)

$ErrorActionPreference = 'Stop'
$docs = 'D:\WorkIsland\ResidualCleaner\docs'
$site = 'https://a13zhy.github.io/ResidualCleaner'
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Read-U8([string]$p) { [System.IO.File]::ReadAllText($p, [System.Text.Encoding]::UTF8) }
function Write-U8([string]$p, [string]$c) { if (-not $DryRun) { [System.IO.File]::WriteAllText($p, $c, $utf8) } }

# 每页的补充元数据：type / 分享大图 / 图注 / 面包屑层级
$pages = [ordered]@{
  'index.html'                = @{ type = 'website'; img = 'free-home-20261218.png'; w = 1120; h = 791; alt = '残留清理者主界面：检测概览与四系软件列表'; crumb = $null }
  'docs.html'                 = @{ type = 'website'; img = 'shots/home.png'; w = 1120; h = 791; alt = '残留清理者文档专区'; crumb = '文档专区' }
  'doc-basics.html'           = @{ type = 'article'; img = 'shots/home.png'; w = 1120; h = 791; alt = '残留清理者主界面'; crumb = '装哪一个、第一次打开看什么' }
  'doc-scan.html'             = @{ type = 'article'; img = 'shots/uninstall-360.png'; w = 1120; h = 791; alt = '残留清理者扫描 360 残留'; crumb = '扫描与清理原理' }
  'doc-quarantine.html'       = @{ type = 'article'; img = 'shots/quarantine.png'; w = 1120; h = 791; alt = '残留清理者隔离区'; crumb = '隔离区与还原' }
  'doc-guard.html'            = @{ type = 'article'; img = 'app-icon-512.png'; w = 512; h = 512; alt = '残留清理者图标'; crumb = '24 小时防写回监护' }
  'doc-cli.html'              = @{ type = 'article'; img = 'app-icon-512.png'; w = 512; h = 512; alt = '残留清理者图标'; crumb = '命令行与批量部署' }
  'doc-rules.html'            = @{ type = 'article'; img = 'app-icon-512.png'; w = 512; h = 512; alt = '残留清理者图标'; crumb = '规则库 apps.json 写法' }
  'doc-search.html'           = @{ type = 'article'; img = 'shots/search-151.png'; w = 1124; h = 759; alt = '快捷搜索：输入鲁大师匹配到 360 系'; crumb = '快捷搜索与更多功能' }
  'doc-troubleshoot.html'     = @{ type = 'article'; img = 'app-icon-512.png'; w = 512; h = 512; alt = '残留清理者图标'; crumb = '疑难排查' }
  'guide-360.html'            = @{ type = 'article'; img = 'free-home-20261218.png'; w = 1120; h = 791; alt = '残留清理者主界面'; crumb = '360 卸载残留清理' }
  'guide-2345.html'           = @{ type = 'article'; img = 'free-home-20261218.png'; w = 1120; h = 791; alt = '残留清理者主界面'; crumb = '2345 系与主页劫持' }
  'guide-tencent-kingsoft.html'= @{ type = 'article'; img = 'free-home-20261218.png'; w = 1120; h = 791; alt = '残留清理者主界面'; crumb = '腾讯 / 金山系残留' }
}

function Get-Field([string]$html, [string]$pattern) {
  $m = [regex]::Match($html, $pattern)
  if ($m.Success) { return $m.Groups[1].Value.Trim() } else { return $null }
}

function Add-MissingMeta([string]$html, [string]$key, [string]$line) {
  $esc = [regex]::Escape($key)
  if ($html -match $esc) { return $html }
  return $html -replace '(?i)</head>', ($line + "`n</head>")
}

$report = @()

foreach ($f in $pages.Keys) {
  $path = Join-Path $docs $f
  if (-not (Test-Path $path)) { $report += "$f  MISSING"; continue }
  $html = Read-U8 $path
  $before = $html.Length

  $title = Get-Field $html '(?s)<title>(.*?)</title>'
  $desc  = Get-Field $html '<meta name="description" content="([^"]*)"'
  $canon = Get-Field $html '<link rel="canonical" href="([^"]*)"'
  if (-not $canon) { $canon = if ($f -eq 'index.html') { "$site/" } else { "$site/$f" } }
  $m = $pages[$f]
  $imgAbs = if ($m.img -match '^https?://') { $m.img } else { "$site/" + $m.img }

  # index 的 og:image 之前写成相对路径，先纠正
  if ($f -eq 'index.html') {
    $html = $html -replace 'content="free-support-20261218\.png"', ('content="' + "$site/free-support-20261218.png" + '"')
  }

  $social = @(
    "<meta property=`"og:locale`" content=`"zh_CN`" />"
    "<meta property=`"og:site_name`" content=`"残留清理者`" />"
    "<meta property=`"og:type`" content=`"$($m.type)`" />"
    "<meta property=`"og:title`" content=`"$title`" />"
    "<meta property=`"og:description`" content=`"$desc`" />"
    "<meta property=`"og:url`" content=`"$canon`" />"
    "<meta property=`"og:image`" content=`"$imgAbs`" />"
    "<meta property=`"og:image:width`" content=`"$($m.w)`" />"
    "<meta property=`"og:image:height`" content=`"$($m.h)`" />"
    "<meta property=`"og:image:alt`" content=`"$($m.alt)`" />"
    "<meta name=`"twitter:card`" content=`"summary_large_image`" />"
    "<meta name=`"twitter:title`" content=`"$title`" />"
    "<meta name=`"twitter:description`" content=`"$desc`" />"
    "<meta name=`"twitter:image`" content=`"$imgAbs`" />"
  )
  foreach ($line in $social) {
    $keyM = [regex]::Match($line, '(?:property|name)="([^"]+)"')
    if ($keyM.Success) {
      $k = $keyM.Groups[1].Value
      if ($f -eq 'index.html' -and $k -eq 'og:image:width' -or $k -eq 'og:image:height' -or $k -eq 'og:image:alt' -or $k -eq 'og:locale' -or $k -like 'twitter:*') {
        $html = Add-MissingMeta $html $k $line
      } elseif ($html -notmatch [regex]::Escape($k)) {
        $html = Add-MissingMeta $html $k $line
      }
    }
  }

  # 图片宽高，减少布局位移
  $imgMatches = [regex]::Matches($html, '<img\b[^>]*>')
  foreach ($im in $imgMatches) {
    $tag = $im.Value
    if ($tag -match '\bwidth=') { continue }
    $srcM = [regex]::Match($tag, 'src="([^"]+)"')
    if (-not $srcM.Success) { continue }
    $src = $srcM.Groups[1].Value -replace '^\./', ''
    $file = Join-Path $docs $src
    if (-not (Test-Path $file)) { continue }
    try {
      Add-Type -AssemblyName System.Drawing -ErrorAction SilentlyContinue
      $img = [System.Drawing.Image]::FromFile($file)
      $w = $img.Width; $hh = $img.Height; $img.Dispose()
    } catch { continue }
    $new = ($tag -replace '\s*/?>$', '') + " width=`"$w`" height=`"$hh`" />"
    $html = $html.Replace($tag, $new)
  }

  # 面包屑结构化数据
  if ($m.crumb -and $html -notmatch 'BreadcrumbList') {
    $items = @(
      @{ '@type' = 'ListItem'; position = 1; name = '残留清理者'; item = "$site/" }
    )
    if ($f -ne 'docs.html') {
      $items += @{ '@type' = 'ListItem'; position = 2; name = '文档专区'; item = "$site/docs.html" }
      $items += @{ '@type' = 'ListItem'; position = 3; name = $m.crumb; item = $canon }
    } else {
      $items += @{ '@type' = 'ListItem'; position = 2; name = $m.crumb; item = $canon }
    }
    $bc = [ordered]@{
      '@context' = 'https://schema.org'
      '@type'    = 'BreadcrumbList'
      itemListElement = $items
    } | ConvertTo-Json -Depth 8
    $html = $html -replace '(?i)</head>', ('<script type="application/ld+json">' + "`n" + $bc + "`n</script>`n</head>")
  }

  Write-U8 $path $html
  $report += ("{0,-28} {1,7} -> {2,7}" -f $f, $before, $html.Length)
}

# 文档页的 TechArticle 换成带发布/更新时间的版本，并挂到站点实体下
$docMeta = [ordered]@{
  'doc-basics.html'       = @{ h = '装哪一个、第一次打开看什么'; s = '入门' }
  'doc-scan.html'         = @{ h = '扫描与清理原理'; s = '原理' }
  'doc-quarantine.html'   = @{ h = '隔离区与还原'; s = '功能' }
  'doc-guard.html'        = @{ h = '24 小时防写回监护'; s = '功能' }
  'doc-cli.html'          = @{ h = '命令行与批量部署'; s = '进阶' }
  'doc-rules.html'        = @{ h = '规则库 apps.json 写法'; s = '进阶' }
  'doc-search.html'       = @{ h = '快捷搜索与更多功能'; s = '功能' }
  'doc-troubleshoot.html' = @{ h = '疑难排查'; s = '排错' }
}
foreach ($f in $docMeta.Keys) {
  $path = Join-Path $docs $f
  $html = Read-U8 $path
  $title = Get-Field $html '(?s)<title>(.*?)</title>'
  $desc  = Get-Field $html '<meta name="description" content="([^"]*)"'
  $canon = Get-Field $html '<link rel="canonical" href="([^"]*)"'
  $img = "$site/" + $pages[$f].img
  $obj = [ordered]@{
    '@context'         = 'https://schema.org'
    '@type'            = 'TechArticle'
    '@id'              = "$canon#article"
    headline           = $docMeta[$f].h
    name               = $title
    description        = $desc
    inLanguage         = 'zh-CN'
    url                = $canon
    mainEntityOfPage   = @{ '@type' = 'WebPage'; '@id' = $canon }
    datePublished      = '2026-12-20'
    dateModified       = '2026-12-20'
    image              = $img
    articleSection     = $docMeta[$f].s
    author             = @{ '@type' = 'Person'; name = 'zzsaa'; url = 'https://github.com/a13zhy' }
    publisher          = @{ '@type' = 'Person'; name = 'zzsaa'; url = 'https://github.com/a13zhy' }
    isPartOf           = @{ '@type' = 'WebSite'; '@id' = "$site/#website"; name = '残留清理者 ResidualCleaner' }
    about              = @{ '@type' = 'SoftwareApplication'; name = '残留清理者 ResidualCleaner'; applicationCategory = 'SecurityApplication'; operatingSystem = 'Windows 10, Windows 11' }
  } | ConvertTo-Json -Depth 10
  $block = '<script type="application/ld+json">' + "`n" + $obj + "`n</script>"
  $mm = [regex]::Match($html, '(?s)<script type="application/ld\+json">.*?</script>')
  if ($mm.Success) {
    $html = $html.Substring(0, $mm.Index) + $block + $html.Substring($mm.Index + $mm.Length)
    Write-U8 $path $html
  }
}

# 目录页的 CollectionPage 补齐描述、更新时间与子项清单
$p = Join-Path $docs 'docs.html'
$h = Read-U8 $p
$canon = Get-Field $h '<link rel="canonical" href="([^"]*)"'
$desc  = Get-Field $h '<meta name="description" content="([^"]*)"'
$list = @()
$i = 1
foreach ($f in $docMeta.Keys) {
  $list += [ordered]@{ '@type' = 'ListItem'; position = $i; url = "$site/$f"; name = $docMeta[$f].h }
  $i++
}
$col = [ordered]@{
  '@context'      = 'https://schema.org'
  '@type'         = 'CollectionPage'
  '@id'           = "$canon#collection"
  name            = '文档专区'
  description     = $desc
  inLanguage      = 'zh-CN'
  url             = $canon
  datePublished   = '2026-12-20'
  dateModified    = '2026-12-20'
  isPartOf        = @{ '@type' = 'WebSite'; '@id' = "$site/#website" }
  publisher       = @{ '@type' = 'Person'; name = 'zzsaa'; url = 'https://github.com/a13zhy' }
  hasPart         = @{ '@type' = 'ItemList'; numberOfItems = $list.Count; itemListElement = $list }
} | ConvertTo-Json -Depth 10
$mm = [regex]::Match((Read-U8 $p), '(?s)<script type="application/ld\+json">.*?</script>')
if ($mm.Success) {
  $h = (Read-U8 $p)
  $h = $h.Substring(0, $mm.Index) + '<script type="application/ld+json">' + "`n" + $col + "`n</script>" + $h.Substring($mm.Index + $mm.Length)
  Write-U8 $p $h
}

$report | ForEach-Object { $_ }
if ($DryRun) { 'DRY RUN — 未写入' } else { '已写入' }
