# Rock Band Recomp

<p align="center">
  <strong>An experimental native Windows x64 static recompilation project for Rock Band (Xbox 360).</strong>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Platform-Windows%20x64-blue" alt="Platform: Windows x64" />
  <img src="https://img.shields.io/badge/Language-C%2B%2B23-blue" alt="Language: C++23" />
  <img src="https://img.shields.io/badge/SDK-ReXGlue%200.10.0-informational" alt="SDK: ReXGlue 0.10.0" />
  <img src="https://img.shields.io/badge/Status-Experimental-orange" alt="Status: Experimental" />
  <img src="https://img.shields.io/badge/License-BSD--3--Clause-green" alt="License: BSD-3-Clause" />
</p>

---

## About

**Rock Band Recomp** is an experimental, community-driven project aimed at bringing the original Xbox 360 release of *Rock Band* (`Title ID: 45410829`) to Windows x64 via **static recompilation**.

Instead of traditional dynamic emulation, the project uses the **ReXGlue SDK** to translate PowerPC (Xenon) instructions from the original `default.xex` into native C++23 code, paired with **NativeXRenderer** (native Vulkan rendering via DiligentCore, recommended) and a Direct3D 12 (`rexgpu-xenos`) fallback, plus Windows audio and instrument input shims.

> [!NOTE]
> This repository contains **only** recompilation configuration, build scripts, and native compatibility code. No original game executables, disc assets, audio, or copyrighted Harmonix/Microsoft files are included.

---

## Project Goals

- [x] Establish the static recompilation pipeline with ReXGlue SDK (`0.10.0`)
- [x] Generate and compile native C++23 code from `default.xex`
- [x] Boot into the game with Direct3D 12 (`xenos`) and audio output initialized
- [x] Integrate **NativeXRenderer** (Vulkan via DiligentCore) for native 60 FPS rendering with `TextureLock` readback
- [x] Implement player-one Guitar/Drum XInput subtype emulation (`XamInputGetCapabilities`)
- [x] Provide renderer switching (**Vulkan â€” Recommended** / **Direct3D 12**) in `RockBandLauncher` and `recomplauncher.json`
- [ ] Validate full song gameplay, scoring, and audio/video synchronization
- [ ] Validate physical Guitar and Drum controller mappings
- [ ] Investigate offline/stubbed Xbox Live & DLC (`.con`/`.live`) support

---

## Technology Stack

