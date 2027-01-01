<#
.SYNOPSIS
    Build (and optionally deploy) BuildOrderWidget - the classic UWP Xbox Game Bar
    AoE4 build-order overlay.

    Modeled on build-widget.ps1. This project is a legacy non-SDK UWP project that
    Visual Studio 2026's IDE cannot load; build it with VS 2022 MSBuild.

.PARAMETER Configuration
    Debug (default) or Release. Release uses the .NET Native toolchain and is slow.

.PARAMETER Platform
    x64 (default) or ARM64.

.PARAMETER Deploy
    After building, register the loose AppX layout for the current user. Then open
    Game Bar with Win+G and pick "AoE4 Build Order".

.PARAMETER Rebuild
    Clean before building.

.EXAMPLE
    .\build-build-order-widget.ps1
    .\build-build-order-widget.ps1 -Deploy
    .\build-build-order-widget.ps1 -Configuration Release -Platform ARM64
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',

    [ValidateSet('x64', 'ARM64')]
    [string]$Platform = 'x64',

    [switch]$Deploy,

    [switch]$Rebuild
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$project = Join-Path $root 'BuildOrderWidget\BuildOrderWidget.csproj'

if (-not (Test-Path $project)) {
    throw "Can't find $project"
}

# --- Locate MSBuild ---
# MUST be Visual Studio 2022's MSBuild. VS 2026 (18.x) compiles the project but its Roslyn
# emits an assembly the classic-UWP .NET Core 2.2 runtime can't load.
function Find-MSBuild {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        $path = & $vswhere -products * -version '[17.0,18.0)' `
            -requires Microsoft.VisualStudio.Workload.Universal `
            -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
        if ($path -and (Test-Path $path)) { return $path }

        $any2022 = & $vswhere -products * -version '[17.0,18.0)' `
            -requires Microsoft.Component.MSBuild `
            -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
        if ($any2022 -and (Test-Path $any2022)) {
            Write-Warning "VS 2022 found but without the Universal Windows Platform workload - the build may fail. Install it via the VS Installer."
            return $any2022
        }
    }
    foreach ($f in @(
        "$env:ProgramFiles\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe",
        "$env:ProgramFiles\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\MSBuild.exe",
        "$env:ProgramFiles\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\MSBuild.exe"
    )) { if (Test-Path $f) { return $f } }

    throw @"
Visual Studio 2022 with the 'Universal Windows Platform development' workload is required to
build this widget (VS 2026 produces an assembly the UWP runtime can't load). Install it:

  winget install Microsoft.VisualStudio.2022.Community
  & "`${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\setup.exe" modify ``
    --installPath "`$env:ProgramFiles\Microsoft Visual Studio\2022\Community" ``
    --add Microsoft.VisualStudio.Workload.Universal --includeRecommended --norestart --passive
"@
}

$msbuild = Find-MSBuild
Write-Host "MSBuild : $msbuild" -ForegroundColor Cyan
Write-Host "Project : $project"
Write-Host "Config  : $Configuration | $Platform`n"

# Restore and build MUST be separate MSBuild invocations for classic UWP.
$common = @(
    "/p:Configuration=$Configuration",
    "/p:Platform=$Platform",
    '/nologo',
    '/verbosity:minimal'
)

Write-Host "Restoring..." -ForegroundColor Cyan
& $msbuild $project '/t:Restore' @common
if ($LASTEXITCODE -ne 0) { throw "Restore failed (exit $LASTEXITCODE)." }

$buildTarget = if ($Rebuild) { 'Rebuild' } else { 'Build' }
Write-Host "`nBuilding ($buildTarget)..." -ForegroundColor Cyan
& $msbuild $project "/t:$buildTarget" @common
if ($LASTEXITCODE -ne 0) { throw "Build failed (exit $LASTEXITCODE)." }

$binDir = Join-Path $root "BuildOrderWidget\bin\$Platform\$Configuration"
$appxManifest = Join-Path $binDir 'AppxManifest.xml'
$msix = Get-ChildItem (Join-Path $root 'BuildOrderWidget\AppPackages') -Recurse -Filter '*.msix' -EA 0 |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1

Write-Host "`nBuild OK." -ForegroundColor Green
if (Test-Path $appxManifest) { Write-Host "Loose layout : $appxManifest" }
if ($msix)                   { Write-Host "MSIX package : $($msix.FullName)" }

if ($Deploy) {
    if (-not (Test-Path $appxManifest)) {
        throw "Expected loose layout not found at $appxManifest"
    }

    $depDir = Join-Path $root "BuildOrderWidget\AppPackages"
    Get-ChildItem $depDir -Recurse -Filter "*.appx" -EA 0 |
        Where-Object { $_.FullName -match "\\Dependencies\\$Platform\\" } |
        ForEach-Object {
            Write-Host "Dependency: $($_.Name)" -ForegroundColor DarkGray
            try { Add-AppxPackage -Path $_.FullName -EA Stop } catch { }  # already-installed is fine
        }

    # TODO: replace this placeholder identity after Partner Center reservation.
    foreach ($packageName in @(
            'TODO.ReplaceWithPartnerCenterIdentity.BuildOrderWidget')) {
        Get-AppxPackage -Name $packageName -EA 0 | ForEach-Object {
            Write-Host "Removing previous registration $($_.Name) $($_.Version)..." -ForegroundColor DarkGray
            Remove-AppxPackage -Package $_.PackageFullName -EA 0
        }
    }

    Write-Host "`nRegistering widget for the current user..." -ForegroundColor Cyan
    Add-AppxPackage -Register $appxManifest

    Get-Process -EA 0 |
        Where-Object { $_.Name -match 'GameBar|XboxGameBarWidgets|GameBarFTServer' } |
        Stop-Process -Force -EA 0
    Write-Host "Restarted Game Bar." -ForegroundColor DarkGray

    Write-Host "`nDeployed. Press Win+G, open the widget menu, pick 'AoE4 Build Order'." -ForegroundColor Green
    Write-Host "Pin it so the overlay stays visible after Game Bar is dismissed." -ForegroundColor Green
}
