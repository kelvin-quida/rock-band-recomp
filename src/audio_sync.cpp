#include "audio_sync.h"

#include <cstdint>
#include <memory>
#include <mutex>
#include <unordered_map>

#include <rex/hook.h>
#include <rex/types.h>

#include "thread_priority.h"

namespace {

rb1::EpochBarrier& BarrierFor(std::uint32_t guest_addr) {
  struct CacheEntry {
    std::uint32_t addr = 0;
    rb1::EpochBarrier* barrier = nullptr;
  };
  thread_local CacheEntry cache[2]{};
  for (const auto& entry : cache) {
    if (entry.addr == guest_addr && entry.barrier) return *entry.barrier;
  }

  static std::mutex mu;
  static std::unordered_map<std::uint32_t, std::unique_ptr<rb1::EpochBarrier>> barriers;
  rb1::EpochBarrier* ptr = nullptr;
  {
    std::lock_guard<std::mutex> lock(mu);
    auto& slot = barriers[guest_addr];
    if (!slot) slot = std::make_unique<rb1::EpochBarrier>();
    ptr = slot.get();
  }

  thread_local unsigned next_slot = 0;
  cache[next_slot & 1u] = {guest_addr, ptr};
  ++next_slot;
  return *ptr;
}

}  // namespace

extern "C" REX_FUNC(__imp__sub_82510460);
extern "C" REX_FUNC(__imp__sub_82511630);
extern "C" REX_FUNC(__imp__sub_825116F8);

REX_HOOK_RAW(sub_82511630) {
  rb1::PrioritizeAudioThread();
  __imp__sub_82511630(ctx, base);
}

REX_HOOK_RAW(sub_825116F8) {
  rb1::PrioritizeAudioThread();
  __imp__sub_825116F8(ctx, base);
}

REX_HOOK_RAW(sub_82510460) {
  rb1::PrioritizeAudioThread();

  const std::uint32_t xa = ctx.r3.u32;
  const std::uint32_t barrier_addr = ctx.r4.u32;
  const std::uint32_t count =
      *reinterpret_cast<const rex::be<std::uint32_t>*>(base + xa + 304);
  if (count == 0) return;

  const std::uint8_t cpu = *(base + ctx.r13.u32 + 268);
  std::uint8_t expected_mask = 0;
  for (unsigned i = 0; i < 6; ++i) {
    const std::uint32_t active =
        *reinterpret_cast<const rex::be<std::uint32_t>*>(base + xa + 308 + i * 4);
    if (active != 0) expected_mask |= static_cast<std::uint8_t>(1u << i);
  }

  if (cpu >= 6 || expected_mask == 0 || (expected_mask & (1u << cpu)) == 0) {
    __imp__sub_82510460(ctx, base);
    return;
  }

  BarrierFor(barrier_addr).Wait(cpu, expected_mask);
}
