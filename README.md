# Rock Band Recomp

<p align="center">
  <strong>A native Windows x64 static recompilation project for <em>Rock Band</em> (Xbox 360).</strong>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Platform-Windows%20x64-blue" alt="Platform: Windows x64" />
  <img src="https://img.shields.io/badge/Language-C%2B%2B23%20%7C%20.NET%2010-blue" alt="Language: C++23 | .NET 10" />
  <img src="https://img.shields.io/badge/SDK-ReXGlue%200.10.0-informational" alt="SDK: ReXGlue 0.10.0" />
  <img src="https://img.shields.io/badge/Release-v0.8.0-red" alt="Release: v0.8.0" />
  <img src="https://img.shields.io/badge/Status-Experimental-orange" alt="Status: Experimental" />
  <img src="https://img.shields.io/badge/License-BSD--3--Clause-green" alt="License: BSD-3-Clause" />
</p>

---

## About

**Rock Band Recomp** is a community-driven project that brings the original Xbox 360 release of *Rock Band (USA)* (`Title ID: 45410829`) natively to Windows x64 through **static binary recompilation**.

Instead of dynamic emulation, the project uses the **ReXGlue SDK** to translate PowerPC (Xenon) instructions from `default.xex` into native C++23 code, paired with **NativeXRenderer** (native Vulkan rendering via DiligentCore, recommended) and a Direct3D 12 (`rexgpu-xenos`) fallback, SDL3-backed controller/keyboard instrument input, on-the-fly DLC and encrypted `.mogg` audio compatibility, recomp-level cheats, and a dedicated Windows launcher (`RockBandLauncher.exe`).

> [!NOTE]
> This repository contains **only** recompilation configuration, build scripts, launcher source, and native compatibility code. No original game executables, disc assets, audio, or copyrighted Harmonix/MTV Games/EA/Microsoft files are included.

---

## Key Features

- **Graphics & High Frame Rate (60–240 FPS):**
  - **Vulkan (`NativeXRenderer`)** recommended backend with **Direct3D 12 (`rexgpu-xenos`)** fallback.
  - Internal render resolution presets from **720p (`1.0x`)** up to **4K (`3.0x`)**, plus monitor-clamped 16:9 windowed mode and fullscreen support.
  - Frame rate presets (**60**, **120**, **144**, **165**, and **240 FPS**, plus custom `video_mode_refresh_rate` values in `rockband1.toml`) with automatic multi-threaded Vulkan command recording and high-precision vblank timing above 60 FPS.
  - **V-Sync (Display Sync)** toggle supporting VRR/FreeSync/G-Sync (`vsync` / `mailbox`) or `immediate` mode for lowest latency.
  - Startup shader/pipeline synchronization and Milo clear-color hooks to prevent startup blue flashes, plus CPU-friendly GPU fence polling (`gpu_wait_yield`).
- **Instruments & Controls (`rb1-input.dll` + XInput Hooks):**
  - Player 1 XInput device subtype emulation for **Guitar** and **Drums** (`XamInputGetCapabilities`).
  - Live **Controls** tab in `RockBandLauncher.exe` powered by SDL3 (`rb1-input.dll`) with hot-plugged device detection, real controller button/trigger/stick labels (Xbox, PlayStation, Nintendo), analog whammy support, dual-slot keyboard bindings, menu navigation bindings, and **Auto-strum** (`TapStrum`) for both keyboard and physical controllers.
- **DLC & Song Packs (`RockBandLauncher` + Runtime I/O Hooks):**
  - **DLCs** tab to recursively scan folders or add individual Xbox 360 STFS packages (`CON`, `LIVE`, `PIRS`) for Title ID `45410829` via `content_packages.txt` without copying files.
  - On-the-fly **RB2+ DLC compatibility & MOGG decryption**: patches newer `songs.dta` metadata in memory (`format 3/4`, `version 2/3/4`, `(fake {== $SONG_VERSION 0})`) and decrypts encrypted `.mogg` streams (`v12`–`v16`, including `HMXA` headers) using Windows BCrypt AES-128-ECB.
- **Cheats & Quality-of-Life Hooks:**
  - **Cheats** tab in `RockBandLauncher.exe` (saving remains enabled): **Unlock all songs (Quickplay)**, **Unlock all venues (Tour)**, **Unlock all outfits (Rock Shop)**, **No Fail mode**, **Autoplay (Bot)**, **Breakneck speed** (`1.0x`–`2.0x`), **Unlimited Overdrive**, and **Performance mode (Hide track & HUD)**.
  - Optional **Skip intro movie** (`skip_intro` for `rb_cinematic.bik`), optional achievement popups, and developer hotkeys toggle.
