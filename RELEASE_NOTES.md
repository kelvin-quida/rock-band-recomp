# Rock Band Recomp v0.8.0

- The launcher's **Trophies** tab shows unlocked achievements, completion percentage, and gamerscore. Select your game folder and choose **Load Trophies** to load the achievement list.
- Audio workers now synchronize across batches with a per-round barrier to prevent a worker from missing the next round after a thread is preempted.
- Windows crash diagnostics record memory and GPU usage, recent asset names, and frame events in local logs. Set `crash_diagnostics = false` in `rockband1.toml` to disable them. See [the diagnostics guide](docs/diagnostics.md) for help reading a report.
- NativeXRenderer limits the size of queued register records when a frame generates a large number of register writes.

Download **RockBandRecomp-0.8.0-Windows-x64.zip** and open `README.md` in the extracted folder.

---

# Rock Band Recomp v0.7.1

- Added a guitar-pick icon to `RockBandLauncher.exe` and `rockband1.exe` in Windows File Explorer.
- Added a **How to run** guide as `README.md` in the portable Windows release ZIP.

Download **RockBandRecomp-0.7.1-Windows-x64.zip** from the release assets.

---

# Rock Band Recomp v0.7.0

## High Frame Rate Support (60–240 FPS) & V-Sync Controls
- **Frame Rate Presets in Launcher & Recomp Launcher (`launcher-src/MainForm.cs`, `recomplauncher.json`)**:
  - Added a **Frame Rate** selector under **Settings → Video & Display** (and in `recomplauncher.json`) with presets for **60 FPS (Default)**, **120 FPS**, **144 FPS**, **165 FPS**, and **240 FPS**, while preserving any custom `video_mode_refresh_rate` (`24`–`1000` FPS) set in `rockband1.toml`.
  - Automatically enables multi-threaded Vulkan command recording (`native_x_renderer_record_thread = true`) and high-precision vblank spin timing (`vblank_timer_spin_us = 700`) for frame rates above 60 FPS (or when V-Sync is disabled).
  - Updated the **Play** tab status summary to display the active target frame rate alongside input, renderer, resolution, and display mode.
