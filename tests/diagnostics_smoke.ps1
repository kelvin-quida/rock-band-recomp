$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$work = Join-Path $root ("build-diag-test/" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $work | Out-Null
Push-Location $work
try {
    & clang-cl /nologo /std:c++latest /EHsc /O2 /MD /Z7 "$root/tests/diagnostics_smoke.cpp" "$root/src/diagnostics.cpp" /link dxgi.lib psapi.lib /debug
    if ($LASTEXITCODE) { throw 'Smoke test compilation failed' }
    & .\diagnostics_smoke.exe
    if ($LASTEXITCODE) { throw 'Unexpected test exit' }
    $report = Get-Content logs/rb1-diag-00.log
    foreach ($pattern in '^sample .*frames=1000000', 'allocation_failed .*bytes=1152921504606846976',
        '^CRASH .*failed_allocations=1', '^last_audio_open .*name=test.mogg',
        '^thread_op=Present arg=0x000004d2', '^#\d+ diagnostics_smoke.exe') {
        if (!($report -match $pattern)) { throw "Missing report entry $pattern" }
    }
    if (($report -match '^thread_op=').Count -ne 32) { throw 'Unexpected event count' }
    if ($report -match 'folder') { throw 'Path leaked in report' }
    Write-Output "Passed. Report in $work/logs"
} finally {
    Pop-Location
}
