# 1단계(MVP) 완료 기준 자동 검증 스크립트
# 사용법:  pwsh -File tools\verify-mvp.ps1
# 주의: 마우스 커서를 잠깐 움직여 독을 클릭한다 (끝나면 원위치). 계산기가 한 번 실행됐다가 닫힌다.
$ErrorActionPreference = 'Stop'

Add-Type @"
using System;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class W {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", EntryPoint="GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
  [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, IntPtr e);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  public struct RECT { public int Left, Top, Right, Bottom; }
  public struct POINT { public int X, Y; }
  public static List<IntPtr> VisibleWindowsOf(uint pid) {
    var list = new List<IntPtr>();
    EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h)) list.Add(h); return true; }, IntPtr.Zero);
    return list;
  }
  public static string Title(IntPtr h) { var sb = new StringBuilder(256); GetWindowText(h, sb, 256); return sb.ToString(); }
  public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(150); mouse_event(2, 0, 0, 0, IntPtr.Zero); System.Threading.Thread.Sleep(60); mouse_event(4, 0, 0, 0, IntPtr.Zero); }
}
"@

$exe = "$env:LOCALAPPDATA\DockBar\DockBar.exe"
$results = [ordered]@{}
function Report($name, [bool]$ok, $detail) { $results[$name] = $ok; "{0} {1}  ({2})" -f ($(if ($ok) { '[PASS]' } else { '[FAIL]' })), $name, $detail }

# 깨끗한 상태에서 시작
Get-Process DockBar -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Milliseconds 500

# ── 기준 2: 여러 번 실행해도 하나만 ───────────────────────────
1..4 | ForEach-Object { Start-Process $exe; Start-Sleep -Milliseconds 300 }
Start-Sleep -Seconds 3
$procs = @(Get-Process DockBar -ErrorAction SilentlyContinue)
$dockWindows = if ($procs.Count -ge 1) { @([W]::VisibleWindowsOf([uint32]$procs[0].Id)) } else { @() }
Report "여러 번 실행해도 독은 하나" ($procs.Count -eq 1 -and $dockWindows.Count -eq 1) "4회 실행 → 프로세스 $($procs.Count)개, 보이는 창 $($dockWindows.Count)개"
if ($procs.Count -lt 1) { throw "DockBar가 실행되지 않았습니다." }
$hwnd = $dockWindows[0]

# ── 기준 5: 작업 표시줄 / Alt+Tab 제외 ────────────────────────
$ex = [W]::GetWindowLongPtr($hwnd, -20).ToInt64()
$owner = [W]::GetWindow($hwnd, 4)  # GW_OWNER
$isTool = ($ex -band 0x80) -ne 0; $isApp = ($ex -band 0x40000) -ne 0; $noAct = ($ex -band 0x08000000) -ne 0; $topmost = ($ex -band 0x8) -ne 0
# 셸 규칙: 보이는 창 중 TOOLWINDOW가 아니고 (소유자가 없거나 APPWINDOW인) 창만 작업 표시줄/Alt+Tab에 나온다
$appearsInTaskbar = (-not $isTool) -and ($owner -eq [IntPtr]::Zero -or $isApp)
Report "작업 표시줄/Alt+Tab에 안 나타남" ((-not $appearsInTaskbar) -and $isTool -and -not $isApp) ("ExStyle=0x{0:X8} TOOLWINDOW={1} APPWINDOW={2} TOPMOST={3}" -f $ex, $isTool, $isApp, $topmost)

# 위치: 상단 중앙
$r = New-Object W+RECT; [void][W]::GetWindowRect($hwnd, [ref]$r)
Add-Type -AssemblyName System.Windows.Forms
$wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
$centerDiff = [math]::Abs((($r.Left + $r.Right) / 2) - ($wa.Left + $wa.Width / 2))
Report "주 모니터 상단 중앙 + 항상 위" ($centerDiff -le 2 -and ($r.Top - $wa.Top) -le 20 -and $topmost) "창=($($r.Left),$($r.Top))-($($r.Right),$($r.Bottom)) 작업영역=$wa 중앙오차=${centerDiff}px"

# ── 기준 4: 독을 클릭해도 포커스 유지 ─────────────────────────
$saved = New-Object W+POINT; [void][W]::GetCursorPos([ref]$saved)
$scale = [W]::GetDpiForWindow($hwnd) / 96.0
$cy = [int](($r.Top + $r.Bottom) / 2)
$fgBefore = [W]::GetForegroundWindow()
[W]::Click($r.Left + [int](4 * $scale), $cy)   # 독 배경(왼쪽 여백) 클릭
Start-Sleep -Milliseconds 400
$fgAfter = [W]::GetForegroundWindow()
Report "독 클릭 후 포커스 유지" ($fgBefore -eq $fgAfter -and $fgAfter -ne $hwnd) "전='$([W]::Title($fgBefore))' 후='$([W]::Title($fgAfter))'"

# ── 기준 3: 아이콘 클릭 → 앱 실행 (기본 설정 3번째 = 계산기) ─────
$calcBefore = @(Get-Process CalculatorApp -ErrorAction SilentlyContinue).Count
# 레이아웃: 테두리 패딩 6 + 버튼 마진 3 + (패딩 6 + 아이콘 40 + 패딩 6)/2, 버튼 간격 58 (논리 px)
$x = $r.Left + [int]((6 + 3 + 26 + 2 * 58) * $scale)
[W]::Click($x, $cy)
$launched = $false
for ($i = 0; $i -lt 20 -and -not $launched; $i++) { Start-Sleep -Milliseconds 500; $launched = @(Get-Process CalculatorApp -ErrorAction SilentlyContinue).Count -gt $calcBefore }
Report "아이콘 클릭 시 앱 실행 (Store 앱: 계산기)" $launched "CalculatorApp 프로세스 $calcBefore → $(@(Get-Process CalculatorApp -ErrorAction SilentlyContinue).Count)"
if ($launched -and $calcBefore -eq 0) { Get-Process CalculatorApp -ErrorAction SilentlyContinue | Stop-Process -Force }
[void][W]::SetCursorPos($saved.X, $saved.Y)

# ── 기준 1: 자동 시작 (재부팅 대신 Run 키 명령을 그대로 실행해 확인) ──
$cfg = Get-Content "$env:APPDATA\DockBar\config.json" -Raw | ConvertFrom-Json
$run = (Get-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Run -Name DockBar -ErrorAction SilentlyContinue).DockBar
$expected = "`"$exe`""
Report "Run 키가 고정 배포 경로를 가리킴" ($cfg.autoStart -and $run -eq $expected) "Run=$run"

Get-Process DockBar | Stop-Process -Force; Start-Sleep -Milliseconds 500
# 로그인 시 Explorer가 하듯 Run 값의 명령줄을 그대로 실행
Start-Process cmd.exe -ArgumentList "/c start `"`" $run" -WindowStyle Hidden
Start-Sleep -Seconds 3
$p = @(Get-Process DockBar -ErrorAction SilentlyContinue)
Report "Run 키 명령으로 독이 실행됨 (재부팅 시뮬레이션)" ($p.Count -eq 1 -and $p[0].Path -eq $exe) "프로세스 $($p.Count)개, 경로=$($p[0].Path)"

""
$failed = @($results.GetEnumerator() | Where-Object { -not $_.Value }).Count
if ($failed -eq 0) { "모든 자동 검증 통과 ($($results.Count)개). 실제 재부팅 확인은 수동으로 해 주세요." } else { "실패 $failed 개" ; exit 1 }
