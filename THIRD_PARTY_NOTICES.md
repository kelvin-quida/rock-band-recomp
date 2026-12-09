# Third-Party Notices

This repository contains configuration, build scripts, and native compatibility code for statically recompiling **Rock Band (USA, Xbox 360)** to Windows x64. Third-party components retain their original licenses and notices:

- **ReXGlue SDK** (`bd833a2ab69d305f99ddf57418fc38ffec8af93d`): Licensed under the **BSD 3-Clause License** (includes attribution to the Xenia project). See [licenses/ReXGlue-LICENSE.txt](licenses/ReXGlue-LICENSE.txt). The SDK is fetched separately by `Build-Sdk.ps1`.
- **SDL3**: Licensed under the **zlib License**, linked via the ReXGlue SDK dependency build for the controller input bridge. See [licenses/SDL3-LICENSE.txt](licenses/SDL3-LICENSE.txt).
- **FIFA World Cup 2014 Recompiled Reference** (`tools/find_code_pointers.py`, `tools/pdata_lookup.py`, and graphics-patch references): Licensed under the **BSD 3-Clause License**. See [tools/FIFA-reference-LICENSE.txt](tools/FIFA-reference-LICENSE.txt).
- **Reference Rock Band Ports** (`greendayrockband-recomp` and `thebeatlesrockband-pcport` by `mercurialw0rld`): Build/SDK scaffolding (`Build-Sdk.ps1`, `scripts/DevTools.ps1`, `sdk-patches/`, `cmake/ReXGlue.cmake`) and instrument input compatibility code (`src/guitar_input.cpp`, `src/input_lock.cpp`, `src/physical_input.cpp`, `src/controller_bridge.*`, `src/math_compat.cpp`) are adapted from these reference projects. No blanket license is asserted over those adapted files beyond their upstream notices.

- **Forks used as submodules:** `kelvin-quida/rexglue-sdk` (from `ElGuslml/rexglue-sdk`) and `kelvin-quida/NativeXRenderer` (from `ElGuslml/NativeXRenderer`), branch `rockband-recomp`. Upstream licenses and notices are retained.
