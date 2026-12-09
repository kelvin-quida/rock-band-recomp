# Static Recompilation Pipeline

This document describes the workflow used to turn the Xbox 360 `default.xex` of *Rock Band (USA)* into a native Windows executable.

## 1. Disc Extraction (Local Only)
- Extract the Xbox 360 ISO using `extract-xiso`:
  ```powershell
  extract-xiso.exe -d <extracted_dir> -x "Rock Band (USA).iso"
  ```
- Keep `default.xex` alongside `charnames.zbm`, `gen/` (`main.hdr` and `.ark` archives), and `videos/`.

## 2. SDK and Renderer (git submodules)
- ReXGlue SDK (`thirdparty/rexglue-sdk`) and NativeXRenderer (`native_x_renderer`) are tracked as submodules of the `kelvin-quida` forks (branch `rockband-recomp`), which already contain all Rock Band changes (no patch step).
- Compiled with `clang++` and Ninja in Release mode (`x86-64-v2`) as part of the main CMake build.

## 3. Static Code Generation (`rexglue.exe codegen`)
- Reads `rockband1_manifest.toml`, `config/codegen.toml`, and `config/pointers.toml`.
- Phases: `Register` → `Scan` → `Discover` → `GapFill` → `Merge` → `Validate` → `Write`.
- Outputs C++23 sources into `generated/default/` (229 files for `default.xex`).

## 4. Indirect Call & Function Discovery (`tools/`)
Static analysis cannot automatically see every target of PowerPC indirect calls (`bctr` / `bctrl` via C++ vtables or function pointers):
1. Dump the decrypted/decompressed PE image from guest memory using `--dump_image`:
   ```powershell
   .\rockband1.exe --headless --game_data_root="<extracted_dir>" --dump_image="rb1_image.bin"
   ```
2. Scan `.rdata` / `.data` and `lis`+`addi` pairs for candidate function entries:
   ```powershell
   python tools\find_code_pointers.py rb1_image.bin 0x82000000 generated\default candidates.toml
   ```
3. Filter candidates against the PE `.pdata` table so addresses inside existing functions are excluded:
   ```powershell
   python tools\pdata_lookup.py rb1_image.bin 0x82000000 <addresses...>
   ```
4. Add verified `not covered by .pdata` function starts to `config/pointers.toml` and rebuild.

## 5. Native Compilation & Linking
- CMake configures the project with `clang-cl` targeting `x86_64-pc-windows-msvc` and links against `rexglue` (`rexruntime.dll`, `rexgpu-xenos.dll`) and `rb1-input.dll` (SDL3).
- Output binary: `build/rockband1.exe`.
