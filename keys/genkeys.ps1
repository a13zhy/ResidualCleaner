$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Net.Http

$tok = "nc_pat_swsBDIJ7kin88bLGUx5jBIQYqHX1dk9dyUTVzB0I"
$table = "mvvokr9yetlv9xe"
$outDir = "D:\WorkIsland\ResidualCleaner\keys"
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

$alphabet = 'ACDEFGHJKLMNPQRSTUVWXYZ234578'.ToCharArray()

function New-Code {
    $chars = New-Object char[] 12
    for ($i = 0; $i -lt 12; $i++) {
        $chars[$i] = $alphabet[[System.Security.Cryptography.RandomNumberGenerator]::GetInt32($alphabet.Length)]
    }
    $s = -join $chars
    return "RC-" + $s.Substring(0,4) + "-" + $s.Substring(4,4) + "-" + $s.Substring(8,4)
}

$client = [System.Net.Http.HttpClient]::new()
$client.Timeout = [TimeSpan]::FromMinutes(5)
$client.DefaultRequestHeaders.TryAddWithoutValidation("xc-token", $tok) | Out-Null
$client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json") | Out-Null

$existing = New-Object System.Collections.Generic.HashSet[string]
$offset = 0
while ($true) {
    $page = Invoke-RestMethod -Uri ("https://app.nocodb.com/api/v2/tables/$table/records?limit=200&offset=$offset&fields=code") -Headers @{ "xc-token" = $tok } -TimeoutSec 60
    if (-not $page.list -or $page.list.Count -eq 0) { break }
    foreach ($r in $page.list) { if ($r.code) { [void]$existing.Add($r.code.Trim().ToUpperInvariant()) } }
    if ($page.pageInfo -and $page.pageInfo.isLastPage) { break }
    $offset += 200
}
Write-Output ("existing codes: " + $existing.Count)

$plans = @(
    @{ plan = "personal"; seats = 3; count = 100; note = "正式发售 · 个人版 1 人 3 台" },
    @{ plan = "team"; seats = 10; count = 50; note = "正式发售 · 机房/装机店/企业 10 台" }
)

$created = New-Object System.Collections.Generic.List[object]
foreach ($p in $plans) {
    $batch = New-Object System.Collections.Generic.List[object]
    while ($batch.Count -lt $p.count) {
        $code = New-Code
        if ($existing.Contains($code)) { continue }
        [void]$existing.Add($code)
        $batch.Add([ordered]@{ code = $code; plan = $p.plan; seats = $p.seats; status = "启用"; machines = ""; note = $p.note })
    }
    for ($i = 0; $i -lt $batch.Count; $i += 25) {
        $chunk = $batch.GetRange($i, [Math]::Min(25, $batch.Count - $i))
        $json = ConvertTo-Json -InputObject @($chunk) -Depth 5 -Compress
        $content = [System.Net.Http.StringContent]::new($json, [System.Text.Encoding]::UTF8, "application/json")
        $resp = $client.PostAsync("https://app.nocodb.com/api/v2/tables/$table/records", $content).Result
        $text = $resp.Content.ReadAsStringAsync().Result
        if ([int]$resp.StatusCode -ge 400) { throw ("upload failed " + [int]$resp.StatusCode + " " + $text) }
        Write-Output ("inserted " + $chunk.Count + " " + $p.plan + " -> " + [int]$resp.StatusCode)
    }
    foreach ($row in $batch) { $created.Add($row) }
}

$csv = Join-Path $outDir "batch-20261213.csv"
$created | ForEach-Object { [pscustomobject]@{ 激活码 = $_.code; 套餐 = $_.plan; 台数 = $_.seats; 状态 = $_.status; 备注 = $_.note } } |
    Export-Csv -LiteralPath $csv -NoTypeInformation -Encoding UTF8
$txt = Join-Path $outDir "batch-20261213.txt"
$created | ForEach-Object { $_.code + "  " + $_.plan + "  " + $_.seats + "台" } | Set-Content -LiteralPath $txt -Encoding UTF8

Write-Output ("TOTAL generated=" + $created.Count + " personal=" + ($created | Where-Object { $_.plan -eq "personal" }).Count + " team=" + ($created | Where-Object { $_.plan -eq "team" }).Count)
Write-Output ("CSV " + $csv)
Write-Output ("TXT " + $txt)

$total = Invoke-RestMethod -Uri ("https://app.nocodb.com/api/v2/tables/$table/records?limit=1&fields=code") -Headers @{ "xc-token" = $tok } -TimeoutSec 60
Write-Output ("server total now: " + $total.pageInfo.totalRows)
exit 0