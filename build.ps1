<#
.SYNOPSIS
    Dock Bar 빌드 스크립트.

.DESCRIPTION
    dist\ 폴더에 단일 exe와 공유용 zip(exe + install.cmd + uninstall.cmd + README.txt)을 만든다.
    버전은 src\DockBar\DockBar.csproj 의 <Version> 값을 쓴다. zip에 들어가는 설치 파일은 packaging\ 폴더에 있다.

      (기본)       가벼운 exe (약 250KB). 실행하는 PC에 .NET 8 Desktop Runtime 필요
      -Standalone  런타임 포함 exe (약 70MB). 아무것도 설치 안 된 PC에서도 실행
      -All         위 두 가지 모두 (다른 사람에게 공유할 때)
      -Install     빌드 후 내 PC에 설치: 실행 중인 독 종료 → %LOCALAPPDATA%\DockBar\DockBar.exe 로 복사 → 다시 실행
                   (설정 파일 %APPDATA%\DockBar\config.json 은 건드리지 않는다)

.EXAMPLE
    .\build.ps1                 # 가벼운 exe만
    .\build.ps1 -Install        # 빌드하고 내 PC의 독 업데이트
    .\build.ps1 -All            # 공유용 두 가지 모두
#>
[CmdletBinding()]
param(
    [switch]$Standalone,
    [switch]$All,
    [switch]$Install
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$project = Join-Path $root 'src\DockBar\DockBar.csproj'
$dist = Join-Path $root 'dist'
$runtime = 'win-x64'

# ── 준비 ─────────────────────────────────────────────────────────

# winget으로 막 설치한 직후에는 현재 창의 PATH에 dotnet이 없을 수 있어서 시스템 PATH를 다시 읽는다.
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    $env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')
}
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw ".NET SDK를 찾을 수 없습니다. 먼저 설치하세요:  winget install Microsoft.DotNet.SDK.8"
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

$version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { $version = '0.0.0' }

# 무엇을 만들지: 기본은 가벼운 exe. -Standalone만 주면 런타임 포함만. -All이면 둘 다.
# -Install은 가벼운 exe를 쓰므로 함께 만든다.
$buildLight = $All -or $Install -or (-not $Standalone)
$buildStandalone = $All -or $Standalone

New-Item -ItemType Directory -Force $dist | Out-Null

# ── 빌드 ─────────────────────────────────────────────────────────

function Invoke-Publish {
    param([string]$Name, [bool]$SelfContained)

    $outDir = Join-Path $root "publish\$Name"
    $sc = if ($SelfContained) { 'true' } else { 'false' }
    $publishArgs = @(
        'publish', $project,
        '-c', 'Release',
        '-r', $runtime,
        '--self-contained', $sc,
        '-p:PublishSingleFile=true',
        '-o', $outDir,
        '--nologo'
    )
    if ($SelfContained) {
        # WPF는 네이티브 DLL(그래픽 등)이 있어서 exe 안에 같이 넣어야 진짜 "파일 하나"가 된다.
        # 압축하면 크기가 절반 정도로 준다 (첫 실행이 아주 조금 느려지는 대신).
        $publishArgs += '-p:IncludeNativeLibrariesForSelfExtract=true'
        $publishArgs += '-p:EnableCompressionInSingleFile=true'
    }

    Write-Host ""
    Write-Host "==> $Name 빌드 중..." -ForegroundColor Cyan
    & dotnet @publishArgs | Out-Host   # Out-Host: 진행 상황을 화면에 보여주고, 함수 반환값에는 섞이지 않게
    if ($LASTEXITCODE -ne 0) { throw "$Name 빌드 실패 (exit $LASTEXITCODE)" }

    return (Join-Path $outDir 'DockBar.exe')
}

$results = @()

$packaging = Join-Path $root 'packaging'

<#
  공유용 zip 만들기: DockBar.exe + install.cmd + uninstall.cmd + README.txt
  - zip 안의 파일 이름은 영어만 쓴다. Windows PowerShell 5.1의 Compress-Archive는 한글 파일 이름이 깨질 수 있다.
  - README.txt의 {{VERSION}}, {{VARIANT}}를 채워 넣는다.
