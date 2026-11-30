# 추가 기능 검증: 위치(모니터×가장자리) / 배경 투명도 / 자동 숨김 / 드래그 앤 드롭 / 기존 MVP 기준
# 사용법:  pwsh -File tools\verify-features.ps1
# 주의: 마우스를 직접 움직이고 클릭한다(끝나면 원위치). 실행 중 마우스를 건드리지 말 것.
#       config.json은 테스트 동안 바꿨다가 끝나면 원래대로 복원한다.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing

Add-Type -ReferencedAssemblies System.Windows.Forms, System.Drawing, System.Drawing.Primitives, System.ComponentModel.Primitives, System.Threading.Thread @"
using System;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;
public static class T {
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, IntPtr e);
  [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
  [DllImport("user32.dll", EntryPoint="GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
  [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
  public struct RECT { public int Left, Top, Right, Bottom; }

  public static IntPtr FindDock(uint pid) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h)) { found = h; return false; } return true; }, IntPtr.Zero);
    return found;
  }
  public static long ExStyle(IntPtr h) { return GetWindowLongPtr(h, -20).ToInt64(); }

  // 실제 하드웨어 입력처럼 마우스 이동 (OLE 드래그 루프가 인식하도록 SetCursorPos가 아니라 입력 이벤트로)
  public static void MoveTo(int x, int y) {
    var vs = SystemInformation.VirtualScreen;
    int nx = (int)((x - vs.Left) * 65535.0 / (vs.Width - 1));
    int ny = (int)((y - vs.Top) * 65535.0 / (vs.Height - 1));
    mouse_event(0x0001 | 0x8000 | 0x4000, nx, ny, 0, IntPtr.Zero); // MOVE | ABSOLUTE | VIRTUALDESK
  }
  public static void Glide(int x0, int y0, int x1, int y1, int steps, int ms) {
    for (int i = 1; i <= steps; i++) { MoveTo(x0 + (x1 - x0) * i / steps, y0 + (y1 - y0) * i / steps); Thread.Sleep(ms); }
  }
  public static void Click(int x, int y) { MoveTo(x, y); Thread.Sleep(150); mouse_event(2, 0, 0, 0, IntPtr.Zero); Thread.Sleep(60); mouse_event(4, 0, 0, 0, IntPtr.Zero); }

  /// 탐색기에서 파일을 끌어오는 것과 같은 OLE 드래그: 작은 창에서 누른 채 → 가장자리(자동 숨김 해제) → 독 위에 놓기
  public static string DragFiles(string[] files, int sx, int sy, int hx, int hy, int tx, int ty) {
    string result = null;
    var t = new Thread(() => {
      var form = new Form { StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(sx - 40, sy - 40),
                            Size = new System.Drawing.Size(80, 80), FormBorderStyle = FormBorderStyle.None, TopMost = true, ShowInTaskbar = false };
      form.Show(); Application.DoEvents();
      MoveTo(sx, sy); Thread.Sleep(100); mouse_event(2, 0, 0, 0, IntPtr.Zero); Thread.Sleep(100); Application.DoEvents();
      var mover = new Thread(() => {
        Thread.Sleep(300);
        Glide(sx, sy, hx, hy, 15, 20);    // 가장자리 감지 영역으로
        Thread.Sleep(900);                // ShowDelay(300ms) 이상 머물기
        Glide(hx, hy, tx, ty, 10, 20);    // 독 위 목표 지점으로
        Thread.Sleep(400);
        mouse_event(4, 0, 0, 0, IntPtr.Zero);
      });
      mover.Start();
      var data = new DataObject(DataFormats.FileDrop, files);
      result = form.DoDragDrop(data, DragDropEffects.Copy | DragDropEffects.Link).ToString();
      mover.Join();
      form.Close();
    });
    t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
    return result;
  }
}
"@
# 테스트 스크립트도 실제 픽셀 좌표를 쓰도록 (독과 같은 PerMonitorV2)
[void][T]::SetProcessDpiAwarenessContext([IntPtr]-4)

$exe = "$env:LOCALAPPDATA\DockBar\DockBar.exe"
$cfgPath = "$env:APPDATA\DockBar\config.json"
$backup = Get-Content $cfgPath -Raw -Encoding utf8
$baseCfg = $backup | ConvertFrom-Json
$results = [ordered]@{}
function Report($name, [bool]$ok, $detail) { $results[$name] = $ok; "{0} {1}  ({2})" -f ($(if ($ok) { '[PASS]' } else { '[FAIL]' })), $name, $detail }