- **Launcher & Recomp Launcher Support:**
  - Dark-themed **.NET 10 WinForms** launcher (**Play**, **Controls**, **DLCs**, **Cheats**, **Trophies**, **Settings**) plus a [`recomplauncher.json`](recomplauncher.json) manifest for [Recomp Launcher](https://recomplauncher.com/).
  - The **Trophies** tab shows your unlocked achievements, completion percentage, and gamerscore. Select **Load Trophies** to read the list from your extracted game files before playing.

See [RELEASE_NOTES.md](RELEASE_NOTES.md) for the full changelog.

---

## Technology Stack

- **Recompiler & Runtime:** Fork [kelvin-quida/rexglue-sdk](https://github.com/kelvin-quida/rexglue-sdk) of [ElGuslml/rexglue-sdk](https://github.com/ElGuslml/rexglue-sdk) (branch `rockband-recomp`, submodule in `thirdparty/rexglue-sdk`)
- **Native Renderer (Recommended):** Fork [kelvin-quida/NativeXRenderer](https://github.com/kelvin-quida/NativeXRenderer) of [ElGuslml/NativeXRenderer](https://github.com/ElGuslml/NativeXRenderer) (branch `rockband-recomp`, Vulkan via DiligentCore, submodule in `native_x_renderer`)
- **Languages:** C++23 (`clang-cl` / LLVM targeting `x86_64-pc-windows-msvc`) & C# / WinForms (`.NET 10`)
- **Build System:** CMake (≥ 3.25) + Ninja
- **Graphics & Audio:** Vulkan (`NativeXRenderer`, recommended) / Direct3D 12 (`rexgpu-xenos`, fallback) & Windows audio / XAudio2 via ReXGlue
- **Input & Crypto:** SDL3 (via `rb1-input.dll`), XInput subtype hooks, and Windows BCrypt (AES-128-ECB for encrypted `.mogg` streams)
- **Launchers:** Standalone WinForms launcher (`launcher-src/`) and [Recomp Launcher](https://recomplauncher.com/) manifest (`recomplauncher.json`)

---

## Requirements

- **OS:** 64-bit Windows 10 or 11 with a Vulkan 1.3+ / Direct3D 12-capable GPU
- **Runtime (to run prebuilt releases):**
  - **.NET 10 Desktop Runtime** (for `RockBandLauncher.exe`, which is framework-dependent)
- **Build Toolchain (to compile from source):**
  - Git on `PATH`
  - Visual Studio 2022 (or Build Tools) with **Desktop development with C++** and Windows SDK
  - **LLVM / Clang** (`clang`, `clang++`, `clang-cl`)
  - **Vulkan SDK** (1.4+, with `VULKAN_SDK` environment variable set)
  - **CMake** (≥ 3.25) and **Ninja**
  - **Python 3.10+** (for indirect-pointer discovery scripts in `tools/`)
  - **.NET 10 SDK** (to build `RockBandLauncher.exe` via `Build-Launcher.ps1`)
- **Game Files:** Your own legally obtained, extracted Xbox 360 copy of *Rock Band (USA)*:
  - `Title ID`: `45410829`
  - `Media ID`: `7EC7245F`
  - `default.xex` SHA-256: `AD2D512CBF004CD739533CB93F3FE49DEA3B1F108AA34716EE64D51200F5A02D`

---

## Building

1. **Clone with submodules (or initialize `thirdparty/rexglue-sdk` and `native_x_renderer`):**
   ```powershell
   git submodule update --init --recursive
   ```

2. **Point the manifest to your extracted game files:**
   Edit [`rockband1_manifest.toml`](rockband1_manifest.toml) so `game_root` and `file_path` point to your extracted *Rock Band* directory and `default.xex` (use forward slashes).

3. **Configure and build with CMake + Ninja + `clang-cl`:**
   Initialize the Visual Studio x64 environment ([`scripts/DevTools.ps1`](scripts/DevTools.ps1)), ensure `VULKAN_SDK` is set, and build into `build-nxr`:
   ```powershell
   . .\scripts\DevTools.ps1
   $tools = Get-TbrbDevTools
   & $tools.CMake -S . -B build-nxr -G Ninja "-DCMAKE_MAKE_PROGRAM=$($tools.Ninja)" "-DCMAKE_CXX_COMPILER=$($tools.ClangCl)" -DCMAKE_CXX_COMPILER_TARGET=x86_64-pc-windows-msvc -DCMAKE_BUILD_TYPE=Release
   & $tools.CMake --build build-nxr --parallel 4
   Copy-Item .\rockband1.toml .\build-nxr\rockband1.toml -Force
   ```

4. **Build the standalone launcher:**
   ```powershell
   .\Build-Launcher.ps1
   ```
   This publishes `RockBandLauncher.exe` into `build-nxr/`.

5. **Run:**
   - Via **`build-nxr\RockBandLauncher.exe`** (recommended), or
   - Directly from `build-nxr`:
     ```powershell
     cd build-nxr
     .\rockband1.exe --game_data_root="C:/path/to/Rock Band (USA)/extracted"
     ```
   To switch renderer from the CLI or `rockband1.toml`:
   - **Vulkan (Recommended):** `native_x_renderer = true` (default)
   - **Direct3D 12 (Fallback):** `native_x_renderer = false` (or `--native_x_renderer=false`)

6. **(Optional) Package a portable release:**
   ```powershell
   .\Package-Release.ps1 -Version 0.8.0
   ```
   Outputs a portable archive in `dist/` without overwriting user `rockband1.toml` or save data.

---

## Contributing

Contributions, indirect-call discoveries (`config/pointers.toml`), bug reports, and compatibility fixes are welcome! Please read [CONTRIBUTING.md](CONTRIBUTING.md) and [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) before opening an issue or pull request.

---

## Legal Disclaimer

This is an independent, non-commercial reverse-engineering and preservation project.
*Rock Band* is a trademark of Harmonix Music Systems, Inc. Xbox 360 is a trademark of Microsoft Corporation.
This project is not affiliated with, endorsed by, or sponsored by Harmonix, MTV Games, Electronic Arts, or Microsoft.
No copyrighted game binaries, music, charts, textures, or assets are distributed in this repository. Users must supply their own legally obtained game files.

## License & Third-Party Notices

Original contributions in this repository are licensed under the **BSD 3-Clause License** — see [LICENSE](LICENSE).
Third-party open-source components (including **ReXGlue SDK** under BSD 3-Clause, **SDL3** under zlib, and reference tooling under BSD 3-Clause) and adapted compatibility files retain their original notices. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) and [licenses/](licenses/) for details.
