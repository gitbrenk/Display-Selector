#requires -Version 7.0
<#
.SYNOPSIS
Builds Display Selector: format check, tests, self-contained single-file publish, and the unsigned installer.

.EXAMPLE
./build.ps1
#>
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

function Invoke-Step {
    param([string]$Name, [scriptblock]$Action)
    Write-Host "==> $Name"
    & $Action
    if ($LASTEXITCODE -ne 0) {
        throw "$Name failed with exit code $LASTEXITCODE."
    }
}

Invoke-Step 'dotnet format --verify-no-changes' { dotnet format --verify-no-changes }
Invoke-Step 'dotnet test' { dotnet test }

$csproj = Join-Path $PSScriptRoot 'src/DisplaySelector.App/DisplaySelector.App.csproj'
$version = ([xml](Get-Content $csproj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) {
    throw 'Could not read <Version> from DisplaySelector.App.csproj.'
}
$version = $version.Trim()
$versionInfoVersion = if ($version -match '^\d+\.\d+\.\d+\.\d+$') { $version } else { "$version.0" }

Invoke-Step 'dotnet publish (win-x64, single file, self-contained)' {
    dotnet publish src/DisplaySelector.App -p:PublishProfile=win-x64
}

$isccCandidates = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
)
$iscc = $isccCandidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) {
    throw 'Inno Setup 6 (ISCC.exe) was not found. Install it with: winget install JRSoftware.InnoSetup'
}

Invoke-Step 'ISCC (unsigned installer)' {
    & $iscc "/DAppVersion=$version" "/DVersionInfoVersion=$versionInfoVersion" 'installer\DisplaySelector.iss'
}

$installer = Join-Path $PSScriptRoot 'artifacts/installer/DisplaySelectorSetup.exe'
Write-Host "Done. Installer: $installer"