- **Recompiler & Runtime:** fork [kelvin-quida/rexglue-sdk](https://github.com/kelvin-quida/rexglue-sdk) of [ElGuslml/rexglue-sdk](https://github.com/ElGuslml/rexglue-sdk) (branch `rockband-recomp`, submodule in `thirdparty/rexglue-sdk`)
- **Native Renderer (Recommended):** fork [kelvin-quida/NativeXRenderer](https://github.com/kelvin-quida/NativeXRenderer) of [ElGuslml/NativeXRenderer](https://github.com/ElGuslml/NativeXRenderer) (branch `rockband-recomp`, Vulkan via DiligentCore, submodule in `native_x_renderer`)
- **Language:** C++23 (`clang-cl` / LLVM targeting `x86_64-pc-windows-msvc`)
- **Build System:** CMake (â‰¥ 3.25) + Ninja
- **Graphics & Audio:** Vulkan (`NativeXRenderer`, recommended) / Direct3D 12 (`rexgpu-xenos`, fallback) & Windows audio / XAudio2 via ReXGlue
- **Input:** SDL3 (via `rb1-input.dll`) + XInput subtype hooks
- **Launchers:** Standalone WinForms launcher (`launcher-src/`) and [Recomp Launcher](https://recomplauncher.com/) manifest (`recomplauncher.json`)

---

## Requirements

- **OS:** 64-bit Windows 10 or 11 with a Vulkan 1.3+ / Direct3D 12-capable GPU
- **Toolchain:**
  - Git on `PATH`
  - Visual Studio 2022 (or Build Tools) with **Desktop development with C++** and Windows SDK
  - **LLVM / Clang** (`clang`, `clang++`, `clang-cl`)
  - **Vulkan SDK** (1.4+, with `VULKAN_SDK` environment variable set)
  - **CMake** (â‰¥ 3.25) and **Ninja**
  - **Python 3.10+** (for pointer-discovery scripts in `tools/`)
  - **.NET 10 SDK** (optional, to build `RockBandLauncher.exe`)
- **Game Files:** Your own legally obtained, extracted Xbox 360 copy of *Rock Band (USA)*:
  - `Title ID`: `45410829`
  - `Media ID`: `7EC7245F`
  - `default.xex` SHA-256: `AD2D512CBF004CD739533CB93F3FE49DEA3B1F108AA34716EE64D51200F5A02D`

---

## Building

1. **Initialize submodules (`thirdparty/rexglue-sdk` and `native_x_renderer`):**
   ```powershell
   git submodule update --init --recursive
   ```

2. **Point the manifest to your extracted game files:**
   Edit `rockband1_manifest.toml` so `game_root` and `file_path` point to your extracted *Rock Band* directory and `default.xex` (use forward slashes).

3. **Configure and build with CMake + Ninja + `clang-cl`:**
   Initialize the Visual Studio x64 environment (`scripts/DevTools.ps1`), ensure `VULKAN_SDK` is set, and build into `build-nxr`:
   ```powershell
   . .\scripts\DevTools.ps1
   $tools = Get-TbrbDevTools
   & $tools.CMake -S . -B build-nxr -G Ninja "-DCMAKE_MAKE_PROGRAM=$($tools.Ninja)" "-DCMAKE_CXX_COMPILER=$($tools.ClangCl)" -DCMAKE_CXX_COMPILER_TARGET=x86_64-pc-windows-msvc -DCMAKE_BUILD_TYPE=Release
   & $tools.CMake --build build-nxr --parallel 4
   Copy-Item .\rockband1.toml .\build-nxr\rockband1.toml -Force
   ```

4. **(Optional) Build the standalone launcher:**
   ```powershell
   .\Build-Launcher.ps1
   ```
   This publishes `RockBandLauncher.exe` into `build-nxr/`, allowing you to choose your game folder, instrument, resolution, and renderer (**Vulkan - NativeXRenderer (Recommended)** or **Direct3D 12 - Xenos**).

5. **Run:**
   - Via **RockBandLauncher.exe** (recommended), or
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
   .\Package-Release.ps1 -Version 0.2.0
   ```

---

## Compatibility Status

| Feature | Status | Notes |
| --- | --- | --- |
| Vulkan rendering (`NativeXRenderer`) | **Working** | Recommended backend; runs at locked 60 FPS with `TextureLock` readback |
| Direct3D 12 fallback (`xenos`) | **Working** | Available via launcher toggle or `--native_x_renderer=false` |
| Main menu | **Working** | Menus load; indirect calls mapped in `config/pointers.toml` |
| Guitar / Keyboard input | **In progress** | `XamInputGetCapabilities` spoofed as Guitar; testing in-game |
| Drum controller | **Not tested** | Supported via `input_instrument = "drums"` in `rockband1.toml` |
| Gameplay & A/V sync | **Not tested** | Pending full song playthrough validation |
| Microphone / Vocals | **Not tested** | â€” |
| DLC (`.con` / `.live`) | **Not tested** | Planned for future investigation |

---

## Project Structure

```text
â”œâ”€â”€ config/               # ReXGlue codegen and indirect-pointer configuration
â”œâ”€â”€ docs/                 # Architecture and pipeline documentation
â”œâ”€â”€ launcher-src/         # Standalone Windows launcher (.NET WinForms)
â”œâ”€â”€ licenses/             # Upstream third-party license notices
â”œâ”€â”€ native_x_renderer/    # NativeXRenderer (Vulkan via DiligentCore)
â”œâ”€â”€ scripts/              # Windows toolchain discovery (DevTools.ps1)
â”œâ”€â”€ sdk-patches/          # Graphics pacing patches for ReXGlue SDK
â”œâ”€â”€ src/                  # Native C++ entry point, app hooks, NativeXRenderer profile, input/math shims
â”œâ”€â”€ thirdparty/           # ReXGlue SDK (kelvin-quida fork)
â”œâ”€â”€ tools/                # Python scripts for PE .pdata & indirect pointer discovery
â”œâ”€â”€ Build-Launcher.ps1    # Builds RockBandLauncher.exe
â”œâ”€â”€ Build-Sdk.ps1         # Legacy standalone SDK patch/build helper
â”œâ”€â”€ CMakeLists.txt        # Native build definition
â”œâ”€â”€ Package-Release.ps1   # Packages portable release ZIP for Recomp Launcher
â”œâ”€â”€ recomplauncher.json   # Recomp Launcher manifest
â”œâ”€â”€ rockband1_manifest.toml
â””â”€â”€ rockband1.toml        # Runtime configuration
```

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

Original contributions in this repository are licensed under the **BSD 3-Clause License** â€” see [LICENSE](LICENSE).
Third-party open-source components (including **ReXGlue SDK** under BSD 3-Clause, **SDL3** under zlib, and reference tooling under BSD 3-Clause) and adapted compatibility files retain their original notices. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) and [licenses/](licenses/) for details.