- **V-Sync (Display Sync) Toggle (`launcher-src/MainForm.cs`, `recomplauncher.json`)**:
  - Added a **V-Sync (Display Sync)** switch supporting VRR/FreeSync/G-Sync (`vblank_follows_display = true`, `vsync` / `mailbox` present modes when enabled; `immediate` present mode when disabled for lowest latency or frame rates above your display's refresh rate).

## Startup Blue Flash Fix (Vulkan / NativeXRenderer)
- **Eliminated Milo Engine Debug Blue Clear Flashes (`src/native_x_renderer_rb1.cpp`)**:
  - Hooked Harmonix Milo engine clear paths (`sub_8246BEA8`, `sub_82531D28`) to replace the dark-blue debug sentinel clear color (`0.0, 0.0, 0.3, 1.0` / `0xFF00004C`) with opaque black so fullscreen draws skipped during async shader/pipeline compilation never flash blue.
- **Synchronous Startup Pipeline Wait (`native_x_renderer/src/renderer.cpp`)**:
  - Updated `NativeXRenderer` (`ExecuteDraw`) to wait for pipelines during the first 10 presented startup frames (`g_frames_presented < 10`) when `native_x_renderer_wait_offscreen_pipelines` is enabled, preventing initial fullscreen draws from being skipped at launch.

## Forked Submodules & Build Simplification
- **Dedicated Fork Submodules (`.gitmodules`, `thirdparty/rexglue-sdk`, `native_x_renderer`)**:
  - Switched `rexglue-sdk` and `NativeXRenderer` to dedicated `kelvin-quida` fork submodules on the `rockband-recomp` branch.
  - Removed legacy `sdk-patches/`, `nxr-patches/`, and `Build-Sdk.ps1` now that all patches live directly in the forks, and updated build documentation (`README.md`, `THIRD_PARTY_NOTICES.md`, `docs/architecture.md`, `docs/pipeline.md`).

## Included files
- `rockband1.exe`
- `rb1-input.dll`, `rexgpu-xenos.dll`, `rexruntime.dll`
- `amd_fidelityfx_vk.dll`, `nvngx_dlss.dll`
- `RockBandLauncher.exe` + runtime files
- `recomplauncher.json`, `LICENSE`, `THIRD_PARTY_NOTICES.md`

## Notes
- Requires .NET 10 runtime installed (launcher is framework-dependent).
- Internal resolution scaling (`native_x_renderer_resolution_scale`) and multi-threaded recording (`native_x_renderer_record_thread`) apply to the **Vulkan - NativeXRenderer (Recommended)** backend.

---

# Rock Band Recomp v0.6.0

## Changes
- **New DLCs Tab in `RockBandLauncher.exe` (`launcher-src/DlcManager.cs`, `launcher-src/MainForm.cs`)**:
  - Scans folders recursively or adds individual Xbox 360 CON/LIVE STFS DLC packages for Rock Band (`Title ID 45410829`).
  - Displays package name, package type, content type (`Marketplace DLC` / `CON`), size, and path with per-pack enable/disable checkboxes, **Enable All** / **Disable All**, and **Remove Selected**.
  - Persists enabled and disabled packages in `content_packages.txt` under the configured `user_data_root`.
- **RB2+ DLC Compatibility & MOGG Decryption (`src/cheats.cpp`)**:
  - Hooks `NtCreateFile`, `NtOpenFile`, `NtReadFile`, `NtReadFileScatter`, and `NtClose` to patch newer `songs.dta` metadata (`format 3/4`, `version 2/3/4`, `(fake {== $SONG_VERSION 0})`) in memory and decrypt encrypted `.mogg` audio streams on the fly using AES-128-ECB (BCrypt).
- **Skip Intro Option (`skip_intro`) (`src/cheats.cpp`, `launcher-src/MainForm.cs`)**:
  - Added `skip_intro` CVAR and a toggle in **Settings → Gameplay & Diagnostics** to skip `rb_cinematic.bik` on startup.
- **Launcher UI & Dark Theme Improvements (`launcher-src/CustomControls.cs`, `launcher-src/ControlsPage.cs`, `launcher-src/Theme.cs`)**:
  - Added custom-drawn `DarkComboBox` and `DarkListView` controls and enabled `DarkMode_Explorer` scrollbars across launcher pages.
  - Improved `ControlsPage` scroll layout and responsive device list sizing.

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

# Rock Band Recomp v0.5.0

## Changes
- **New Cheats Tab in `RockBandLauncher.exe` & Recomp Cheat Hooks (`src/cheats.cpp`)**:
  - **Progression Unlocks** (saving remains enabled, unlike the original title-screen cheat code):
    - **Unlock all songs (Quickplay)** (`cheat_unlock_all_songs`): hooks `SongMgr::IsSongUnlocked` so all songs are playable in Quickplay without disabling game saves.
    - **Unlock all venues (Tour)** (`cheat_unlock_all_venues`): hooks `IsVenueTypeUnlocked` to unlock all venue types across Solo Tour and Band World Tour.
    - **Unlock all outfits (Rock Shop)** (`cheat_unlock_all_outfits`): hooks `TourChar::HasOutfit` to unlock all clothing and accessories in the Rock Shop and Closet.
  - **Gameplay Modifiers**:
    - **No Fail mode** (`cheat_no_fail`): hooks `Player::Lose` so songs cannot be failed when the crowd meter empties.
    - **Autoplay (Bot)** (`cheat_autoplay`): hooks `GemPlayer` and `VocalPlayer` autoplay/poll paths to automatically play all notes.
    - **Breakneck speed** (`cheat_breakneck_speed`): selectable speed multiplier (`1.0x`, `1.25x`, `1.50x`, `1.75x`, `2.0x`) hooking `TrackDir::SyncProperty` (`y_per_second`) for guitar/bass/drums and `SongScrollSpeed` for vocals.
    - **Unlimited Overdrive** (`cheat_unlimited_overdrive`): hooks `Band::SetBandEnergy` to keep Band Energy / Overdrive at 100%.
    - **Performance mode (Hide track & HUD)** (`cheat_performance_mode`): hooks `TrackPanelDir::Draw` to hide the note track and HUD during songs.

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
