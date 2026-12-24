# Windows crash diagnostics

Enabled by default. Set `crash_diagnostics = false` in `rockband1.toml` to disable collection on the next launch. No network upload is performed.

Look for the most recently modified `logs/rb1-diag-NN.log`. The ten slots are reused oldest first. The first line gives local start time, PID, PE timestamp, and requested renderer settings. Times in the report are milliseconds since diagnostics started after image loading. Match them with the regular `rockband1_NNN.log` by time and frame number. That log also contains texture loads, live resources, releases and renderer memory breakdowns.

- Every five seconds for up to 24 hours, a below-normal priority thread samples process memory, available RAM, commit headroom, handles and per-adapter DXGI local memory usage and budgets. Adapter numbers are local to this report. Do not add budgets together.
- Asset entries record recent successful opens by basename only. They may include previews and preloads. They do not establish which song or scene was playing. The last eight opens are retained in memory. Events can be skipped during contention.
- The first eight failed CRT allocations report requested bytes when the CRT has no existing new handler. Successful allocations are not intercepted. A failed request can be handled by the caller.
- For unhandled exceptions, look for `CRASH`, the thread ID, the last 32 frame events on that thread, and x64 module offsets. A Present without a matching Presented indicates the call had not returned. The Windows exception chain is preserved. Forced termination, fail-fast, exhausted stack or damaged process state can prevent a report. Keep Windows dumps when available.
- Keep the matching EXE and PDB. Decode an offset with `llvm-symbolizer --obj=rockband1.exe --relative-address 0xOFFSET` from their directory. Use the original build.

## Standalone smoke test

In a Visual Studio x64 developer shell with clang-cl, run `tests/diagnostics_smoke.ps1` from PowerShell. The test requests an impossible allocation in its own process. An outer test filter exits after the report. The benchmark covers only the four event calls per iteration.
