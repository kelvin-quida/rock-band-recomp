# Rock Band Recomp v0.2.1

## Changes
- Recomp Launcher now opens the standalone `RockBandLauncher.exe` instead of launching `rockband1.exe` directly.
- `Package-Release.ps1` now ships `RockBandLauncher.exe` (and its .NET runtime files) in the portable release.

## Included files
- `rockband1.exe`
- `rb1-input.dll`, `rexgpu-xenos.dll`, `rexruntime.dll`
- `amd_fidelityfx_vk.dll`, `nvngx_dlss.dll`
- `RockBandLauncher.exe` + runtime files
- `recomplauncher.json`, `LICENSE`, `THIRD_PARTY_NOTICES.md`

## Notes
- Requires .NET 10 runtime installed (launcher is framework-dependent).
- Build the launcher first with `.\Build-Launcher.ps1` before packaging.