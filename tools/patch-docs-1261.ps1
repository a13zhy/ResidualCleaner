$ErrorActionPreference = 'Stop'
$docs = 'D:\WorkIsland\ResidualCleaner\docs'
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Patch([string]$path, [hashtable[]]$rules) {
  $p = Join-Path $docs $path
  $t = [System.IO.File]::ReadAllText($p, [System.Text.Encoding]::UTF8)
  $crlf = $t.Contains("`r`n")
  foreach ($r in $rules) {
    $old = $r.old; $new = $r.new; $expect = $r.expect
    if ($crlf) {
      $old = $old -replace "`r?`n", "`r`n"
      $new = $new -replace "`r?`n", "`r`n"
    }
    $n = ([regex]::Matches($t, [regex]::Escape($old))).Count
    if ($expect -ge 0 -and $n -ne $expect) { throw "$path : 期望 $expect 处，实际 $n 处 —— $($old.Substring(0,[Math]::Min(40,$old.Length)))" }
    if ($n -eq 0) { throw "$path : 没找到 —— $($old.Substring(0,[Math]::Min(40,$old.Length)))" }
    $t = $t.Replace($old, $new)
  }
  [System.IO.File]::WriteAllText($p, $t, $utf8)
  "patched $path"
}

# ---------- docs.html ----------
$oldDesc = '规则库 apps.json 写法、功能应用清单、四系残留路径速查表'
$newDesc = '规则库 apps.json 写法、快捷搜索、四系残留路径速查表'
Patch 'docs.html' @(
  @{ old = $oldDesc; new = $newDesc; expect = 4 }
  @{ old = @'
      {
        "@type": "ListItem",
        "position": 7,
        "url": "https://a13zhy.github.io/ResidualCleaner/doc-apps.html",
        "name": "功能应用清单"
      },
'@; new = @'
      {
        "@type": "ListItem",
        "position": 7,
        "url": "https://a13zhy.github.io/ResidualCleaner/doc-search.html",
        "name": "快捷搜索与更多功能"
      },
'@; expect = 1 }
  @{ old = @'
      <a class="card" href="doc-apps.html" data-search="功能应用 rc-app.txt 云端 NocoDB 清单 下载 直链 GitHub 加速 已安装 识别">
        <div class="no">07 · 扩展</div>
        <h3>功能应用与 rc-app.txt 标记</h3>
        <p>应用页从哪拉清单、下载直链与进度、为什么"已安装"能认出来——靠的是每个软件根目录那一个 rc-app.txt。</p>
        <div class="foot"><em>5 节</em><em>含 JSON</em></div>
      </a>
'@; new = @'
      <a class="card" href="doc-search.html" data-search="快捷搜索 Ctrl+K 更多功能 跳转 关键词 匹配 16 条 离线 垃圾清理 提权 打开方式 其他残留项">
        <div class="no">07 · 功能</div>
        <h3>快捷搜索与更多功能</h3>
        <p>Ctrl+K 唤出，输入软件名或功能名直接跳过去：16 条内置条目、匹配规则，以及更多功能那四张卡各管什么。</p>
        <div class="foot"><em>7 节</em><em>含示意动画</em></div>
      </a>
'@; expect = 1 }
)

# ---------- doc-rules.html ----------
Patch 'doc-rules.html' @(
  @{ old = @'
      <p>第 7 篇讲功能应用：清单从哪来、下载怎么走、以及每个软件根目录那个 <code>rc-app.txt</code> 是干什么的。</p>
'@; new = @'
      <p>第 7 篇讲快捷搜索：Ctrl+K 能搜到什么、匹配怎么算，以及「更多功能」里那四个工具各管什么。</p>
'@; expect = 1 }
  @{ old = '<a class="btn btn-primary" href="doc-apps.html">第 7 篇：功能应用与 rc-app.txt</a>'
     new = '<a class="btn btn-primary" href="doc-search.html">第 7 篇：快捷搜索与更多功能</a>'; expect = 1 }
  @{ old = '<a href="doc-apps.html">下一篇</a>'; new = '<a href="doc-search.html">下一篇</a>'; expect = 1 }
)

# ---------- doc-troubleshoot.html ----------
Patch 'doc-troubleshoot.html' @(
  @{ old = '<a href="doc-apps.html">上一篇</a>'; new = '<a href="doc-search.html">上一篇</a>'; expect = 1 }
)

# ---------- doc-basics.html ----------
Patch 'doc-basics.html' @(
  @{ old = '左侧是功能栏（主页、各品牌、右键残留、更多功能、功能应用、评价专区、设置）'
     new = '左侧是功能栏（主页、各品牌、右键残留、隔离区、评价专区、更多功能、支持作者、设置）'; expect = 1 }
)

# ---------- llms.txt ----------
Patch 'llms.txt' @(
  @{ old = '- 最新：1.5.0.261225.3（2026-12-25）'; new = '- 最新：1.5.0.261226.1（2026-12-26）'; expect = 1 }
  @{ old = '- 功能应用：云端清单拉取，直链 / 网盘 / GitHub 加速三种下载。'
     new = '- 快捷搜索：Ctrl+K 唤出，16 条本地条目，输入软件名 / 残留类型 / 功能名直接跳转；不联网。'; expect = 1 }
  @{ old = '- 功能应用（云端清单、直链与 GitHub 多链路测速、rc-app.txt 识别）：/doc-apps.html'
     new = '- 快捷搜索与更多功能（Ctrl+K、16 条条目、匹配规则、四个工具）：/doc-search.html'; expect = 1 }
)

# ---------- sitemap.xml ----------
Patch 'sitemap.xml' @(
  @{ old = @'
    <loc>https://a13zhy.github.io/ResidualCleaner/doc-apps.html</loc>
'@; new = @'
    <loc>https://a13zhy.github.io/ResidualCleaner/doc-search.html</loc>
'@; expect = 1 }
)

# ---------- index.html ----------
Patch 'index.html' @(
  @{ old = @'
        <h3><span>1.4.8 新增 · 功能应用</span></h3>
        <p>客户端内的应用页会拉取云端上架的配套工具，展示简介、版本、更新说明、预览图和评分，直链或 GitHub 加速下载都带进度条；装过的软件通过根目录 <span class="num" style="font-family:ui-monospace,Consolas,monospace;background:#f3f4f6;padding:1px 5px">rc-app.txt</span> 自动识别为「已安装」。</p>
'@; new = @'
        <h3><span>1.5.0.261226.1 新增 · 快捷搜索</span></h3>
        <p>任意栏目按 <span class="num" style="font-family:ui-monospace,Consolas,monospace;background:#f3f4f6;padding:1px 5px">Ctrl</span>+<span class="num" style="font-family:ui-monospace,Consolas,monospace;background:#f3f4f6;padding:1px 5px">K</span> 唤出搜索框，输入软件名、残留类型或功能名，直接跳到对应栏目与工具；16 条内置条目存在本地，断网照用。原来的「功能应用」栏目已移除，邮箱与账号数据改由 GitHub 快照承载。</p>
'@; expect = 1 }
)

"done"
