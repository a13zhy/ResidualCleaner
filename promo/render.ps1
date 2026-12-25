param([string]$Name)
$edge='C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
$dir='D:\WorkIsland\ResidualCleaner\promo'
$map=@{
  'cover-1080'      = @(1080,1080)
  'detail-1080'     = @(1080,1080)
  'wide-a-1200x900' = @(1200,900)
  'wide-b-1200x900' = @(1200,900)
}
$names = if($Name){ @($Name) } else { $map.Keys }
foreach($n in $names){
  $w=$map[$n][0]; $h=$map[$n][1]
  $out = Join-Path $dir "$n.png"
  if(Test-Path $out){ Remove-Item $out -Force }
  $prof = Join-Path $env:TEMP ("edge-shot-" + [guid]::NewGuid().ToString('N').Substring(0,8))
  $args=@('--headless=old','--disable-gpu','--hide-scrollbars','--no-first-run','--no-default-browser-check',
          "--user-data-dir=$prof",'--force-device-scale-factor=1',"--window-size=$w,$h",
          "--screenshot=$out","file:///D:/WorkIsland/ResidualCleaner/promo/$n.html")
  $p=Start-Process -FilePath $edge -ArgumentList $args -PassThru
  $p | Wait-Process -Timeout 30 -ErrorAction SilentlyContinue
  Start-Sleep -Milliseconds 1200
  if(Test-Path $out){ Write-Output ("$n -> {0} bytes" -f (Get-Item $out).Length) } else { Write-Output "$n -> FAILED" }
  Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object { $_.CommandLine -like "*$prof*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
}
