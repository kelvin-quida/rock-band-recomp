# Rock Band Recomp v0.4.1

## Changes
- Fixed a native crash (`0xC0000005` access violation in `VCRUNTIME140.dll!memcpy`) in `NativeXRenderer` (`StateTracker::Enter` / `ScanPackets`) when a command buffer segment change (`KickSegment` / `NewSegment`) encountered an `IM_LOAD` / `IM_LOAD_IMMEDIATE` or `LOAD_ALU_CONSTANT` packet whose length or address exceeded the 512 MB physical memory arena.

## Included files
- `rockband1.exe`
- `rb1-input.dll`, `rexgpu-xenos.dll`, `rexruntime.dll`
- `amd_fidelityfx_vk.dll`, `nvngx_dlss.dll`
- `RockBandLauncher.exe` + runtime files
- `recomplauncher.json`, `LICENSE`, `THIRD_PARTY_NOTICES.md`

## Notes
- Requires .NET 10 runtime installed (launcher is framework-dependent).
- Internal resolution scaling (`native_x_renderer_resolution_scale`) applies to the **Vulkan - NativeXRenderer (Recommended)** backend.

---

# Rock Band Recomp v0.4.0

## Changes
- **Redesigned Rock Band 1 Launcher** (`RockBandLauncher.exe`):
  - New 3-tab layout (**Play**, **Controls**, **Settings**) with custom dark theme (`rgb(34, 46, 132)` accent) and embedded Rock Band hero background on the **Play** tab.
  - **TBRBRecomp-inspired Controls tab**: live device sidebar (`Devices detected`) via `rb1-input.dll`, mutually exclusive **Active** toggle (only one device active at a time), colored fret/pad indicators, 2 binding slots per keyboard action, complete **Menu & Navigation** bindings, and **Reset** button.
  - **Auto-strum for both Keyboard and Physical Controllers**: unified **Auto-strum** switch above **Instrument**; physical controllers now use `rex::input::TapStrum` (`controller_auto_strum`) matching keyboard chord/hold timing.
  - **Real Controller Button & Trigger Labels**: `rb1-input.dll` now exports `BR_Label` using SDL3 gamepad mappings (e.g. `A`, `B`, `X`, `Y`, `LB`, `RB`, `LT`, `RT`, `Cross`, `Circle`, `L1`, `R1`, `L2`, `R2`) and supports binding triggers/axes (`LT`/`RT`) and bidirectional analog stick whammy (`L-Stick (Up/Down)`).

## Included files
- `rockband1.exe`
- `rb1-input.dll`, `rexgpu-xenos.dll`, `rexruntime.dll`
- `amd_fidelityfx_vk.dll`, `nvngx_dlss.dll`
- `RockBandLauncher.exe` + runtime files
- `recomplauncher.json`, `LICENSE`, `THIRD_PARTY_NOTICES.md`

## Notes
- Requires .NET 10 runtime installed (launcher is framework-dependent).
- Internal resolution scaling (`native_x_renderer_resolution_scale`) applies to the **Vulkan - NativeXRenderer (Recommended)** backend.

---

# Rock Band Recomp v0.3.0

## Changes
- Fixed 4K (and 1080p/1440p) resolution selection in `RockBandLauncher.exe` and `recomplauncher.json`: the launcher now sets `native_x_renderer_resolution_scale` (`1.0` for 720p, `1.5` for 1080p, `2.0` for 1440p, `3.0` for 4K) using invariant culture formatting so NativeXRenderer actually renders at the chosen internal resolution in both Windowed and Fullscreen modes.
- Fixed oversized/stretched windowed mode when selecting a resolution larger than the monitor or with Windows DPI scaling: `WindowSDL` now clamps windowed-mode dimensions to the display's usable bounds while preserving the 16:9 aspect ratio and centering the window.

## Included files
- `rockband1.exe`
- `rb1-input.dll`, `rexgpu-xenos.dll`, `rexruntime.dll`
- `amd_fidelityfx_vk.dll`, `nvngx_dlss.dll`
- `RockBandLauncher.exe` + runtime files
- `recomplauncher.json`, `LICENSE`, `THIRD_PARTY_NOTICES.md`

## Notes
- Requires .NET 10 runtime installed (launcher is framework-dependent).
- Internal resolution scaling (`native_x_renderer_resolution_scale`) applies to the **Vulkan - NativeXRenderer (Recommended)** backend.

---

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