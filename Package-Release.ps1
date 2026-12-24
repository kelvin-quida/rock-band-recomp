param(
    [Parameter(Mandatory = $true)]
    [string]$Version,
    [string]$BuildDir = "build-nxr",
    [string]$OutDir = "dist"
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path "$BuildDir\rockband1.exe")) {
    throw "rockband1.exe not found in '$BuildDir'. Build the project in Release mode first."
}
if (-not (Test-Path "$BuildDir\RockBandLauncher.exe")) {
    throw "RockBandLauncher.exe not found in '$BuildDir'. Build the launcher first."
}
if (-not (Test-Path "recomplauncher.json")) {
    throw "recomplauncher.json not found in repository root."
}
foreach ($document in @("README_RELEASE.md", "RELEASE_NOTES.md", "docs/diagnostics.md")) {
    if (-not (Test-Path -LiteralPath $document -PathType Leaf)) {
        throw "Required release document not found at '$document'."
    }
}

$staging = Join-Path $OutDir "RockBandRecomp-$Version-Windows-x64"
$zipPath = Join-Path $OutDir "RockBandRecomp-$Version-Windows-x64.zip"

if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
New-Item -ItemType Directory -Path $staging -Force | Out-Null

# Portable runtime files only (never ship rockband1.toml or recompdata so updates preserve user settings)
$runtimeFiles = @(
    "$BuildDir\rockband1.exe",
    "$BuildDir\rb1-input.dll",
    "$BuildDir\rexgpu-xenos.dll",
    "$BuildDir\rexruntime.dll",
    "$BuildDir\amd_fidelityfx_vk.dll",
    "$BuildDir\nvngx_dlss.dll",
    "$BuildDir\RockBandLauncher.exe",
    "$BuildDir\RockBandLauncher.dll",
    "$BuildDir\RockBandLauncher.deps.json",
    "$BuildDir\RockBandLauncher.runtimeconfig.json",
    "recomplauncher.json",
    "LICENSE",
    "THIRD_PARTY_NOTICES.md"
)

foreach ($file in $runtimeFiles) {
    if (Test-Path $file) {
        Copy-Item $file -Destination $staging -Force
    } else {
        Write-Warning "Optional/missing file skipped: $file"
    }
}

Copy-Item -LiteralPath "README_RELEASE.md" -Destination (Join-Path $staging "README.md")
Copy-Item -LiteralPath "RELEASE_NOTES.md" -Destination $staging
New-Item -ItemType Directory -Path (Join-Path $staging "docs") | Out-Null
Copy-Item -LiteralPath "docs/diagnostics.md" -Destination (Join-Path $staging "docs")
Compress-Archive -Path "$staging\*" -DestinationPath $zipPath -Force
Remove-Item $staging -Recurse -Force

Write-Host "Created portable release archive: $zipPath" -ForegroundColor Green
