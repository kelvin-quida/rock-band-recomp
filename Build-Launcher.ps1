param(
    [string]$OutputDir = "$PSScriptRoot\build-nxr"
)

$ErrorActionPreference = "Stop"

$project = Join-Path $PSScriptRoot "launcher-src\RockBandLauncher.csproj"
if (-not (Test-Path $project)) {
    throw "Launcher project not found at $project"
}

Write-Host "Building RockBandLauncher..."
dotnet publish $project `
    -c Release `
    -r win-x64 `
    --no-self-contained `
    -o $OutputDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

Write-Host "Launcher built at: $(Join-Path $OutputDir 'RockBandLauncher.exe')"