function Write-Cfg([hashtable]$over) {
  $c = [ordered]@{ iconSize = 40; autoStart = $true; monitor = 1; edge = 'top'; autoHide = $false; showDelayMs = 300; hideDelayMs = 700; transparency = 30; items = $baseCfg.items }
  foreach ($k in $over.Keys) { $c[$k] = $over[$k] }
  [IO.File]::WriteAllText($cfgPath, ($c | ConvertTo-Json -Depth 5), [Text.UTF8Encoding]::new($false))
}
function Stop-Dock { Get-Process DockBar -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Milliseconds 400 }
function Start-Dock([hashtable]$over) {
  Stop-Dock; Write-Cfg $over; Start-Process $exe
  for ($i = 0; $i -lt 30; $i++) { Start-Sleep -Milliseconds 200; $p = Get-Process DockBar -ErrorAction SilentlyContinue; if ($p) { $h = [T]::FindDock([uint32]$p[0].Id); if ($h -ne [IntPtr]::Zero) { break } } }
  Start-Sleep -Milliseconds 800  # 레이아웃/위치 확정 대기
  $script:hwnd = $h; $r = New-Object T+RECT; [void][T]::GetWindowRect($h, [ref]$r); $script:rect = $r
  $script:scale = [T]::GetDpiForWindow($h) / 96.0
}
function Get-Rect { $r = New-Object T+RECT; [void][T]::GetWindowRect($script:hwnd, [ref]$r); $r }
function Is-Hidden { ([T]::ExStyle($script:hwnd) -band 0x20) -ne 0 }   # WS_EX_TRANSPARENT = 숨김 상태
function Pixel($x, $y) { $b = New-Object Drawing.Bitmap 1, 1; $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($x, $y, 0, 0, $b.Size); $c = $b.GetPixel(0, 0); $g.Dispose(); $b.Dispose(); $c }

$screens = @([Windows.Forms.Screen]::AllScreens | Sort-Object @{e = { -not $_.Primary } }, @{e = { $_.Bounds.Left } }, @{e = { $_.Bounds.Top } })
$savedCursor = [Windows.Forms.Cursor]::Position
$park = { $wa = $screens[0].WorkingArea; [T]::MoveTo($wa.Left + [int]($wa.Width / 2), $wa.Top + [int]($wa.Height / 2)) }

