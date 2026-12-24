#pragma once

#include <atomic>
#include <cstdint>

#ifdef _WIN32
#include <windows.h>
#endif

namespace rb1 {

// Generation-indexed barrier for XAudio's 6-CPU thread mask.
// Replaces the guest's zero-cleared 8-byte barrier word, which suffers from an
// ABA race when a thread finishes frame N, wraps into frame N+1, and writes to
// the same barrier slot before a preempted worker observes the zero clear.
class EpochBarrier {
 public:
  static constexpr std::uint8_t kCpuMask = 0x3Fu;
  static constexpr std::uint8_t kWaiterBit = 0x80u;

  void Wait(std::uint8_t cpu, std::uint8_t expected_mask) noexcept {
    if (cpu >= 6 || expected_mask == 0) return;
    const std::uint8_t my_bit = static_cast<std::uint8_t>(1u << cpu);
    if ((expected_mask & my_bit) == 0 || expected_mask == my_bit) return;

    std::uint64_t cur = state_.load(std::memory_order_acquire);
    std::uint64_t my_gen = 0;
    for (;;) {
      my_gen = cur >> 8;
      const std::uint8_t arrived = static_cast<std::uint8_t>(cur & kCpuMask);
      const std::uint8_t next_arrived = static_cast<std::uint8_t>(arrived | my_bit);
      if ((next_arrived & expected_mask) == expected_mask) {
        const std::uint64_t next_state = (my_gen + 1u) << 8;
        const bool had_waiters = (cur & kWaiterBit) != 0;
        if (state_.compare_exchange_weak(cur, next_state,
                                         std::memory_order_acq_rel,
                                         std::memory_order_acquire)) {
          if (had_waiters) state_.notify_all();
          return;
        }
      } else {
        const std::uint64_t next_state =
            (cur & ~std::uint64_t{kCpuMask}) | next_arrived;
        if (state_.compare_exchange_weak(cur, next_state,
                                         std::memory_order_acq_rel,
                                         std::memory_order_acquire)) {
          break;
        }
      }
    }

    for (unsigned spin = 0; spin < 64; ++spin) {
      cur = state_.load(std::memory_order_acquire);
      if ((cur >> 8) != my_gen) return;
#ifdef _WIN32
      YieldProcessor();
#endif
    }

    cur = state_.load(std::memory_order_acquire);
    while ((cur >> 8) == my_gen) {
      if ((cur & kWaiterBit) == 0) {
        if (!state_.compare_exchange_weak(cur, cur | kWaiterBit,
                                         std::memory_order_acq_rel,
                                         std::memory_order_acquire)) {
          continue;
        }
        cur |= kWaiterBit;
      }
      state_.wait(cur, std::memory_order_acquire);
      cur = state_.load(std::memory_order_acquire);
    }
  }

 private:
  // Bits 0..5: arrived CPU mask; bit 7: sleeper present; bits 8..63: epoch.
  std::atomic<std::uint64_t> state_{0};
};

}  // namespace rb1
