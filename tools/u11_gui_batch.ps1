# 015：真实点击测试的批量运行（调查不稳定用）。每次运行的结果与诊断复制到 unity\Logs\u11\gui\<配置>-run<n>\，最后打印汇总。
# 用法：powershell -ExecutionPolicy Bypass -File tools\u11_gui_batch.ps1 [-Runs 2] [-Configs "1280x720,1920x1080,1280x720-zh,1920x1080-zh"]
param([int]$Runs = 2, [string]$Configs = "1280x720,1920x1080,1280x720-zh,1920x1080-zh", [string]$Tag = "")
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root ("unity\Logs\u11\gui" + $(if ($Tag -ne "") { "-" + $Tag } else { "" }))
New-Item -ItemType Directory -Force $out | Out-Null
$summary = New-Object System.Collections.Generic.List[string]
foreach ($cfg in $Configs.Split(',')) {
    $parts = $cfg.Split('-'); $wh = $parts[0].Split('x'); $lang = $(if ($parts.Length -gt 1) { $parts[1] } else { "" })
    for ($i = 1; $i -le $Runs; $i++) {
        $a = @("-ExecutionPolicy", "Bypass", "-File", (Join-Path $PSScriptRoot "u4_gui_test.ps1"), "-Width", $wh[0], "-Height", $wh[1])
        if ($lang -ne "") { $a += @("-Lang", $lang) }
        powershell @a *> $null
        $src = Join-Path $root ("unity\Logs\u4\gui-" + $wh[0] + "x" + $wh[1] + $(if ($lang -ne "") { "-" + $lang } else { "" }))
        $dst = Join-Path $out ($cfg + "-run" + $i)
        if (Test-Path $dst) { Remove-Item -Recurse -Force $dst }
        Copy-Item -Recurse $src $dst
        $res = Join-Path $dst "gui-test-result.txt"
        $p = 0; $f = 0
        if (Test-Path $res) { $p = (Select-String -Path $res -Pattern '^PASS').Count; $f = (Select-String -Path $res -Pattern '^FAIL').Count }
        $d = Join-Path $dst "diag.txt"
        $diagSum = $(if (Test-Path $d) { (Get-Content $d | Select-Object -Last 1) } else { "no diag" })
        $win = $(if (Test-Path $d) { (Get-Content $d | Select-Object -First 1) } else { "" })
        $summary.Add($cfg + " run" + $i + ": pass " + $p + " fail " + $f + " | " + $diagSum + " | " + $win)
    }
}
$summary | ForEach-Object { Write-Output $_ }
[System.IO.File]::WriteAllLines((Join-Path $out "summary.txt"), $summary)
