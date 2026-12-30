# 构建 NSIS 安装包：先单文件发布（可跳过），再用 makensis 生成
#   publish/SigxorTranslate-<version>-win-x64-setup.exe 及同名 .sha256
#
# 用法:
#   .\scripts\build-installer.ps1                       # 发布 + 打安装包
#   .\scripts\build-installer.ps1 -SkipPublish          # 复用已有 publish/win-x64
#   .\scripts\build-installer.ps1 -Makensis "D:\App\Package\NSIS3.11\makensis.exe"

param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [string]$Runtime = 'win-x64',

    [string]$PublishDir = '',

    [string]$OutputDir = '',

    [string]$Makensis = '',

    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

$versionPath = Join-Path $root 'VERSION'
if (-not (Test-Path $versionPath)) {
    Write-Error "Missing VERSION: $versionPath"
    exit 1
}
$semver = ([System.IO.File]::ReadAllText($versionPath, [System.Text.Encoding]::UTF8)).Trim()
if ($semver -notmatch '^\d+\.\d+\.\d+$') {
    Write-Error "VERSION '$semver' is not semver"
    exit 1
}

$project = Join-Path $root 'SigxorTranslate\SigxorTranslate.csproj'
[xml]$projectXml = [System.IO.File]::ReadAllText($project, [System.Text.Encoding]::UTF8)
$appId = $projectXml.Project.PropertyGroup.AssemblyName
if (-not $appId) { $appId = 'SigxorTranslate' }

if (-not $PublishDir) { $PublishDir = Join-Path $root "publish\$Runtime" }
if (-not $OutputDir) { $OutputDir = Join-Path $root 'publish' }
$PublishDir = [System.IO.Path]::GetFullPath($PublishDir)
$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)

if (-not $SkipPublish) {
    & (Join-Path $PSScriptRoot 'publish.ps1') `
        -Configuration $Configuration `
        -Runtime $Runtime `
        -OutputDir $PublishDir
    if ($LASTEXITCODE -ne 0) {
        Write-Error "publish.ps1 failed with exit code $LASTEXITCODE"
        exit $LASTEXITCODE
    }
}

$exe = Join-Path $PublishDir "$appId.exe"
$notice = Join-Path $PublishDir 'NOTICE'
if (-not (Test-Path $exe)) {
    Write-Error "Not found: $exe (run publish first or drop -SkipPublish)"
    exit 1
}
if (-not (Test-Path $notice)) {
    Write-Error "Not found: $notice"
    exit 1
}

function Resolve-Makensis([string]$explicit) {
    if ($explicit) {
        if (Test-Path $explicit) { return (Resolve-Path $explicit).Path }
        throw "makensis not found at -Makensis path: $explicit"
    }
    if ($env:MAKENSIS -and (Test-Path $env:MAKENSIS)) {
        return (Resolve-Path $env:MAKENSIS).Path
    }
    $cmd = Get-Command makensis -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    $candidates = @()
    if (${env:ProgramFiles(x86)}) {
        $candidates += (Join-Path ${env:ProgramFiles(x86)} 'NSIS\makensis.exe')
    }
    if ($env:ProgramFiles) {
        $candidates += (Join-Path $env:ProgramFiles 'NSIS\makensis.exe')
    }
    if ($env:LOCALAPPDATA) {
        $candidates += (Join-Path $env:LOCALAPPDATA 'Programs\NSIS\makensis.exe')
    }
    $candidates += 'C:\ProgramData\chocolatey\lib\nsis\tools\makensis.exe'
    # 便携版 NSIS 常见解压位置（按版本号倒序取最新）
    foreach ($pattern in @('D:\App\Package\NSIS*', 'C:\tools\NSIS*', "$env:USERPROFILE\scoop\apps\nsis\current")) {
        if ($pattern -and (Test-Path $pattern)) {
            $candidates += (Get-ChildItem -Path $pattern -Directory -ErrorAction SilentlyContinue |
                Sort-Object Name -Descending |
                ForEach-Object { Join-Path $_.FullName 'makensis.exe' })
            if (Test-Path (Join-Path $pattern 'makensis.exe')) {
                $candidates += (Join-Path $pattern 'makensis.exe')
            }
        }
    }
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path $candidate)) { return $candidate }
    }
    throw "未找到 makensis.exe：请安装 NSIS 3.x（https://nsis.sourceforge.io/Download），或用 -Makensis 指定路径 / 设置环境变量 MAKENSIS"
}

$makensisPath = Resolve-Makensis $Makensis

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$setupName = "$appId-$semver-$Runtime-setup.exe"
$setupPath = Join-Path $OutputDir $setupName
if (Test-Path $setupPath) {
    Remove-Item -LiteralPath $setupPath -Force
}

$nsi = Join-Path $root 'installer\SigxorTranslate.nsi'
$icon = Join-Path $root 'SigxorTranslate\Resources\icon.ico'
$license = Join-Path $root 'LICENSE'

$nsiArgs = @(
    "/DAPP_VERSION=$semver",
    "/DSRCDIR=$PublishDir",
    "/DOUTFILE=$setupPath",
    "/DICONFILE=$icon",
    "/DLICENSEFILE=$license",
    $nsi
)

Write-Host "Building NSIS installer $setupName ..."
Write-Host "makensis $($nsiArgs -join ' ')"
& $makensisPath @nsiArgs
if ($LASTEXITCODE -ne 0) {
    Write-Error "makensis failed with exit code $LASTEXITCODE"
    exit $LASTEXITCODE
}

if (-not (Test-Path $setupPath)) {
    Write-Error "Installer not produced: $setupPath"
    exit 1
}

$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $setupPath).Hash.ToLowerInvariant()
[System.IO.File]::WriteAllText(
    "$setupPath.sha256",
    "$hash  $setupName`n",
    [System.Text.UTF8Encoding]::new($false))

$sizeMb = [math]::Round((Get-Item -LiteralPath $setupPath).Length / 1MB, 2)
Write-Host "[ok] installer -> $setupPath ($sizeMb MB)"
