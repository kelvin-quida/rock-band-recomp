#include <windows.h>
#include <rex/cvar.h>
#include <rex/hook.h>
#include <rex/chrono/clock.h>
#include <rex/system/xthread.h>
#include "precise_sleep.h"

REXCVAR_DEFINE_BOOL(precise_guest_sleep, false, "CPU",
                    "Preserve short guest waits with a high-resolution Windows timer");

REX_HOOK_RAW(__imp__KeDelayExecutionThread) {
  static auto* original = reinterpret_cast<PPCFunc*>(
      GetProcAddress(GetModuleHandleW(L"rexruntime.dll"), "__imp__KeDelayExecutionThread"));
  if (!original) REX_FATAL("Missing original KeDelayExecutionThread");
  if (!REXCVAR_GET(precise_guest_sleep) || ctx.r4.u32 || !ctx.r5.u32) {
    original(ctx, base);
    return;
  }
  const std::int64_t requested =
      *reinterpret_cast<rex::be<std::int64_t>*>(base + ctx.r5.u32);
  // Preserve alertable, absolute, zero/yield and longer waits in the runtime.
  if (requested >= 0 || requested < -100000) {
    original(ctx, base);
    return;
  }
  thread_local rb1::ShortTimer timer;
  rex::system::XThread::CheckTitleTermination();
  const auto scaled = rex::chrono::Clock::ScaleGuestDurationFileTime(requested);
  if (!timer.Wait(scaled)) {
    original(ctx, base);
    return;
  }
  rex::system::XThread::CheckTitleTermination();
  ctx.r3.u64 = 0;
}
