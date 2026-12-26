$ErrorActionPreference = 'Stop'
$utf8 = New-Object System.Text.UTF8Encoding($false)
$p = 'D:\WorkIsland\ResidualCleaner\README.md'
$t = [System.IO.File]::ReadAllText($p, [System.Text.Encoding]::UTF8)

function Rep([string]$old, [string]$new, [int]$expect = 1) {
  $script:n = ([regex]::Matches($script:t, [regex]::Escape($old))).Count
  if ($script:n -ne $expect) { throw "README: 期望 $expect 处，实际 $($script:n) 处 —— $($old.Substring(0,[Math]::Min(60,$old.Length)))" }
  $script:t = $script:t.Replace($old, $new)
}

# 1. 界面区块：功能应用 -> 快捷搜索
Rep '功能应用：云端清单里的软件卡片，版本、作者、简介、更新说明与下载入口都在，装过的会被 `rc-app.txt` 认出来（1.5.0 实机，界面上是 1.5.0.261225.2）。' `
    '快捷搜索：任意栏目按 `Ctrl`+`K` 唤出，输入「鲁大师」这类名字，直接落到对应栏目或工具（1.5.0.261226.1 实机）。'
Rep '![功能应用](docs/shots/apps-150.png)' '![快捷搜索](docs/shots/search-151.png)'

# 2. 文档表第 7 行
Rep '| [功能应用](https://a13zhy.github.io/ResidualCleaner/doc-apps.html) | 云端清单、直链与 GitHub 多链路测速、`rc-app.txt` 识别已安装 |' `
    '| [快捷搜索与更多功能](https://a13zhy.github.io/ResidualCleaner/doc-search.html) | `Ctrl`+`K` 唤出、16 条本地条目、匹配规则、更多功能四张卡的分工 |'

# 3. 版本与免费说明
$verBlock = @'
- 当前版本：**1.5.0.261226.1**，规则库 v9，适配 56 款（四系 53 + 单机 3）。安装器支持自动补装 .NET 8，离线完整包照旧。
- **1.5.0.261226.1 是一次收敛式更新**：只做减法与修补，不新增清理品种。
  - **去掉「功能应用」栏目**：左侧从 11 栏回到 10 栏，相关代码（应用清单读取、下载、`rc-app.txt` 识别）一并移除；配套文档改成《快捷搜索与更多功能》。
  - **新增快捷搜索**：挂在「更多功能」第一张卡，全局 `Ctrl`+`K` 唤出；16 条本地条目覆盖十栏导航、四个工具与站内信箱、检查更新，输入即筛，回车跳首条，`Esc` 关闭；纯本地表，断网可用，不替你删任何东西。
  - **站内信、账号、封禁整体迁到 GitHub 快照**：`mail.json` / `accounts.json` / `bans.json` 三个静态文件，线路与评价区一致（jsDelivr → Fastly → raw → 加速镜像）；写失败先落本地 `mail-outbox.json` / `accounts-outbox.json`，下次刷新自动回放；找回密码失败时给 GitHub Issue 预填链接兜底。
  - **隐私处理**：公开快照里所有用户名存哈希（SHA-256），站内信正文超过 7 位的连续数字打码，找回申请与申诉正文不出本机，授权码与试用表不导出。
  - **其他修补**：删栏目后残留的导航高亮、遮罩互斥、托盘与防写回监护的若干边角问题一并处理。
'@ -replace "`r?`n", "`r`n"

Rep '- 当前版本：**1.5.0.261225.3**，规则库 v9，适配 56 款（四系 53 + 单机 3）。安装器支持自动补装 .NET 8，离线完整包照旧。' $verBlock

# 4. 历史条目补一句：1.4.8 加过、本版移除
Rep '- **功能应用**：客户端内可浏览云端上架的应用（简介、作者、版本、更新说明、预览图、评分），支持直链进度下载与 GitHub 多链路测速加速；本机已安装的关联软件通过根目录 `rc-app.txt` 自动识别。' `
    '- **功能应用**：客户端内可浏览云端上架的应用（简介、作者、版本、更新说明、预览图、评分），支持直链进度下载与 GitHub 多链路测速加速；本机已安装的关联软件通过根目录 `rc-app.txt` 自动识别。（1.5.0.261226.1 起此栏目移除，入口并入「更多功能 → 快捷搜索」）'

[System.IO.File]::WriteAllText($p, $t, $utf8)
'README updated'