try {
  & $park

  # ── 1. 위치: 모니터 × 가장자리 ─────────────────────────────
  for ($m = 1; $m -le $screens.Count; $m++) {
    foreach ($edge in 'top', 'bottom', 'left', 'right') {
      Start-Dock @{ monitor = $m; edge = $edge }
      $r = $script:rect; $wa = $screens[$m - 1].WorkingArea; $mg = [math]::Round(4 * $script:scale)
      $cx = ($r.Left + $r.Right) / 2; $cy = ($r.Top + $r.Bottom) / 2
      $wcx = $wa.Left + $wa.Width / 2; $wcy = $wa.Top + $wa.Height / 2
      $w = $r.Right - $r.Left; $h = $r.Bottom - $r.Top
      $ok = switch ($edge) {
        'top'    { [math]::Abs($r.Top - ($wa.Top + $mg)) -le 1 -and [math]::Abs($cx - $wcx) -le 2 -and $w -gt $h }
        'bottom' { [math]::Abs($r.Bottom - ($wa.Bottom - $mg)) -le 1 -and [math]::Abs($cx - $wcx) -le 2 -and $w -gt $h }
        'left'   { [math]::Abs($r.Left - ($wa.Left + $mg)) -le 1 -and [math]::Abs($cy - $wcy) -le 2 -and $h -gt $w }
        'right'  { [math]::Abs($r.Right - ($wa.Right - $mg)) -le 1 -and [math]::Abs($cy - $wcy) -le 2 -and $h -gt $w }
      }
      Report "위치 모니터$m-$edge" $ok "독=($($r.Left),$($r.Top))-($($r.Right),$($r.Bottom)) 작업영역=$($wa.Left),$($wa.Top),$($wa.Right),$($wa.Bottom)"
    }
  }

  # ── 2. 배경 투명도 ────────────────────────────────────────
  # 독 배경(왼쪽 여백) 한 점의 색: 0% → 정확히 #202020, 100% → 독이 없을 때 그 자리 색과 동일
  Start-Dock @{ transparency = 0 }
  $px = $script:rect.Left + [int](5 * $script:scale); $py = [int](($script:rect.Top + $script:rect.Bottom) / 2)
  $c0 = Pixel $px $py
  Stop-Dock; Start-Sleep -Milliseconds 300; $under = Pixel $px $py
  Start-Dock @{ transparency = 50 }; $c50 = Pixel $px $py
  Start-Dock @{ transparency = 100 }; $c100 = Pixel $px $py
  $exp50 = [math]::Round(0x20 * 0.5 + $under.R * 0.5)
  Report "투명도 0% = 불투명 배경" ($c0.R -eq 0x20 -and $c0.G -eq 0x20 -and $c0.B -eq 0x20) "색=$($c0.R),$($c0.G),$($c0.B)"
  Report "투명도 50% = 반쯤 비침" ([math]::Abs($c50.R - $exp50) -le 3) "색=$($c50.R) 기대≈$exp50 (아래 화면 $($under.R))"
  Report "투명도 100% = 배경 안 보임" ([math]::Abs($c100.R - $under.R) -le 2 -and [math]::Abs($c100.G - $under.G) -le 2) "색=$($c100.R),$($c100.G),$($c100.B) 아래=$($under.R),$($under.G),$($under.B)"

  # ── 3. 자동 숨김 ──────────────────────────────────────────
  foreach ($edge in 'top', 'left') {
    Start-Dock @{ autoHide = $true; edge = $edge }
    $fg = [T]::GetForegroundWindow()
    $shownAtStart = -not (Is-Hidden)
    Start-Sleep -Milliseconds 2500
    $hiddenLater = Is-Hidden
    $r = Get-Rect; $wa = $screens[0].WorkingArea
    if ($edge -eq 'top') { $hx = [int](($r.Left + $r.Right) / 2); $hy = $wa.Top + 1 } else { $hx = $wa.Left + 1; $hy = [int](($r.Top + $r.Bottom) / 2) }
    # 그냥 지나가기 (100ms) → 안 나타나야 함
    [T]::MoveTo($hx, $hy); Start-Sleep -Milliseconds 100; & $park; Start-Sleep -Milliseconds 600
    $stillHidden = Is-Hidden
    # 머물기 (700ms) → 나타나야 함
    [T]::MoveTo($hx, $hy); Start-Sleep -Milliseconds 800
    $appeared = -not (Is-Hidden)
    # 독 위로 이동해도 계속 보여야 함
    [T]::MoveTo([int](($r.Left + $r.Right) / 2), [int](($r.Top + $r.Bottom) / 2)); Start-Sleep -Milliseconds 1200
    $stays = -not (Is-Hidden)
    # 벗어나면 숨어야 함
    & $park; Start-Sleep -Milliseconds 1300
    $hiddenAgain = Is-Hidden
    $fgKept = [T]::GetForegroundWindow() -eq $fg
    Report "자동 숨김($edge): 시작 시 잠깐 보였다 숨음" ($shownAtStart -and $hiddenLater) "시작 보임=$shownAtStart, 2.5초 후 숨김=$hiddenLater"
    Report "자동 숨김($edge): 지나가면 무시, 머물면 나타남" ($stillHidden -and $appeared) "100ms 통과 후 숨김=$stillHidden, 0.8초 머문 후 보임=$appeared"
    Report "자동 숨김($edge): 독 위에선 유지, 벗어나면 숨음 + 포커스 유지" ($stays -and $hiddenAgain -and $fgKept) "독 위 유지=$stays, 벗어난 후 숨김=$hiddenAgain, 포커스 유지=$fgKept"
  }

  # 숨은 독이 클릭을 가로채지 않는지: 숨은 상태에서 독 자리를 클릭 → 독이 나타나지 않고 아래 창이 클릭을 받음
  # (WS_EX_TRANSPARENT 확인으로 대신함: 위 'Is-Hidden' 이 바로 그 스타일)

  # ── 4. 드래그 앤 드롭 (자동 숨김 상태에서 가장자리로 끌고 와 아이콘 1과 2 사이에 놓기) ──
  Start-Dock @{ autoHide = $true; edge = 'top' }
  Start-Sleep -Milliseconds 2500
  $r = Get-Rect; $wa = $screens[0].WorkingArea; $s = $script:scale
  $dropX = $r.Left + [int]((2 + 6 + 58) * $s); $dropY = [int](($r.Top + $r.Bottom) / 2)   # 첫 아이콘과 둘째 아이콘 경계
  $files = @("$env:WINDIR\System32\charmap.exe", "D:\myproject")
  $effect = [T]::DragFiles($files, $wa.Left + 300, $wa.Top + 400, [int](($r.Left + $r.Right) / 2), $wa.Top + 1, $dropX, $dropY)
  Start-Sleep -Milliseconds 800
  $after = Get-Content $cfgPath -Raw -Encoding utf8 | ConvertFrom-Json
  $ok = $after.items.Count -eq $baseCfg.items.Count + 2 -and $after.items[1].path -eq $files[0] -and $after.items[2].path -eq $files[1]
  Report "드래그 앤 드롭: 놓은 위치(1번 뒤)에 2개 추가" $ok "결과=$effect, 항목 $($baseCfg.items.Count)→$($after.items.Count): [1]=$($after.items[1].name)|$($after.items[1].path) [2]=$($after.items[2].name)|$($after.items[2].path)"
  $r2 = Get-Rect
  Report "드래그 앤 드롭: 독에 즉시 반영(너비 증가)" (($r2.Right - $r2.Left) -gt ($r.Right - $r.Left)) "너비 $($r.Right - $r.Left) → $($r2.Right - $r2.Left)"
  # 같은 파일을 다시 놓으면 중복 추가 안 됨
  $effect2 = [T]::DragFiles(@($files[0]), $wa.Left + 300, $wa.Top + 400, [int](($r2.Left + $r2.Right) / 2), $wa.Top + 1, [int](($r2.Left + $r2.Right) / 2), $dropY)
  Start-Sleep -Milliseconds 800
  $after2 = Get-Content $cfgPath -Raw -Encoding utf8 | ConvertFrom-Json
  Report "드래그 앤 드롭: 이미 있는 항목은 중복 추가 안 함" ($after2.items.Count -eq $after.items.Count) "항목 수 $($after.items.Count) → $($after2.items.Count)"

  # ── 5. 기존 MVP 기준 재확인 (자동 숨김 끔) ──────────────────
  Stop-Dock; Write-Cfg @{}
  1..4 | ForEach-Object { Start-Process $exe; Start-Sleep -Milliseconds 250 }
  Start-Sleep -Seconds 2
  Report "중복 실행 방지" (@(Get-Process DockBar).Count -eq 1) "4회 실행 → $(@(Get-Process DockBar).Count)개"
  $script:hwnd = [T]::FindDock([uint32](Get-Process DockBar)[0].Id); $r = Get-Rect; $s = [T]::GetDpiForWindow($script:hwnd) / 96.0
  $ex = [T]::ExStyle($script:hwnd)
  Report "작업 표시줄/Alt+Tab 제외" ((($ex -band 0x80) -ne 0) -and (($ex -band 0x40000) -eq 0)) ("ExStyle=0x{0:X8}" -f $ex)
  $fg = [T]::GetForegroundWindow(); [T]::Click($r.Left + [int](5 * $s), [int](($r.Top + $r.Bottom) / 2)); Start-Sleep -Milliseconds 400
  Report "독 클릭 시 포커스 유지" ([T]::GetForegroundWindow() -eq $fg) ""
  $calc0 = @(Get-Process CalculatorApp -ErrorAction SilentlyContinue).Count
  [T]::Click($r.Left + [int]((2 + 6 + 3 + 26 + 2 * 58) * $s), [int](($r.Top + $r.Bottom) / 2))
  $ok = $false; for ($i = 0; $i -lt 20 -and -not $ok; $i++) { Start-Sleep -Milliseconds 500; $ok = @(Get-Process CalculatorApp -ErrorAction SilentlyContinue).Count -gt $calc0 }
  Report "아이콘 클릭 시 앱 실행" $ok "계산기"
  if ($ok -and $calc0 -eq 0) { Get-Process CalculatorApp | Stop-Process -Force }
}
finally {
  # 원래 설정 복원 후 독 재시작
  Stop-Dock
  [IO.File]::WriteAllText($cfgPath, $backup, [Text.UTF8Encoding]::new($false))
  Start-Process $exe
  [Windows.Forms.Cursor]::Position = $savedCursor
}

""
$failed = @($results.GetEnumerator() | Where-Object { -not $_.Value }).Count
"통과 $($results.Count - $failed) / $($results.Count)"
if ($failed -gt 0) { exit 1 }
