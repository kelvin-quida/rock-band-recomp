# Architecture

Rock Band Recomp uses **static binary recompilation** via the ReXGlue SDK (`0.10.0`) to run *Rock Band (USA, Xbox 360)* natively on Windows x64.

## High-Level Layers

1. **Recompiled Guest Code (`generated/default/`)**
   - Produced by `rexglue.exe codegen` from the game's `default.xex`.
   - Translates PowerPC (Xenon, big-endian) instructions into C++23 functions (`rockband1_recomp.*.cpp`), a function registration table (`rockband1_register.cpp`), and initialization metadata (`rockband1_init.h` / `.cpp`).
   - Guest memory is mapped into a dedicated virtual address arena (`0x82000000`–`0x82A40000` for the PE image).

2. **ReXGlue Runtime & Graphics (`rexruntime.dll`, `rexgpu-xenos.dll`)**
   - Provides HLE implementations of Xbox 360 Kernel (`XboxKrnl`) and XAM services, memory management, threading, filesystem mapping (`game_data_root`), and audio output.
   - Translates Xbox 360 ATI Xenos GPU commands and shaders to **Direct3D 12** (`xenos` plugin), with graphics pacing and non-blocking pipeline changes carried in the `kelvin-quida/rexglue-sdk` fork (`rockband-recomp` branch).

3. **Native Application & Compatibility Shims (`src/`)**
   - `src/main.cpp` & `src/rockband1_app.h`: Entry point (`REX_DEFINE_APP`), path/config resolution (`rockband1.toml`), window title, and diagnostic `--dump_image` hook.
   - `src/math_compat.cpp`: Provides `roundevenf` for Clang SIMD lowering on Windows UCRT.
   - `src/guitar_input.cpp`, `src/input_lock.cpp`, `src/input_instrument.h`: Serializes concurrent XAM input calls across guest threads and overrides `XamInputGetCapabilities` so player 1 is exposed as a Guitar (`XINPUT_DEVSUBTYPE_GUITAR`) or Drum Kit (`XINPUT_DEVSUBTYPE_DRUM_KIT`) instead of a standard gamepad (which *Rock Band 1* treats as Vocals/Microphone).
   - `src/physical_input.cpp` & `src/controller_bridge.*` (`rb1-input.dll`): Optional SDL3-backed physical controller bridge.
