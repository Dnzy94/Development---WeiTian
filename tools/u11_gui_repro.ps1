# 015：真实点击测试不稳定的复现（只用于调查）。在跑 u4_gui_test.ps1 的同时，用一个置顶窗口模拟"别的窗口出现在游戏前面"：
#   -Scenario taskbar ：整个运行期间，屏幕底部 y ≥ 工作区下沿（任务栏那一条）被一个置顶窗口盖住（模拟任务栏浮到游戏窗口前面）；
#   -Scenario cover   ：运行开始 DelaySeconds 秒后，一个置顶窗口盖住整个工作区 HoldSeconds 秒（模拟别的程序被拿到前面）；
#   -Scenario popup   ：运行开始 DelaySeconds 秒后，一个置顶窗口盖住游戏窗口顶栏附近 HoldSeconds 秒（模拟通知 / 别的程序弹窗）。
# 结果与诊断复制到 unity\Logs\u11\gui-repro\<场景>-<配置>\。
param([string]$Scenario = "taskbar", [int]$Width = 1920, [int]$Height = 1080, [string]$Lang = "", [int]$DelaySeconds = 25, [int]$HoldSeconds = 20)
$root = Split-Path $PSScriptRoot -Parent
Add-Type -AssemblyName System.Windows.Forms
$wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
$sb = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
if ($Scenario -eq "taskbar") { $x = 0; $y = $wa.Bottom; $w = $sb.Width; $h = $sb.Height - $wa.Bottom; $delay = 0; $hold = 3600 }
elseif ($Scenario -eq "cover") { $x = 0; $y = 0; $w = $sb.Width; $h = $wa.Bottom; $delay = $DelaySeconds; $hold = $HoldSeconds }
else { $x = 0; $y = 40; $w = $Width + 40; $h = 160; $delay = $DelaySeconds; $hold = $HoldSeconds }
$helper = @"
Add-Type -AssemblyName System.Windows.Forms
Start-Sleep -Seconds $delay
`$f = New-Object System.Windows.Forms.Form
`$f.FormBorderStyle = 'None'; `$f.TopMost = `$true; `$f.ShowInTaskbar = `$false; `$f.StartPosition = 'Manual'
`$f.Location = New-Object System.Drawing.Point($x, $y); `$f.Size = New-Object System.Drawing.Size($w, $h)
`$f.BackColor = [System.Drawing.Color]::FromArgb(40, 40, 60); `$f.Text = 'u11 repro occluder'
`$t = New-Object System.Windows.Forms.Timer; `$t.Interval = $($hold * 1000); `$t.Add_Tick({ `$f.Close() }); `$t.Start()
[System.Windows.Forms.Application]::Run(`$f)
"@
$hp = Join-Path $env:TEMP "u11_repro_helper.ps1"
[System.IO.File]::WriteAllText($hp, $helper)
$occ = Start-Process powershell -ArgumentList @("-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", $hp) -PassThru
$a = @("-ExecutionPolicy", "Bypass", "-File", (Join-Path $PSScriptRoot "u4_gui_test.ps1"), "-Width", $Width, "-Height", $Height)
if ($Lang -ne "") { $a += @("-Lang", $Lang) }
powershell @a *> $null
if (-not $occ.HasExited) { $occ.Kill() }
$cfg = "" + $Width + "x" + $Height + $(if ($Lang -ne "") { "-" + $Lang } else { "" })
$src = Join-Path $root ("unity\Logs\u4\gui-" + $cfg)
$dst = Join-Path $root ("unity\Logs\u11\gui-repro\" + $Scenario + "-" + $cfg)
if (Test-Path $dst) { Remove-Item -Recurse -Force $dst }
New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
Copy-Item -Recurse $src $dst
$res = Join-Path $dst "gui-test-result.txt"
$p = (Select-String -Path $res -Pattern '^PASS').Count; $f = (Select-String -Path $res -Pattern '^FAIL').Count
Write-Output ($Scenario + " " + $cfg + ": pass " + $p + " fail " + $f)
Select-String -Path $res -Pattern '^FAIL' | ForEach-Object { $_.Line }
Get-Content (Join-Path $dst "diag.txt") | Select-String "PROBLEM|NOT IN STATE|SUMMARY" | Select-Object -First 12 | ForEach-Object { $_.Line }
