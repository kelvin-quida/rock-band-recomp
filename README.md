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

Instead of traditional dynamic emulation, the project uses the **ReXGlue SDK** to translate PowerPC (Xenon) instructions from the original `default.xex` into native C++23 code, paired with a Windows compatibility layer for Direct3D 12 rendering, audio, and instrument input.

> [!NOTE]
> This repository contains **only** recompilation configuration, build scripts, and native compatibility code. No original game executables, disc assets, audio, or copyrighted Harmonix/Microsoft files are included.

---

## Project Goals

- [x] Establish the static recompilation pipeline with ReXGlue SDK (`0.10.0`)
- [x] Generate and compile native C++23 code from `default.xex`
- [x] Boot into the game with Direct3D 12 and audio output initialized
- [x] Implement player-one Guitar/Drum XInput subtype emulation (`XamInputGetCapabilities`)
- [ ] Validate full song gameplay, scoring, and audio/video synchronization
- [ ] Validate physical Guitar and Drum controller mappings
- [ ] Investigate offline/stubbed Xbox Live & DLC (`.con`/`.live`) support

---

## Technology Stack

- **Recompiler & Runtime:** [ReXGlue SDK](https://github.com/rexglue/rexglue-sdk) (pinned at `bd833a2ab69d305f99ddf57418fc38ffec8af93d` with graphics pacing patches)
- **Language:** C++23 (`clang-cl` / LLVM targeting `x86_64-pc-windows-msvc`)
- **Build System:** CMake (≥ 3.25) + Ninja
- **Graphics & Audio:** Direct3D 12 (`rexgpu-xenos`) & Windows audio / XAudio2 via ReXGlue
- **Input:** SDL3 (via `rb1-input.dll`) + XInput subtype hooks

---

## Requirements

- **OS:** 64-bit Windows 10 or 11 with a Direct3D 12-capable GPU
- **Toolchain:**
  - Git on `PATH`
  - Visual Studio 2022 (or Build Tools) with **Desktop development with C++** and Windows SDK
  - **LLVM / Clang** (`clang`, `clang++`, `clang-cl`)
  - **CMake** (≥ 3.25) and **Ninja**
  - **Python 3.10+** (for pointer-discovery scripts in `tools/`)
- **Game Files:** Your own legally obtained, extracted Xbox 360 copy of *Rock Band (USA)*:
  - `Title ID`: `45410829`
  - `Media ID`: `7EC7245F`
  - `default.xex` SHA-256: `AD2D512CBF004CD739533CB93F3FE49DEA3B1F108AA34716EE64D51200F5A02D`

---

## Building

1. **Build the patched ReXGlue SDK:**
   ```powershell
   .\Build-Sdk.ps1 -Jobs 4
   ```
   This clones `rexglue-sdk` into `external/rexglue-sdk`, applies the patches in `sdk-patches/`, initializes required submodules, and installs the SDK to `external/rexglue-sdk/out/install/tbrb`.

2. **Point the manifest to your extracted game files:**
   Edit `rockband1_manifest.toml` and `rockband1.toml` so `game_root` / `game_data_root` and `file_path` point to your extracted *Rock Band* directory and `default.xex` (use forward slashes).

3. **Generate C++ code and compile:**
   ```powershell
   .\external\rexglue-sdk\out\install\tbrb\bin\rexglue.exe codegen .\rockband1_manifest.toml
   ```
   Then configure and build with CMake + Ninja + `clang-cl` (using `scripts/DevTools.ps1` to initialize the Visual Studio x64 environment):
   ```powershell
   . .\scripts\DevTools.ps1
   $tools = Get-TbrbDevTools
   $sdk = "$PWD\external\rexglue-sdk\out\install\tbrb"
   & $tools.CMake -S . -B build -G Ninja "-DCMAKE_MAKE_PROGRAM=$($tools.Ninja)" "-DCMAKE_CXX_COMPILER=$($tools.ClangCl)" -DCMAKE_CXX_COMPILER_TARGET=x86_64-pc-windows-msvc -DCMAKE_BUILD_TYPE=Release "-Drexglue_DIR=$sdk/lib/cmake/rexglue"
   & $tools.CMake --build build --parallel 4
   Copy-Item .\rockband1.toml .\build\rockband1.toml -Force
   ```

4. **Run:**
   ```powershell
   cd build
   .\rockband1.exe --game_data_root="C:/path/to/Rock Band (USA)/extracted"
   ```

---

## Compatibility Status

| Feature | Status | Notes |
| --- | --- | --- |
| Game initialization & D3D12 | **Working** | Boots with `xenos` D3D12 plugin and shader cache |
| Main menu | **Working** | Menus load; indirect calls mapped in `config/pointers.toml` |
| Guitar / Keyboard input | **In progress** | `XamInputGetCapabilities` spoofed as Guitar; testing in-game |
| Drum controller | **Not tested** | Supported via `input_instrument = "drums"` in `rockband1.toml` |
| Gameplay & A/V sync | **Not tested** | Pending full song playthrough validation |
| Microphone / Vocals | **Not tested** | — |
| DLC (`.con` / `.live`) | **Not tested** | Planned for future investigation |

---

## Project Structure

```text
├── config/               # ReXGlue codegen and indirect-pointer configuration
├── docs/                 # Architecture and pipeline documentation
├── licenses/             # Upstream third-party license notices
├── scripts/              # Windows toolchain discovery (DevTools.ps1)
├── sdk-patches/          # Graphics pacing patches for ReXGlue SDK
├── src/                  # Native C++ entry point, app hooks, and input/math shims
├── tools/                # Python scripts for PE .pdata & indirect pointer discovery
├── Build-Sdk.ps1         # Fetches, patches, and builds ReXGlue SDK
├── CMakeLists.txt        # Native build definition
├── rockband1_manifest.toml
└── rockband1.toml        # Runtime configuration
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

Original contributions in this repository are licensed under the **BSD 3-Clause License** — see [LICENSE](LICENSE).
Third-party open-source components (including **ReXGlue SDK** under BSD 3-Clause, **SDL3** under zlib, and reference tooling under BSD 3-Clause) and adapted compatibility files retain their original notices. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) and [licenses/](licenses/) for details.
