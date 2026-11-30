# 《圩田》U4 真实点击测试（GUI interaction test）
# 启动 Windows Standalone（带 -weitianGuiTest），用操作系统的鼠标 / 键盘事件（user32 SetCursorPos + mouse_event / keybd_event）
# 点击真实界面按钮；按钮位置与游戏状态从游戏写出的 state.txt 读取（游戏只报告，不替脚本操作）。
# 用法（PowerShell）：
#   powershell -ExecutionPolicy Bypass -File tools\u4_gui_test.ps1 [-Width 1280 -Height 720]
# 结果：unity\Logs\u4\gui-<W>x<H>\gui-test-result.txt 与截图。测试期间请不要动鼠标键盘（脚本会把游戏窗口置前）。
param(
    [string]$Exe = (Join-Path $PSScriptRoot "..\unity\Builds\Windows\Weitian.exe"),
    [int]$Width = 1280,
    [int]$Height = 720,
    # 010：界面语言。默认不传（游戏在测试模式下用英文，现有断言不变）；-Lang zh 时用中文界面跑同一套点击，结果写到 gui-<W>x<H>-zh
    [string]$Lang = "",
    # 015：显示格距（只改画面换算，不改测试步骤）。默认不传 = 用 WeitianVisual.json；传值时结果写到 gui-<W>x<H>[-zh]-mpc<值>
    [string]$MetersPerCell = ""
)
$ErrorActionPreference = "Stop"
$Dir = Join-Path $PSScriptRoot ("..\unity\Logs\u4\gui-" + $Width + "x" + $Height + $(if ($Lang -ne "") { "-" + $Lang } else { "" }) + $(if ($MetersPerCell -ne "") { "-mpc" + $MetersPerCell } else { "" }))
$Dir = [System.IO.Path]::GetFullPath($Dir)
if (Test-Path $Dir) { Remove-Item -Recurse -Force $Dir }
New-Item -ItemType Directory -Force $Dir | Out-Null

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class W32 {
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool GetCursorPos(ref POINT p);
  [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
  [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
}
"@
[W32]::SetProcessDPIAware() | Out-Null

$results = New-Object System.Collections.Generic.List[string]
$script:fail = 0
function Log([string]$s) { $results.Add($s); Write-Host $s }
function Check([string]$name, [bool]$ok, [string]$detail) {
    if (-not $ok) { $script:fail++ }
    Log (($(if ($ok) { "PASS  " } else { "FAIL  " })) + $name + "  " + $detail)
}

function Read-State {
    $f = Join-Path $Dir "state.txt"
    for ($i = 0; $i -lt 20; $i++) {
        try {
            $lines = [System.IO.File]::ReadAllLines($f)
            $h = @{}
            foreach ($l in $lines) { $k = $l.IndexOf('='); if ($k -gt 0) { $h[$l.Substring(0, $k)] = $l.Substring($k + 1) } }
            if ($h.Count -gt 0) { return $h }
        } catch { }
        Start-Sleep -Milliseconds 100
    }
    throw "state.txt 读不到"
}
function Field($state, [string]$key, [string]$name) {
    $v = $state[$key]; if ($null -eq $v) { return $null }
    foreach ($part in $v.Split(';')) { $k = $part.IndexOf(':'); if ($k -gt 0 -and $part.Substring(0, $k) -eq $name) { return $part.Substring($k + 1) } }
    return $null
}
function Wait-State([scriptblock]$cond, [int]$seconds = 15) {
    $t = [DateTime]::Now.AddSeconds($seconds)
    while ([DateTime]::Now -lt $t) { $s = Read-State; if (& $cond $s) { return $s }; Start-Sleep -Milliseconds 200 }
    return (Read-State)
}

$proc = Start-Process -FilePath $Exe -ArgumentList (@("-screen-fullscreen", "0", "-screen-width", "$Width", "-screen-height", "$Height", "-weitianGuiTest", $Dir, "-logFile", (Join-Path $Dir "player.log")) + $(if ($Lang -ne "") { @("-weitianLang", $Lang) } else { @() }) + $(if ($MetersPerCell -ne "") { @("-weitianMetersPerCell", $MetersPerCell) } else { @() })) -PassThru
for ($i = 0; $i -lt 100 -and -not (Test-Path (Join-Path $Dir "state.txt")); $i++) { Start-Sleep -Milliseconds 300 }
Start-Sleep -Seconds 2
$proc.Refresh()
$hwnd = $proc.MainWindowHandle
# 015 诊断：客户区在屏幕上的位置，与屏幕工作区（不含任务栏）比较
Add-Type -AssemblyName System.Windows.Forms
$c0 = New-Object W32+POINT; [W32]::ClientToScreen($hwnd, [ref]$c0) | Out-Null
$wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
$diagWindow = "window client on screen x " + $c0.X + ".." + ($c0.X + $Width) + ", y " + $c0.Y + ".." + ($c0.Y + $Height) + "; screen working area " + $wa.Width + "x" + $wa.Height + " (taskbar below y " + $wa.Bottom + ")" + $(if ($c0.Y + $Height -gt $wa.Bottom) { "; bottom " + ($c0.Y + $Height - $wa.Bottom) + " px of the client are under the taskbar / off-screen" } else { "" })

function Focus { [W32]::ShowWindow($hwnd, 9) | Out-Null; [W32]::SetForegroundWindow($hwnd) | Out-Null; Start-Sleep -Milliseconds 150 }
# 015 诊断（只记录，不影响任何检查）：每次点击 / 按键前前台窗口是不是游戏、点击的屏幕点落在哪个窗口上、游戏实际收到的鼠标按下次数与焦点。
# 结果写到 diag.txt；最后一行是汇总。
$script:diag = New-Object System.Collections.Generic.List[string]
$script:diag.Add($diagWindow)
$script:clickLabel = ""
$script:diagBad = 0
function Click-At([int]$cx, [int]$cy) {
    Focus
    $fg = ([W32]::GetForegroundWindow() -eq $hwnd)
    $p = New-Object W32+POINT; $p.X = $cx; $p.Y = $cy
    [W32]::ClientToScreen($hwnd, [ref]$p) | Out-Null
    [W32]::SetCursorPos($p.X, $p.Y) | Out-Null
    # 015 诊断：系统实际把光标放到哪里（超出屏幕会被夹到边上），那一点上面是哪个窗口
    $q = New-Object W32+POINT; [W32]::GetCursorPos([ref]$q) | Out-Null
    $under = [W32]::GetAncestor([W32]::WindowFromPoint($q), 2)   # GA_ROOT
    $onGame = ($under -eq $hwnd)
    $clamped = ($q.X -ne $p.X) -or ($q.Y -ne $p.Y)
    Start-Sleep -Milliseconds 80
    [W32]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)   # LEFTDOWN
    Start-Sleep -Milliseconds 60
    [W32]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)   # LEFTUP
    Start-Sleep -Milliseconds 350
    $st = Read-State
    $bad = (-not $fg) -or (-not $onGame) -or $clamped
    if ($bad) { $script:diagBad++ }
    $script:diag.Add(("{0} click {1} client {2},{3} target screen {4},{5} actual cursor {6},{7} clamped={8} foreground={9} cursorOnGameWindow={10} gameFocusedAfter={11}{12}" -f (Get-Date -Format "HH:mm:ss.fff"), $script:clickLabel, $cx, $cy, $p.X, $p.Y, $q.X, $q.Y, $clamped, $fg, $onGame, $st["focused"], $(if ($bad) { "  <-- PROBLEM" } else { "" })))
    $script:clickLabel = ""
}
function Click([string]$id) {
    $s = Read-State
    $r = $s["btn." + $id]
    $script:clickLabel = $id
    if ($null -eq $r) { $script:diag.Add((Get-Date -Format "HH:mm:ss.fff") + " click " + $id + " NOT IN STATE (focused=" + $s["focused"] + ", drawer=" + $s["drawer"] + ", selected=" + $s["selected"] + ")"); Check ("click " + $id) $false "按钮不在界面上"; return }
    $a = $r.Split(',') | ForEach-Object { [int]$_ }
    Click-At ($a[0] + [int]($a[2] / 2)) ($a[1] + [int]($a[3] / 2))
}
function Key([byte]$vk) {
    Focus
    $fg = ([W32]::GetForegroundWindow() -eq $hwnd)
    if (-not $fg) { $script:diagBad++ }
    $script:diag.Add(("{0} key 0x{1:X2} foreground={2}{3}" -f (Get-Date -Format "HH:mm:ss.fff"), $vk, $fg, $(if (-not $fg) { "  <-- PROBLEM" } else { "" })))
    [W32]::keybd_event($vk, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 60
    [W32]::keybd_event($vk, 0, 2, [UIntPtr]::Zero); Start-Sleep -Milliseconds 350
}
function Shot([string]$name) { [System.IO.File]::WriteAllText((Join-Path $Dir "shot.txt"), $name); Start-Sleep -Milliseconds 900 }
function Advance-Days([int]$n) {
    $s = Read-State; $day = [int]$s["day"]
    Click "speed.x5"
    $s = Wait-State { param($x) [int]$x["day"] -ge $day + $n -and ([int]$x["tick"] % 4) -ge 1 } 40
    Click "speed.II"
    Start-Sleep -Milliseconds 500
    return (Read-State)
}

try {
    Log ("Weitian U4 GUI interaction test  " + $Width + "x" + $Height + "  " + (Get-Date -Format s))
    $s = Read-State
    Check "game running, paused at start" ($s["speed"] -eq "Paused") ("tick " + $s["tick"] + " screen " + $s["screen"])

    # U5：New Settlement 面板（开局时显示）→ 点 Hard → 实际 35 人；右下角 New Settlement → 点 Normal → 实际 25 人
    Check "New Settlement picker shown at start (default Normal)" ($s["picker"] -eq "1" -and $s["preset"] -eq "normal" -and $s["population"] -eq "25") ("preset " + $s["preset"] + ", population " + $s["population"])
    Shot "gui-0-new-settlement.png"
    Click "newgame.hard"
    $s = Wait-State { param($x) $x["preset"] -eq "hard" -and $x["picker"] -eq "0" }
    Check "click Hard starts a 35-survivor settlement (Core state)" ($s["preset"] -eq "hard" -and $s["population"] -eq "35" -and $s["tick"] -eq "0") ("preset " + $s["preset"] + ", population " + $s["population"])
    Click "footer.new"
    $s = Wait-State { param($x) $x["picker"] -eq "1" }
    Click "newgame.normal"
    $s = Wait-State { param($x) $x["preset"] -eq "normal" -and $x["picker"] -eq "0" }
    Check "click New Settlement > Normal starts a 25-survivor settlement" ($s["preset"] -eq "normal" -and $s["population"] -eq "25" -and $s["picker"] -eq "0") ("preset " + $s["preset"] + ", population " + $s["population"])

    # 1-4 打开 Workforce 抽屉
    Click "top.work"
    $s = Wait-State { param($x) $x["drawer"] -eq "Work" }
    Check "click Work opens Workforce drawer" ($s["drawer"] -eq "Work") ""
    Shot "gui-1-workforce.png"

    # 5-6 Farming +：显示 Pending，Core 未变
    $applied = [int](Field $s "job.1" "applied")
    Click "job1.plus"
    $s = Wait-State { param($x) (Field $x "job.1" "targetPending") -eq "1" }
    Check "click Farming + shows pending" ((Field $s "job.1" "targetPending") -eq "1" -and [int](Field $s "job.1" "applied") -eq $applied -and [int](Field $s "job.1" "target") -eq $applied + 1) (Field $s "job.1" "workersText")
    Shot "gui-2-target-pending.png"

    # 7-8 推进一天：生效
    $s = Advance-Days 1
    Check "target applied after one game day" ([int](Field $s "job.1" "applied") -eq $applied + 1 -and (Field $s "job.1" "targetPending") -eq "0") (Field $s "job.1" "workersText")

    # 9-10 优先级
    Click "job2.tier.Critical"
    $s = Wait-State { param($x) (Field $x "job.2" "priorityPending") -eq "1" }
    $pend = (Field $s "job.2" "priorityPending") -eq "1"
    $s = Advance-Days 1
    Check "click Forestry Critical: pending, then applied" ($pend -and (Field $s "job.2" "appliedTier") -eq "Critical") (Field $s "job.2" "appliedTier")
    Shot "gui-3-priority.png"

    # 11-15 选中伐木营地并暂停
    Click "job2.site"
    $s = Wait-State { param($x) $x["selectedJob"] -eq "2" }
    Check "click Site selects lumber camp" ($s["selectedJob"] -eq "2") $s["selected"].Substring(0, [Math]::Min(40, $s["selected"].Length))
    # U5.1 Order fuel（真实点击）：先显示 pending，下一游戏日进入 Core 工坊队列
    # 排着的批数 + 已完成的批数：推进期间工坊会烧掉一些批次，所以两者之和至少增加 30（自动补货只会再多加）
    $q0 = [int](Field $s "fuel" "batches"); $d0 = [int](Field $s "fuel" "done")
    Click "panel.orderfuel"
    $s = Wait-State { param($x) (Field $x "fuel" "pending") -eq "1" }
    $fp = ((Field $s "fuel" "pending") -eq "1") -and ([int](Field $s "fuel" "batches") -eq $q0)
    $s = Advance-Days 1
    $q1 = [int](Field $s "fuel" "batches"); $d1 = [int](Field $s "fuel" "done")
    Check "click Order fuel: pending, then queued in Core" ($fp -and (Field $s "fuel" "pending") -eq "0" -and ($q1 + $d1) - ($q0 + $d0) -ge 30) ("queued " + $q0 + " -> " + $q1 + ", burned " + ($d1 - $d0))
    Shot "gui-3b-order-fuel.png"
    $target2 = [int](Field $s "job.2" "applied")
    Click "panel.pause"
    $s = Wait-State { param($x) (Field $x "job.2" "paused") -eq "1" }
    $b0 = [int]$s["batches"]
    $s = Advance-Days 1
    Check "click Pause Work: paused, workers released, target kept" ((Field $s "job.2" "appliedPaused") -eq "1" -and [int](Field $s "job.2" "assigned") -eq 0 -and [int](Field $s "job.2" "applied") -eq $target2) ("status " + (Field $s "site.2" "status") + ", assigned " + (Field $s "job.2" "assigned"))
    Shot "gui-4-paused-worksite.png"

    # 16-19 恢复；没有空闲合格劳力时降低其他目标
    Click "panel.pause"
    $s = Advance-Days 1
    $free = [int](Field $s "job.2" "free"); $as = [int](Field $s "job.2" "assigned"); $ap = [int](Field $s "job.2" "applied")
    $honest = ($as -ge $ap) -or ($free -gt 0) -or ((Field $s "job.2" "shortfall") -like "*No available qualified workers*")
    Check "click Resume Work: resumed, staffing explained" ((Field $s "job.2" "appliedPaused") -eq "0" -and $honest) ("assigned " + $as + "/" + $ap + ", free " + $free + " | " + (Field $s "job.2" "shortfall"))
    if ($as -lt $ap -and $free -eq 0) { Shot "gui-6-no-qualified-workers.png" }
    Click "job1.minus"; Click "job1.minus"; Click "job1.minus"
    $s = Advance-Days 4
    Check "lowering Farming frees workers; lumber camp refills" ([int](Field $s "job.2" "assigned") -gt 0) ("assigned " + (Field $s "job.2" "assigned") + ", status " + (Field $s "site.2" "status"))
    Shot "gui-5-resumed-production.png"

    # 20-23 存档 → 改设置 → 读档
    Key 0x74   # F5
    $s = Wait-State { param($x) $x["status"] -like "Saved*" }
    $saved1 = [int](Field $s "job.1" "applied"); $savedTier = Field $s "job.2" "appliedTier"; $savedHash = $s["hash"]
    Click "job1.plus"; Click "job2.tier.Low"; Click "job3.site"; Start-Sleep -Milliseconds 300; Click "panel.pause"
    $s = Advance-Days 1
    $changed = [int](Field $s "job.1" "applied") -ne $saved1 -and (Field $s "job.2" "appliedTier") -eq "Low" -and (Field $s "job.3" "appliedPaused") -eq "1"
    Key 0x78   # F9
    $s = Wait-State { param($x) $x["status"] -like "Loaded*" }
    Check "F5 / change settings / F9 restores management settings" ($changed -and $s["status"] -like "Loaded OK*" -and [int](Field $s "job.1" "applied") -eq $saved1 -and (Field $s "job.2" "appliedTier") -eq $savedTier -and (Field $s "job.3" "appliedPaused") -eq "0" -and $s["hash"] -eq $savedHash) ($s["status"])
    Shot "gui-7-after-load.png"

    # ===== U6-B：事件流、来访者、家户小传（真实点击）=====
    Click "top.events"
    $s = Wait-State { param($x) $x["drawer"] -eq "Events" }
    $opened = $s["drawer"] -eq "Events"
    Click "top.events"
    $s = Wait-State { param($x) $x["drawer"] -eq "None" }
    Check "click Events opens and closes the events drawer" ($opened -and $s["drawer"] -eq "None") $s["drawer"]
    # 默认种子：第 20、22 天各来一群来访者
    $tries = 0
    while ([int]$s["visitors"] -lt 2 -and $tries -lt 6) { $s = Advance-Days 2; $tries++ }
    Check "visitors arrive (Core, Player layer)" ([int]$s["visitors"] -ge 1) ("visitors " + $s["visitors"] + ", day " + $s["day"])
    Click "top.events"
    $s = Wait-State { param($x) $x["drawer"] -eq "Events" }
    Click "event0"
    $s = Wait-State { param($x) (Field $x "u6" "selEvent") -eq "0" }
    Check "click an event selects it" ((Field $s "u6" "selEvent") -eq "0") ($s["event0"])
    Shot "gui-8-events.png"
    if ((Field $s "u6" "visitorsOpen") -ne "1") { Click "top.visitors"; $s = Wait-State { param($x) (Field $x "u6" "visitorsOpen") -eq "1" } }
    $noAccept = $true
    foreach ($k in $s.Keys) { if ($k -like "btn.*accept*") { $noAccept = $false } }
    Check "visitors panel: reject / wait / host shown, no Accept" ((Field $s "u6" "visitorsOpen") -eq "1" -and $null -ne $s["btn.visitor0.reject"] -and $null -ne $s["btn.visitor0.defer"] -and $null -ne $s["btn.visitor0.host"] -and $noAccept) ""
    Shot "gui-9-visitors.png"
    # 拒绝第一群
    $g1 = Field $s "visitor0" "group"
    Click "visitor0.reject"
    $s = Wait-State { param($x) (Field $x "visitor0" "pending") -eq "1" }
    $p1 = (Field $s "visitor0" "pending") -eq "1"
    $s = Advance-Days 1
    $still = $false
    foreach ($i in 0..2) { if ((Field $s ("visitor" + $i) "group") -eq $g1) { $still = $true } }
    Check "click Turn away: pending, then the group is gone from the waiting list" ($p1 -and -not $still) ("group " + $g1 + ", visitors now " + $s["visitors"])
    # 第二群：搁置，然后临时收留
    $tries = 0
    while ([int]$s["visitors"] -lt 1 -and $tries -lt 6) { $s = Advance-Days 2; $tries++ }
    $g2 = Field $s "visitor0" "group"; $d0 = [int](Field $s "visitor0" "defers")
    Click "visitor0.defer"
    $s = Wait-State { param($x) (Field $x "visitor0" "pending") -eq "1" }
    $s = Advance-Days 1
    Check "click Wait: the group's wait count goes up" ((Field $s "visitor0" "group") -eq $g2 -and [int](Field $s "visitor0" "defers") -eq $d0 + 1) ("group " + $g2 + " defers " + (Field $s "visitor0" "defers"))
    Click "visitor0.host"
    $s = Wait-State { param($x) (Field $x "visitor0" "pending") -eq "1" }
    $s = Advance-Days 1
    Check "click Host: the group is hosted (status 3)" ((Field $s "visitor0" "group") -eq $g2 -and (Field $s "visitor0" "status") -eq "3") ("status " + (Field $s "visitor0" "status"))
    Click "visitors.close"
    $s = Wait-State { param($x) (Field $x "u6" "visitorsOpen") -eq "0" }
    Check "close the visitors panel" ((Field $s "u6" "visitorsOpen") -eq "0") ""
    # 家户小传
    Click "top.events"
    Click "top.households"
    $s = Wait-State { param($x) (Field $x "u6" "historyOpen") -eq "1" }
    $h0 = [int](Field $s "u6" "house")
    Click "history.next"
    $s = Wait-State { param($x) [int](Field $x "u6" "house") -ne $h0 }
    $moved = [int](Field $s "u6" "house") -ne $h0
    Shot "gui-10-household.png"
    Click "history.close"
    $s = Wait-State { param($x) (Field $x "u6" "historyOpen") -eq "0" }
    Check "click Households, next household, close" ($moved -and (Field $s "u6" "historyOpen") -eq "0") ("household " + $h0 + " -> next")
    # 原有按钮没有被挤出：Work 抽屉的 Order fuel 与伐木营地面板的 Order fuel
    Click "top.work"
    $s = Wait-State { param($x) $x["drawer"] -eq "Work" }
    $of = $s["btn.site2.orderfuel"]; $site = $s["btn.job2.site"]
    $ofOk = $false; $siteOk = $false
    $scale = [Math]::Max(1.0, $Height / 900.0)
    if ($null -ne $of) { $a = $of.Split(',') | ForEach-Object { [int]$_ }; $ofOk = ($a[0] + $a[2]) -le [int](418 * $scale) }
    if ($null -ne $site) { $a = $site.Split(',') | ForEach-Object { [int]$_ }; $siteOk = ($a[0] + $a[2]) -le [int](418 * $scale) }
    Click "job2.site"
    $s = Wait-State { param($x) $x["selectedJob"] -eq "2" }
    Check "existing buttons still inside the drawer (Order fuel, Site) and panel Order fuel present" ($ofOk -and $siteOk -and $null -ne $s["btn.panel.orderfuel"]) ("site2.orderfuel " + $of + ", job2.site " + $site)
    Click "top.work"

    # ===== 009：教育设置（人口抽屉）=====
    Click "top.population"
    $s = Wait-State { param($x) $x["drawer"] -eq "Population" }
    $lv0 = [int](Field $s "edu" "level")
    $scale = [Math]::Max(1.0, $Height / 900.0)
    $inside = $true
    foreach ($id in @("edu.less", "edu.more")) { $r = $s["btn." + $id]; if ($null -eq $r) { $inside = $false } else { $a = $r.Split(',') | ForEach-Object { [int]$_ }; if (($a[0] + $a[2]) -gt [int](278 * $scale)) { $inside = $false } } }
    Check "education buttons shown inside the population drawer" $inside ("less " + $s["btn.edu.less"] + ", more " + $s["btn.edu.more"])
    Click "edu.less"
    $s = Wait-State { param($x) (Field $x "edu" "pending") -eq "1" }
    $ep = (Field $s "edu" "pending") -eq "1"
    $s = Advance-Days 1
    Check "click Fewer protected: pending, then applied in Core" ($ep -and [int](Field $s "edu" "level") -eq $lv0 - 1 -and (Field $s "edu" "applied") -eq (Field $s "edu" "priority")) ("level " + $lv0 + " -> " + (Field $s "edu" "level") + ", Core priority " + (Field $s "edu" "applied"))
    Shot "gui-11-education.png"
    Click "edu.more"
    $s = Wait-State { param($x) (Field $x "edu" "pending") -eq "1" }
    $s = Advance-Days 1
    Check "click More protected: back to the starting level" ([int](Field $s "edu" "level") -eq $lv0 -and (Field $s "edu" "applied") -eq (Field $s "edu" "priority")) ("level " + (Field $s "edu" "level"))
    Click "top.population"
    $s = Wait-State { param($x) $x["drawer"] -eq "None" }
    Check "top bar and shortcut buttons still present" ($null -ne $s["btn.top.work"] -and $null -ne $s["btn.top.events"] -and $null -ne $s["btn.top.visitors"] -and $null -ne $s["btn.top.households"] -and $null -ne $s["btn.speed.x10"]) ""

    # 速度按钮回归
    foreach ($pair in @(@("speed.x1", "X1"), @("speed.x2", "X2"), @("speed.x5", "X5"), @("speed.x10", "X10"), @("speed.II", "Paused"))) {
        Click $pair[0]
        $s = Wait-State { param($x) $x["speed"] -eq $pair[1] } 5
        Check ("click " + $pair[0]) ($s["speed"] -eq $pair[1]) $s["speed"]
    }
    $t0 = [int]$s["tick"]; Start-Sleep -Seconds 2; $s = Read-State
    Check "paused game does not advance" ([int]$s["tick"] -eq $t0) ("tick " + $s["tick"])
}
catch { Check "script error" $false $_.Exception.Message }
finally {
    [System.IO.File]::WriteAllText((Join-Path $Dir "quit.txt"), "1")
    if (-not $proc.WaitForExit(15000)) { $proc.Kill() }
    Log ("exit code " + $proc.ExitCode)
    Log ($(if ($script:fail -eq 0) { "RESULT: PASS" } else { "RESULT: FAIL (" + $script:fail + ")" }))
    [System.IO.File]::WriteAllLines((Join-Path $Dir "gui-test-result.txt"), $results)
    $script:diag.Add("SUMMARY problem clicks/keys " + $script:diagBad + " of " + ($script:diag.Count) + " (game not foreground, cursor clamped off-screen, or cursor not over the game window)")
    [System.IO.File]::WriteAllLines((Join-Path $Dir "diag.txt"), $script:diag)
}
