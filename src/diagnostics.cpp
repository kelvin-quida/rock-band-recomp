#include "diagnostics.h"

#include <dxgi1_4.h>
#include <new.h>
#include <psapi.h>
#include <windows.h>
#include <wrl/client.h>

#include <atomic>
#include <cstdio>
#include <cstring>

namespace rb1::diag {
namespace {
using Microsoft::WRL::ComPtr;
constexpr unsigned history = 32;
struct Event {
  Op op;
  uint32_t arg;
};
struct Trace {
  unsigned next;
  Event events[history];
};
thread_local Trace trace{};
std::atomic<bool> active{};
std::atomic<unsigned> frames{};
std::atomic<unsigned> failures{};
std::atomic_flag reporting{};
HANDLE file = INVALID_HANDLE_VALUE;
LPTOP_LEVEL_EXCEPTION_FILTER previous{};
SRWLOCK assetsLock = SRWLOCK_INIT;
struct Opened {
  const char* kind;
  char name[96];
  ULONGLONG time;
};
Opened recent[8]{}, audio{};
unsigned opened{};
ULONGLONG started{};

// A single append per line, independent of the game's logging locks.
template <class... Args>
void Line(const char* format, Args... args) {
  char buf[768];
  int n = std::snprintf(buf, sizeof buf, format, args...);
  if (n < 0) return;
  if (static_cast<size_t>(n) >= sizeof buf) n = sizeof buf - 1;
  buf[n++] = '\n';
  DWORD written;
  WriteFile(file, buf, n, &written, nullptr);
}

void Memory(const char* reason) {
  PROCESS_MEMORY_COUNTERS_EX p{};
  MEMORYSTATUSEX m{sizeof m};
  DWORD handles{};
  GetProcessHandleCount(GetCurrentProcess(), &handles);
  if (GetProcessMemoryInfo(GetCurrentProcess(),
                           reinterpret_cast<PROCESS_MEMORY_COUNTERS*>(&p),
                           sizeof p) &&
      GlobalMemoryStatusEx(&m)) {
    Line(
        "%s ms=%llu frames=%u private_MiB=%llu working_MiB=%llu "
        "peak_commit_MiB=%llu ram_free_MiB=%llu commit_available_MiB=%llu "
        "commit_limit_MiB=%llu handles=%lu",
        reason, GetTickCount64() - started,
        frames.load(std::memory_order_relaxed), p.PrivateUsage >> 20,
        p.WorkingSetSize >> 20, p.PeakPagefileUsage >> 20, m.ullAvailPhys >> 20,
        m.ullAvailPageFile >> 20, m.ullTotalPageFile >> 20, handles);
  }
}

void Assets(bool crash) {
  static unsigned consumed;
  Opened copy[8], last;
  if (!TryAcquireSRWLockExclusive(&assetsLock)) return;
  unsigned end = opened;
  unsigned count = crash ? end : end - consumed;
  if (count > 8) count = 8;
  for (unsigned i = 0; i < count; i++) copy[i] = recent[(end - count + i) % 8];
  last = audio;
  if (!crash) consumed = end;
  ReleaseSRWLockExclusive(&assetsLock);
  for (unsigned i = 0; i < count; i++)
    Line("open ms=%llu %s=%s", copy[i].time, copy[i].kind, copy[i].name);
  if (crash && last.kind)
    Line("last_audio_open ms=%llu name=%s", last.time, last.name);
}

DWORD WINAPI Monitor(void*) {
  SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_BELOW_NORMAL);
  ComPtr<IDXGIFactory1> factory;
  ComPtr<IDXGIAdapter3> gpu[8];
  unsigned count = 0;
  Memory("start");
  if (SUCCEEDED(CreateDXGIFactory1(IID_PPV_ARGS(&factory)))) {
    for (unsigned i = 0; count < 8; i++) {
      ComPtr<IDXGIAdapter1> adapter;
      if (FAILED(factory->EnumAdapters1(i, &adapter))) break;
      DXGI_ADAPTER_DESC1 desc{};
      if (FAILED(adapter->GetDesc1(&desc)) ||
          (desc.Flags & DXGI_ADAPTER_FLAG_SOFTWARE))
        continue;
      if (SUCCEEDED(adapter.As(&gpu[count]))) {
        Line("gpu=%u vendor=%04x device=%04x dedicated_MiB=%llu", count,
             desc.VendorId, desc.DeviceId, desc.DedicatedVideoMemory >> 20);
        ++count;
      }
    }
  }
  if (!count) Line("%s", "gpu_memory=unavailable");
  // Cap periodic output even for unattended sessions. Keep the crash path open.
  for (unsigned sample = 0; sample < 17280; sample++) {
    if (sample) Memory("sample");
    Assets(false);
    for (unsigned i = 0; i < count; i++) {
      DXGI_QUERY_VIDEO_MEMORY_INFO v{};
      if (SUCCEEDED(gpu[i]->QueryVideoMemoryInfo(
              0, DXGI_MEMORY_SEGMENT_GROUP_LOCAL, &v)))
        Line("gpu=%u ms=%llu local_MiB=%llu budget_MiB=%llu", i,
             GetTickCount64() - started, v.CurrentUsage >> 20, v.Budget >> 20);
      else if (!sample)
        Line("gpu=%u local_memory=unavailable", i);
    }
    Sleep(5000);
  }
  return 0;
}

// Walk the original x64 exception context without loading symbols or DbgHelp.
void Stack(CONTEXT ctx) {
  for (unsigned i = 0; i < 48 && ctx.Rip; i++) {
    DWORD64 image = 0;
    auto fn = RtlLookupFunctionEntry(ctx.Rip, &image, nullptr);
    MEMORY_BASIC_INFORMATION info{};
    if (!VirtualQuery(reinterpret_cast<void*>(ctx.Rip), &info, sizeof info))
      break;
    char name[MAX_PATH]{};
    auto module = static_cast<HMODULE>(info.AllocationBase);
    if (info.Type == MEM_IMAGE) GetModuleFileNameA(module, name, MAX_PATH - 1);
    auto slash = std::strrchr(name, '\\');
    Line("#%02u %s+0x%llx pc=0x%llx", i, slash ? slash + 1 : name,
         ctx.Rip - reinterpret_cast<uintptr_t>(module), ctx.Rip);
    auto sp = ctx.Rsp;
    if (fn) {
      PVOID handlerData{};
      DWORD64 establisher{};
      RtlVirtualUnwind(UNW_FLAG_NHANDLER, image, ctx.Rip, fn, &ctx,
                       &handlerData, &establisher, nullptr);
    } else {
      if (!ReadProcessMemory(GetCurrentProcess(), reinterpret_cast<void*>(sp),
                             &ctx.Rip, 8, nullptr))
        break;
      ctx.Rsp += 8;
    }
    if (ctx.Rsp <= sp) break;
  }
}

LONG WINAPI Crash(EXCEPTION_POINTERS* e) {
  if (!reporting.test_and_set()) {
    __try {
      auto r = e->ExceptionRecord;
      Line(
          "CRASH ms=%llu tid=%lu exception=0x%08lx address=%p "
          "failed_allocations=%u",
          GetTickCount64() - started, GetCurrentThreadId(), r->ExceptionCode,
          r->ExceptionAddress, failures.load());
      if (r->ExceptionCode == EXCEPTION_ACCESS_VIOLATION &&
          r->NumberParameters >= 2)
        Line("access=%llu target=0x%llx", r->ExceptionInformation[0],
             r->ExceptionInformation[1]);
      Memory("crash");
      Assets(true);
      constexpr const char* names[] = {"BeginTiling", "EndTiling", "Present",
                                       "Presented"};
      unsigned n = trace.next;
      for (unsigned j = n > history ? n - history : 0; j < n; j++) {
        auto ev = trace.events[j % history];
        Line("thread_op=%s arg=0x%08x", names[static_cast<unsigned>(ev.op)],
             ev.arg);
      }
      Stack(*e->ContextRecord);
    } __except (EXCEPTION_EXECUTE_HANDLER) {
    }
  }
  return previous ? previous(e) : EXCEPTION_CONTINUE_SEARCH;
}

int __cdecl AllocationFailure(size_t bytes) {
  if (failures.fetch_add(1) < 8) {
    Line("allocation_failed ms=%llu tid=%lu bytes=%zu",
         GetTickCount64() - started, GetCurrentThreadId(), bytes);
    Memory("allocation_failure");
  }
  return 0;  // Preserve the CRT's normal throw on failure.
}
}  // namespace