#>
function New-Package {
    param([string]$Exe, [string]$ZipName, [string]$VariantNote)

    $stage = Join-Path $dist "_stage\$ZipName"
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    New-Item -ItemType Directory -Force $stage | Out-Null

    Copy-Item $Exe (Join-Path $stage 'DockBar.exe')
    Copy-Item (Join-Path $packaging 'install.cmd') $stage
    Copy-Item (Join-Path $packaging 'uninstall.cmd') $stage
    $readme = [IO.File]::ReadAllText((Join-Path $packaging 'README.txt'))
    $readme = $readme.Replace('{{VERSION}}', "v$version").Replace('{{VARIANT}}', $VariantNote)
    # BOM 있는 UTF-8: 오래된 메모장에서도 한글이 깨지지 않게
    [IO.File]::WriteAllText((Join-Path $stage 'README.txt'), $readme, (New-Object Text.UTF8Encoding $true))

    $zip = Join-Path $dist "$ZipName.zip"
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -Force
    Remove-Item (Join-Path $dist '_stage') -Recurse -Force
    return $zip
}

if ($buildLight) {
    $exe = Invoke-Publish -Name 'light' -SelfContained $false
    $name = "DockBar-v$version-$runtime"
    $target = Join-Path $dist "$name.exe"
    Copy-Item $exe $target -Force
    $lightExe = $target
    $zip = New-Package -Exe $exe -ZipName $name -VariantNote (
        "※ 이 파일은 가벼운 버전입니다. 실행하려면 .NET 8 Desktop Runtime 이 필요합니다.`r`n" +
        "  없으면 실행할 때 설치 안내 창이 뜹니다. 설치가 번거로우면 -standalone 버전을 쓰세요.")
    $results += [pscustomobject]@{ 종류 = '가벼운 exe (.NET 8 필요)'; 파일 = $target }
    $results += [pscustomobject]@{ 종류 = '  └ 공유용 zip'; 파일 = $zip }
}

if ($buildStandalone) {
    $exe = Invoke-Publish -Name 'standalone' -SelfContained $true
    $name = "DockBar-v$version-$runtime-standalone"
    $target = Join-Path $dist "$name.exe"
    Copy-Item $exe $target -Force
    $zip = New-Package -Exe $exe -ZipName $name -VariantNote (
        "※ 이 파일은 런타임 포함 버전입니다. 따로 설치할 것 없이 바로 실행됩니다.")
    $results += [pscustomobject]@{ 종류 = '런타임 포함 exe'; 파일 = $target }
    $results += [pscustomobject]@{ 종류 = '  └ 공유용 zip'; 파일 = $zip }
}

# ── 설치 (내 PC) ─────────────────────────────────────────────────

if ($Install) {
    $installDir = Join-Path $env:LOCALAPPDATA 'DockBar'
    $installExe = Join-Path $installDir 'DockBar.exe'
    Write-Host ""
    Write-Host "==> 설치: $installExe" -ForegroundColor Cyan

    # 실행 중이면 exe 파일이 잠겨 있어서 덮어쓸 수 없다 → 먼저 종료
    $running = Get-Process DockBar -ErrorAction SilentlyContinue
    if ($running) {
        $running | Stop-Process -Force
        $running | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue
    }

    New-Item -ItemType Directory -Force $installDir | Out-Null
    Copy-Item $lightExe $installExe -Force

    # 다시 실행. 자동 시작(Run 레지스트리) 경로는 독이 시작될 때 스스로 확인·갱신한다.
    Start-Process $installExe
    Start-Sleep -Seconds 2
    if (Get-Process DockBar -ErrorAction SilentlyContinue) {
        Write-Host "  독을 다시 실행했습니다." -ForegroundColor Green
    } else {
        Write-Warning "독이 실행되지 않았습니다. $installExe 를 직접 실행해 보세요."
    }
}

# ── 결과 ─────────────────────────────────────────────────────────

Write-Host ""
Write-Host "[OK] 완료 (버전 $version)" -ForegroundColor Green
$results | ForEach-Object {
    $size = (Get-Item $_.파일).Length
    $sizeText = if ($size -ge 1MB) { '{0:N1} MB' -f ($size / 1MB) } else { '{0:N0} KB' -f ($size / 1KB) }
    Write-Host ("  {0,-24} {1,9}  {2}" -f $_.종류, $sizeText, $_.파일)
}
