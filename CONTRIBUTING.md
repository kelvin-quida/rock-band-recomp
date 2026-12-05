# Contributing to Rock Band Recomp

Thank you for your interest in contributing! Because static recompilation relies on community testing and incremental reverse engineering, every bug report, log, and fix helps.

## Rules for Contributors

1. **Never commit copyrighted game files.**
   Do not commit `default.xex`, `.iso`, `.ark`, `.hdr`, `.zbm`, `.bik`, `.mogg`, or any files inside `generated/`. Check `.gitignore` before staging changes.
2. **Do not commit local machine paths.**
   Keep personal paths out of committed `CMakeLists.txt` or scripts; use `rockband1.toml` / `rockband1_manifest.toml` defaults or CLI overrides.
3. **Report verified behavior only.**
   When updating compatibility tables or submitting fixes, describe only what you directly built and tested.

## Reporting Missing Functions (`Call to invalid or unregistered function`)

If the game exits with a log line such as:
```text
[critical] [core] [FATAL] Call to invalid or unregistered function at guest address 0xXXXXXXXX
```
1. Check `build/rockband1.log` for the exact guest address.
2. Verify with `tools/pdata_lookup.py` whether the address is a standalone function start (not inside an existing `.pdata` function).
3. Add `0xXXXXXXXX = { name = "sub_XXXXXXXX" }` to `config/pointers.toml`, regenerate with `rexglue codegen`, rebuild, and test again.
4. Open an issue or pull request with the verified address and where in the game it was triggered.

## Pull Request Process

1. Fork the repository and create a focused branch (`fix/...` or `feat/...`).
2. Keep changes minimal, well-commented, and consistent with existing C++23 / PowerShell style.
3. Verify that the project builds cleanly with `clang-cl` and Ninja before submitting.
4. Include a clear description of what was changed and how it was tested.