void Record(Op op, uint32_t arg) noexcept {
  if (!active.load(std::memory_order_relaxed)) return;
  trace.events[trace.next++ % history] = {op, arg};
  if (op == Op::Presented) frames.fetch_add(1, std::memory_order_relaxed);
}

void Asset(const char* kind, std::string_view path) {
  if (!active.load(std::memory_order_relaxed)) return;
  path.remove_prefix(path.find_last_of("/\\") + 1);
  Opened item{kind, {}, GetTickCount64() - started};
  for (size_t i = 0; i < path.size() && i < sizeof(item.name) - 1; i++)
    item.name[i] = static_cast<unsigned char>(path[i]) < 32 ? '_' : path[i];
  if (!TryAcquireSRWLockExclusive(&assetsLock)) return;
  recent[opened++ % 8] = item;
  if (!std::strcmp(kind, "audio")) audio = item;
  ReleaseSRWLockExclusive(&assetsLock);
}

void Mark(const char* phase) {
  if (active.load())
    Line("phase=%s ms=%llu", phase, GetTickCount64() - started);
}

// One game per process. Handles and handlers stay valid until hard exit.
void Start(bool native, double scale) {
  if (active.load()) return;
  CreateDirectoryW(L"logs", nullptr);
  SYSTEMTIME t{};
  GetLocalTime(&t);
  // Reuse the oldest of ten slots. A running instance denies write sharing.
  wchar_t path[64];
  unsigned slot = 0;
  FILETIME oldest{MAXDWORD, MAXDWORD};
  for (unsigned i = 0; i < 10; ++i) {
    swprintf_s(path, L"logs\\rb1-diag-%02u.log", i);
    WIN32_FILE_ATTRIBUTE_DATA attr{};
    if (!GetFileAttributesExW(path, GetFileExInfoStandard, &attr)) {
      slot = i;
      break;
    }
    if (CompareFileTime(&attr.ftLastWriteTime, &oldest) < 0) {
      oldest = attr.ftLastWriteTime;
      slot = i;
    }
  }
  swprintf_s(path, L"logs\\rb1-diag-%02u.log", slot);
  file = CreateFileW(path, FILE_APPEND_DATA, FILE_SHARE_READ, nullptr,
                     CREATE_ALWAYS, FILE_FLAG_OPEN_REPARSE_POINT, nullptr);
  if (file == INVALID_HANDLE_VALUE) return;
  started = GetTickCount64();
  auto base = reinterpret_cast<const BYTE*>(GetModuleHandleW(nullptr));
  auto pe = reinterpret_cast<const IMAGE_NT_HEADERS*>(
      base + reinterpret_cast<const IMAGE_DOS_HEADER*>(base)->e_lfanew);
  Line(
      "rb1 local=%04u-%02u-%02uT%02u:%02u:%02u pid=%lu build=%08lx "
      "native_requested=%d scale_requested=%.3f "
      "interval_ms=5000",
      t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond,
      GetCurrentProcessId(), pe->FileHeader.TimeDateStamp, int(native), scale);
  previous = SetUnhandledExceptionFilter(Crash);
  if (!_query_new_handler()) _set_new_handler(AllocationFailure);
  active.store(true);
  HANDLE thread = CreateThread(nullptr, 0, Monitor, nullptr, 0, nullptr);
  if (thread)
    CloseHandle(thread);
  else
    Line("monitor_start_failed=%lu", GetLastError());
}
}  // namespace rb1::diag
